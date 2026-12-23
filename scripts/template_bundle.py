"""Local Windows player builds. Does not publish, install or switch the user's projects."""
import argparse
from dataclasses import dataclass
import socket
import uuid
import hashlib
import json
import os
from pathlib import Path, PurePosixPath
import re
import shutil
import struct
import subprocess
import sys
import tempfile
import time
import zipfile

SCRIPTS = Path(__file__).resolve().parent
ROOT = SCRIPTS.parents[1]


@dataclass(frozen=True)
class Sample:
    folder: str
    title: str
    story: str


SAMPLES = {
    "ked-template-classic": Sample("summer-project", "여름 주파수", "summer_frequency"),
    "ked-template-cycle": Sample("sample-project", "사흘의 책갈피", "cycle"),
}
EXE = "KedPlayer.exe"
INVENTORY = "ked-template.json"
PRIVATE = {"player.log", "player.lock", "player-request.json", "player-trace.json",
           "player-preview.json", "player-live.json", "ked-player.json"}
BASE = {"KedPlayer.exe", "UnityPlayer.dll", "KedPlayer_Data/globalgamemanagers"}
MONO = {"KedPlayer_Data/Managed/Assembly-CSharp.dll", "MonoBleedingEdge/EmbedRuntime/mono-2.0-bdwgc.dll"}


def check(ok, message):
    if not ok:
        raise ValueError(message)


def digest(file):
    h = hashlib.sha256()
    with file.open("rb") as stream:
        for block in iter(lambda: stream.read(1024 * 1024), b""):
            h.update(block)
    return h.hexdigest()


def read(file):
    return json.loads(file.read_text(encoding="utf-8-sig"))


def write(file, value):
    file.parent.mkdir(parents=True, exist_ok=True)
    file.write_bytes((json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode())


def safe(name):
    check(name and not name.startswith("/") and not re.search(r'[\\:*?"<>|\x00-\x1f]', name), name)
    for part in name.split("/"):
        check(part and part.strip() == part and len(part) <= 255 and not part.endswith(".") and
              not re.fullmatch(r"(?i)(con|conin\$|conout\$|prn|aux|nul|com[0-9¹²³]|lpt[0-9¹²³])(\..*)?", part), name)
    return name


def files(root):
    result = {}
    check(root.is_dir() and not root.is_symlink(), str(root))
    for file in sorted(root.rglob("*")):
        name = safe(file.relative_to(root).as_posix())
        check(not file.is_symlink() and not getattr(file, "is_junction", lambda: False)(), name)
        if file.is_dir():
            continue
        check(file.is_file() and name.casefold() not in result, name)
        result[name.casefold()] = name
    return list(result.values())


def records(root):
    entries = []
    for p in files(root):
        if p == INVENTORY:
            continue
        parts = p.split("/")
        if any(k.startswith(".") for k in parts):
            check(len(parts) == 5 and parts[0] in ("Starter", "sample-project") and parts[1] == "stories"
                  and not parts[2].startswith(".") and tuple(parts[-2:]) in {
                      ("staging", ".composed.json"), ("exported", ".delivered.json")}, p)
        check(len(p) <= 768 and len(parts) <= 49 and parts[-1].lower() not in PRIVATE, p)
        entries.append(dict(path=p,sha256=digest(root/p)))
    check(0 < len(entries) <= 50000, "Invalid inventory size")
    return entries


def inspect_pe(exe):
    with exe.open("rb") as f:
        check(f.read(2) == b"MZ", "Missing Windows PE header")
        f.seek(60)
        f.seek(struct.unpack("<I", f.read(4))[0])
        check(f.read(6) == b"PE\x00\x00\x64\x86", "Expected Windows x64")


def validate_sample(sample, name):
    spec = SAMPLES[name]
    story = spec.story
    info = read(sample/"ked-project.json")
    check(info["format"] == "ked-project/1" and info["player"] == "0.6", "Unsupported project version")
    if story == "summer_frequency":
        title = spec.title + (" · 시작 작품" if sample.name == "Starter" else "")
        check(info["name"] == title, "Unexpected project title: "+info["name"])
        for required in ("game/archive.json", "game/ending.json", "assets/backgrounds/cover.png",
                         "assets/backgrounds/booth_listen.png", "assets/title/logo.png", "assets/audio/reply.wav"):
            check((sample/required).is_file(), required)
    game = sample/"game"
    scripts = game/"story"/story
    graphs = {read(p)["ChapterId"]: read(p) for p in scripts.glob("*.progression.json")}
    check(graphs and (sample/"stories"/story/(story+".vnproject.json")).is_file(), story)
    entries = [n["DialogueEntryId"] for c in graphs.values() for n in c["Nodes"]]
    titles = []
    composed = read(sample/"stories"/story/"staging/.composed.json")["files"]
    for yarn in scripts.glob("*.yarn"):
        titles += re.findall(r"^title:\s*([^\s]+)", yarn.read_text(encoding="utf-8-sig"), re.M)
        check(composed.get(yarn.name) == digest(yarn), "Recompose "+yarn.name)
    check(set(entries) <= set(titles) and len(titles) == len(set(titles)), "Unresolved Yarn entry")
    for file in ["motions.json","emojis.json"]:
        read(game/file)
    if story == "cycle":
        rows = read(game/"cycle/schedule.json")
        check(len(rows) == len({r["Id"] for r in rows}) == 9 and len(entries) == 11, "Cycle schedule")
        for r in rows:
            check(r["ChapterId"] in graphs, r["Id"]+" -> "+r["ChapterId"])
        for required in ["assets/portraits/seoha/a/01.png", "assets/backgrounds/harbor.png",
                         "assets/backgrounds/cafe.png", "assets/backgrounds/library.png",
                         "assets/audio/tide.wav", "assets/audio/page.wav"]:
            check((sample/required).is_file(), required)
    return info["player"]


def project_files(project, folder=None):
    # An exported snapshot carries its own tracked path list. Never copy arbitrary workspace data.
    if (project/".git").exists():
        tracked = subprocess.check_output(["git", "ls-files", "-z"], cwd=project)
        tracked = set(tracked.decode("utf-8").split("\0"))
    else:
        tracked = set(read(project/".ked-files.json"))
    for name in files(project/"Assets"):
        check("Assets/"+name in tracked, "Untracked asset: "+name)
    prefix = (folder or SAMPLES[project.name].folder) + "/"
    return [p.removeprefix(prefix) for p in sorted(tracked) if p.startswith(prefix)]


def dialogue_editor(project):
    spec = project/"Editor/dialogue.json"
    data = read(spec)
    check(data.get("format") == "ked-dialogue/1" and data.get("ultrawide") is True and
          data.get("bottom") == dict(default=46, min=0, max=360) and
          data.get("size") == dict(default=27, min=16, max=60), "Dialogue limits differ from the Player")
    for key, folder in [("portrait","portraits"), ("background","backgrounds")]:
        if data.get(key):
            p = safe(data[key])
            check(p.startswith("assets/"+folder+"/") and (project/SAMPLES[project.name].folder/p).is_file(), p)
    if project.name == "ked-template-cycle":
        check(data.get("dateTop") == dict(default=40, min=0, max=220, apply="immediate") and
              data.get("initialRapport") == dict(default=0, min=0, max=2, apply="newGame"),
              "Schedule limits differ from the Player")
        skin = project/"Assets/Cycle/UI/Art/Sprites"
        pics = [skin/"sheet_paper.png", skin/"plate_speaker.png"]
    else:
        sprites = project/"Assets/Classic/UI/Common/Summer/Sprites"
        pics = [sprites/"dialogue.png", sprites/"nameplate.png"]
        prefab = (project/"Assets/Classic/UI/Screens/Play/Prefabs/PlayScreen.prefab").read_text(encoding="utf-8")
        for pic in pics:
            guid = re.search(r"^guid: (\w+)$", pic.with_suffix(".png.meta").read_text(), re.M)[1]
            check("m_Sprite: {fileID: 21300000, guid: " + guid in prefab, "PlayScreen sprite mismatch: "+pic.name)
    for pic in pics:
        check(not pic.is_symlink() and pic.stat().st_size <= 8388608 and
              pic.read_bytes().startswith(b"\x89PNG\r\n\x1a\n"), "Invalid editor picture")
    return [spec, *pics]


def contract(sample, name, version):
    spec = SAMPLES[name]
    is_cycle = spec.story == "cycle"
    release = tuple(map(int, version.split(".")))
    if not is_cycle:
        check(release >= (0,7,2), "Summer Frequency requires a new Classic version")
    editor = release >= ((0,7,2) if is_cycle else (0,7,1))
    features = ["studioHome", "distributionHome", "display", "previewLine", "seek", "stand", "replaceText"]
    if is_cycle:
        features.append("schedule")
    return dict(format="ked-template/1", launch="ked-launch/1", platform="win-x64", templateId=name,
                name=spec.title, publisher="KED", version=version,
                minimumLauncher=("0.9.0" if editor else "0.8.2") if is_cycle else "0.9.1",
                projectVersion=validate_sample(sample,name),
                contentVersion=1,saveVersion=1,editVersion=int(editor),story=spec.story,
                executable="Player/"+EXE,features=features)


def runtime_files(build):
    paths = files(build)
    check(BASE <= set(paths) and (MONO <= set(paths) or "GameAssembly.dll" in paths), "Incomplete Unity player")
    inspect_pe(build/EXE)
    return paths


def stage(project, build, root, name, version, samples):
    player = root/"Player"
    for p in runtime_files(build):
        parts = PurePosixPath(p).parts
        if p.lower().endswith((".pdb",".log",".mdb",".sym")) or any(
                s.lower().endswith(("_donotship","_butdontshipitwithyourgame")) for s in parts):
            continue
        check(not set(s.lower() for s in parts).intersection({
            "sample-project","starter","saves","stories","saves-project","logs","player.txt","ked-project.json",
            "art-src","player-links","save.json",INVENTORY,"ked-template.required","ked-player.json"}),p)
        check(not p.lower().endswith((".lock",".tmp",".vnproject.json",".vnstory.json",".vnproject")),p)
        (player/p).parent.mkdir(parents=True, exist_ok=True)
        shutil.copyfile(build/p, player/p)
    fonts = "Assets/Classic/UI/Fonts" if name == "ked-template-classic" else "Assets/KedUI/Common/Fonts"
    licenses = {"NotoSansKR": project/fonts/"OFL.txt"}
    if SAMPLES[name].story == "cycle":
        licenses["NotoSerifKR"] = project/"Assets/Game/Fonts/OFL.txt"
    if name == "ked-template-classic":
        fonts = project/"Assets/TextMesh Pro"
        licenses["LiberationSans"] = fonts/"Fonts/LiberationSans - OFL.txt"
        (player/"Licenses").mkdir(exist_ok=True)
        shutil.copyfile(fonts/"Sprites/EmojiOne Attribution.txt", player/"Licenses/EmojiOne-Attribution.txt")
    for face, file in licenses.items():
        target = player/"Licenses"/(face+"-OFL.txt")
        target.parent.mkdir(exist_ok=True)
        shutil.copyfile(file,target)
    sample = root/"sample-project"
    copy_sample(project/SAMPLES[name].folder, sample, samples)
    policy = contract(sample,name,version)
    if policy["editVersion"]:
        (root/"Editor").mkdir()
        for source, target in zip(dialogue_editor(project), ("dialogue.json", "dialogue_box.png", "speaker_nameplate.png")):
            shutil.copyfile(source, root/"Editor"/target)
    shutil.copytree(sample,root/"Starter")
    info = read(sample/"ked-project.json")
    info["name"] = policy["name"] + " · 시작 작품"
    write(root/"Starter/ked-project.json",info)
    notice = "KED · "+policy["name"]+" · "+version+"\n"
    if (sample/"Credits.txt").exists():
        notice += (sample/"Credits.txt").read_text(encoding="utf-8-sig")
    notice += "\nNoto fonts · SIL Open Font License 1.1 · Player/Licenses/\n"
    (root/"Notices.txt").write_bytes(notice.encode())
    write(root/INVENTORY,dict(**policy,files=records(root)))


def copy_sample(source_folder, sample, samples):
    for p in samples:
        path = PurePosixPath(safe(p))
        if path.parts[0] not in ("stories","game","motions","assets","ked-project.json","Credits.txt","README.md"):
            continue
        check(path.name.lower() not in PRIVATE and not p.lower().endswith((".tmp",".log",".lock")),p)
        source = source_folder/p
        check(source.resolve() == source.absolute(),p)
        if source.suffix.lower() in (".json",".yarn",".md",".txt",".csv"):
            check(not re.search(r"(?i)(?:[A-Z]:[\\/]+Users[\\/]|/home/|/workspace/|/Users/)",
                                source.read_text(encoding="utf-8-sig")), "Local path in "+p)
        (sample/p).parent.mkdir(exist_ok=True,parents=True)
        shutil.copyfile(source,sample/p)


def validate(root, name, version):
    check((root/INVENTORY).stat().st_size <= 16*1024*1024, "Oversize manifest")
    check((root/"Notices.txt").is_file(), "Missing Notices.txt")
    runtime_files(root/"Player")
    policy = contract(root/"sample-project",name,version)
    check(contract(root/"Starter",name,version) == policy, "Starter mismatch")
    if policy["editVersion"]:
        check(set(files(root/"Editor")) == {"dialogue.json","dialogue_box.png","speaker_nameplate.png"},
              "Missing dialogue editor resources")
    check(read(root/INVENTORY) == dict(**policy,files=records(root)), "Manifest mismatch")


def package(root, output, name, version):
    validate(root,name,version)
    zipname = f"{name}-v{version}-win-x64.zip"
    archive = output/zipname
    with zipfile.ZipFile(archive,"x",zipfile.ZIP_DEFLATED,compresslevel=6) as z:
        for p in files(root):
            z.write(root/p,p)
    write(output/"ked-player.json", dict(format="ked-player/1",id=name,version=version,
          projectVersion=read(root/INVENTORY)["projectVersion"],exeSha256=digest(root/"Player"/EXE)))
    write(output/"release.json",dict(format="ked-release/1", tool=name, name=name, version=version,
          packages={"win-x64": dict(asset=zipname,run="Player/"+EXE,sha256=digest(archive),size=archive.stat().st_size)}))
    (output/"ked-template.sha256").write_bytes((digest(root/INVENTORY)+"\n").encode())
    return archive


def extract(archive, target, name, version):
    target.mkdir()
    with zipfile.ZipFile(archive) as z:
        seen=set()
        for entry in z.infolist():
            p=safe(entry.filename)
            check(p.casefold() not in seen and (entry.external_attr >> 28) != 10, p)
            seen.add(p.casefold())
            (target/p).parent.mkdir(exist_ok=True,parents=True)
            with z.open(entry) as src, (target/p).open("xb") as dst:
                shutil.copyfileobj(src,dst)
    validate(target,name,version)


def read_frame(conn):
    def take(count):
        result=b""
        while len(result)<count:
            part=conn.recv(count-len(result))
            check(part, "Display disconnected")
            result+=part
        return result
    length=int.from_bytes(take(2),"big")
    check(0 < length <= 32768, "Bad display frame")
    msg=json.loads(take(length))
    return msg


def reply(conn, data=None):
    body=json.dumps(data or {}, ensure_ascii=False).encode()
    conn.sendall(len(body).to_bytes(2,"big")+body)


def probe(conn, project, binding, ticket, request, pid, log):
    conn.settimeout(10)
    expected=hashlib.sha256(str(project.resolve()).upper().encode()).hexdigest().upper()
    sample=binding["story"]
    line,actor = {"cycle": ("line:cy_meet_004","seoha"), "dune_bazaar": ("line:db01_005","maru"),
                  "summer_frequency": ("line:sf01_004",None)}[sample]
    reports=[]

    def wait(mode, edited=False, design=None, scene=False, editable=False, staging=None):
        deadline=time.monotonic()+35
        while time.monotonic()<deadline:
            msg=read_frame(conn)
            check(msg["v"]==2 and msg["session"]==ticket and msg["pid"]==pid and
                  msg["project"]==expected, "Incorrect Studio session")
            if msg["request"]==request:
                check(msg["mode"]!="error","Rejected Studio request")
                if msg["mode"]==mode and (not edited or msg["edit"]==1):
                    if mode=="preview":
                        check(msg["line"]==line and msg["story"]==sample, "Wrong preview target")
                    else:
                        check(msg["line"] is None and msg["story"] is None and not msg["editable"], mode)
                    reports.append({k:v for k,v in msg.items() if k not in ("pid","project","session","request")})
                    write(log.with_suffix(".reports.json"),reports)
                    if ((editable and not msg["editable"]) or (scene and not msg.get("scene")) or
                            (staging and any((msg.get("scene") or {}).get(k) != v for k,v in staging.items())) or
                            (design and any(msg.get("design", {}).get(k) != v for k,v in design.items()))):
                        reply(conn)
                        continue
                    return msg
            reply(conn)
        raise TimeoutError(mode)

    def send(intent,**data):
        nonlocal request
        request=uuid.uuid4().hex
        temp=project/("player-request."+request+".tmp")
        write(temp,dict(studioRequest=request,kedLaunch=intent,**data))
        os.replace(temp,project/"player-request.json")

    classic = sample != "cycle"
    editor = classic or tuple(map(int, binding["version"].split("."))) >= (0,7,2)
    empty = dict(screen="dialogue",digest=hashlib.sha256(b"").hexdigest(),state="pending")
    wait("home",design=empty if editor else None)
    check("KED_LINE_READY" not in log.read_text(encoding="utf-8",errors="replace"),"Home started playback")
    reply(conn)
    send("previewLine",previewLine=line)
    if sample == "summer_frequency":
        # The stacked narration uses a different surface. Test the dialogue box on the next line.
        wait("preview", staging=dict(background="booth_listen", bgm="shore"))
        reply(conn)
        line="line:sf01_005"
        send("previewLine",previewLine=line)
    empty["state"]="displayed"
    preview=wait("preview",design=empty if editor else None,scene=True,editable=True)
    if classic:
        # Work exclusively on the temporary Starter copy. The corrupt image shares the last good JSON hash.
        fixtures=ROOT/"ked-template-classic/tests/PlayerRuntime/GE03"
        ui=project/"game/ui"
        check(not ui.exists(),"Expected a pristine Starter")
        for case in ("inherit","all","reject","reset-size"):
            reply(conn)
            source=fixtures/case
            for f in sorted((source/"game/ui").rglob("*")):
                if not f.is_file(): continue
                target=project/f.relative_to(source)
                target.parent.mkdir(exist_ok=True,parents=True)
                temp=target.with_suffix(".tmp")
                shutil.copyfile(f,temp)
                os.replace(temp,target)
            updated=wait("preview",design=read(source/"design.json"),scene=True)
            check(updated["revision"]==preview["revision"] and updated["edit"]==0,"Design changed line")
        reply(conn)
        (ui/"overrides.json").unlink()
        restored=wait("preview",design=empty,scene=True)
        check(restored["revision"]==preview["revision"],"Restore changed line")
        if sample == "dune_bazaar":
            check(any(slot["slot"]=="maru_a" and slot["character"]=="maru"
                      for slot in restored["scene"]["slots"]), "Missing Classic cast")
            check("trust" in restored["scene"]["stats"],"Missing Director stat")
        preview=restored
    elif editor:
        ui = project/"game/ui"
        check(not ui.exists(), "Expected a pristine Starter")
        ui.mkdir()
        for start, state in [(2,"displayed"), (3,"rejected"), (0,"displayed")]:
            reply(conn)
            temp = ui/"temp.json"
            write(temp, dict(formatVersion=1, dialogue=dict(size=31,bottom=65), dateTop=84, initialRapport=start))
            expected_design = dict(screen="dialogue", digest=digest(temp), state=state)
            if state == "rejected":
                expected_design["property"] = "initialRapport"
            os.replace(temp, ui/"overrides.json")
            updated = wait("preview", design=expected_design, scene=True)
            check(updated["revision"] == preview["revision"] and updated["edit"] == 0, "Design changed line")
        reply(conn)
        (ui/"overrides.json").unlink()
        preview = wait("preview", design=empty, scene=True)
    check(preview["editable"] and preview["edit"]==0, "Preview cannot be edited")
    edit={k:preview[k] for k in ("session","project","request","story","line","mode","revision")}
    reply(conn,dict(**edit,text="창밖의 바다가 보인다.",edit=1))
    applied=wait("preview",True)
    check(applied["result"]=="applied" and applied["revision"]==preview["revision"],"Edit was not applied")
    reply(conn)
    for at in (700000,100000):
        send("seek",previewLine=line,atUs=at)
        check(not wait("preview")["editable"],"Seek should be read-only")
        reply(conn)
    if sample == "dune_bazaar":
        # A tracked camera move during a single line, without any text replacement.
        line="line:db01_007"
        send("previewLine",previewLine=line)
        first=wait("preview",scene=True)
        reply(conn)
        deadline=time.monotonic()+15
        while True:
            update=wait("preview",scene=True)
            reply(conn)
            if (update["scene"]["sequence"] > first["scene"]["sequence"] and
                    update["scene"]["camera"] != first["scene"]["camera"]):
                break
            check(time.monotonic()<deadline,"No same-line camera update")
    if actor:
        send("stand",stand=dict(character=actor))
        wait("stand")
        reply(conn)


def compare(shots):
    reference=ROOT/"references/CycleUI/Mockups"
    output=shots.parent/"compare.html"
    rows=[]
    for name in ("title","map","talk","choice","letter","slots","together","alone"):
        png=shots/(name+".png")
        with png.open("rb") as stream:
            header=stream.read(24)
        check(header[:8]==b"\x89PNG\r\n\x1a\n", name)
        width,height=struct.unpack(">II",header[16:24])
        item=reference/png.name
        check(item.exists(),"Missing reference "+str(item))
        copy=shots.parent/"reference"/png.name
        copy.parent.mkdir(exist_ok=True)
        shutil.copyfile(item,copy)
        rows.append(f'<h2>{name} · {width} × {height}</h2><div><img src="reference/{png.name}"><img src="screens/{png.name}"></div>')
    output.write_text('<!doctype html><meta charset=utf-8><title>Cycle</title><style>body{background:#123d40;color:#fffaed;font-family:sans-serif}div{display:grid;grid-template-columns:1fr 1fr;gap:6px}img{width:100%}h1{position:sticky;top:0;background:#123d40}</style><h1>왼쪽 시안 · 오른쪽 Unity 캡처</h1>'+"".join(rows),encoding="utf-8")


def launch(player, project, story, log, capture=None, binding=None, studio=False, expect_rejection=False):
    player = player.resolve()
    args = [str(player/EXE), "--project", str(project.resolve())]
    if story: args.extend(["--story",story])
    args += ["-logFile", str(log.resolve()), "-screen-fullscreen", "0", "-screen-width","1920","-screen-height","1080"]
    env = dict(os.environ, KED_PLAYER_SKIP_REGISTRATION="1", KED_VERIFY_LAUNCH="1")
    env.pop("KED_CAPTURE_ROOT",None)
    if capture: env["KED_CAPTURE_ROOT"]=str(capture.resolve())
    env.pop("KED_STUDIO_READING",None)
    listener=None
    if binding:
        intent="studioHome" if studio else "distributionHome"
        args+=["--ked-launch",intent,"--project-id",binding["projectId"],"--target-id",binding["targetId"],
               "--template-id",binding["templateId"],"--template-version",binding["version"],
               "--target-story",binding["story"],"--content-version","1","--save-version","1"]
    if studio:
        listener=socket.socket()
        listener.bind(("127.0.0.1",0))
        listener.listen(1)
        listener.settimeout(45)
        ticket,request=uuid.uuid4().hex,uuid.uuid4().hex
        env["KED_STUDIO_READING"]=f"{listener.getsockname()[1]}:{ticket}:{request}"
    proc=subprocess.Popen(args, cwd=player, env=env)
    try:
        if expect_rejection:
            code = proc.wait(timeout=90)
            trace = log.read_text(encoding="utf-8", errors="replace")
            check(code == 2 and "KED_START_REJECTED" in trace and "KED_TITLE_READY" not in trace
                  and "KED_LINE_READY" not in trace, "Invalid launch was not rejected")
            return
        if studio:
            conn,_=listener.accept()
            with conn:
                probe(conn,project,binding,ticket,request,proc.pid,log)
        if capture:
            check(proc.wait(timeout=540)==0 and (capture/"passed.txt").exists(),"Capture run failed")
        else:
            marker="KED_LINE_READY" if story else "KED_TITLE_READY"
            deadline=time.monotonic()+90
            while time.monotonic()<deadline:
                check(proc.poll() is None, "Player stopped before "+marker)
                if log.exists() and marker in log.read_text(encoding="utf-8",errors="replace") and (binding and not studio or (project/"player.lock").exists()):
                    break
                time.sleep(.25)
            else: raise TimeoutError(marker)
            time.sleep(1)
            shell = f"(Get-Process -Id {proc.pid}).CloseMainWindow()"
            subprocess.run(["powershell.exe","-NoProfile","-Command",shell], check=True,timeout=10)
            check(proc.wait(timeout=20)==0, "Player did not close cleanly")
        trace=log.read_text(encoding="utf-8",errors="replace")
        if binding and not studio:
            check("KED_LINE_READY" not in trace, "Home started playback")
        check(not re.search(r"Exception:|MissingReferenceException|NullReferenceException|The referenced script .* is missing",trace),log)
    finally:
        if listener: listener.close()
        if proc.poll() is None: proc.terminate(); proc.wait(timeout=15)


def build(project, unity, target, qa, capture=False):
    name=project.name
    tag="capture" if capture else name
    target.mkdir()
    log=qa/(tag+"-build.log")
    command=[str(unity),"-batchmode","-quit","-buildTarget","Win64","-projectPath",str(project),
             "-executeMethod","PlayerPackager.BuildTemplate","-logFile",str(log)]
    result=subprocess.run(command,env=dict(os.environ,KED_BUILD_STAGE=str(target),
                          KED_CAPTURE_TEST="1" if capture else "0"),timeout=3600)
    print(tag, "Unity exit",result.returncode,flush=True)
    write(qa/(tag+"-build.json"),dict(command=command,exitCode=result.returncode))
    result.check_returncode()
    check("KED_BUILD_OK " in log.read_text(encoding="utf-8",errors="replace"),"Build success marker missing")


def run(name, args):
    project=ROOT/name
    subprocess.run([sys.executable, str(SCRIPTS/"verify-template.py"), str(project)],check=True,env=dict(os.environ,PYTHONUTF8="1"))
    version=re.search(r"(?m)^  bundleVersion: (\d+\.\d+\.\d+)\s*$",
                      (project/"ProjectSettings/ProjectSettings.asset").read_text(encoding="utf-8"))[1]
    check(re.fullmatch(r"(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)",version),"Invalid bundleVersion")
    samples=project_files(project)
    spec=SAMPLES[name]
    if name == "ked-template-classic":
        scene=(project/"Assets/Classic/Scenes/Classic.unity").read_text(encoding="utf-8")
        check(re.findall(r"(?m)^  projectFolder: (.+)$", scene) == [spec.folder],
              "Classic.unity and the packaged sample must use the same project")
    policy=contract(project/spec.folder,name,version)
    if policy["editVersion"]:
        dialogue_editor(project)
    out=args.output.resolve()
    if args.check:
        write(out/"contracts"/(name+".json"),dict(status="source-only", **policy))
        print(name,version,spec.title,spec.story,"minimumLauncher",policy["minimumLauncher"],"source OK")
        return
    check(os.name=="nt" and args.unity and args.unity.is_file(),"Windows and licensed Unity 6000.3.16f1 with Windows Build Support required")
    dest=out/"templates"/name/version
    if dest.exists():
        validate(dest/"template",name,version)
        raise FileExistsError(f"Preserving {name} {version}. Choose another output or increment bundleVersion.")
    dest.parent.mkdir(parents=True,exist_ok=True)
    qa=out/"qa"/name/(version+"-"+time.strftime("%Y%m%d-%H%M%S"))
    qa.mkdir(parents=True)
    with tempfile.TemporaryDirectory(prefix=".stage-",dir=dest.parent) as tmp:
        root=Path(tmp)
        build(project,args.unity,root/"build",qa)
        folder=root/"dist"
        stage(project,root/"build",folder/"template",name,version,samples)
        archive=package(folder/"template",folder,name,version)
        test=root/"독립 실행"
        release=read(folder/"release.json")["packages"]["win-x64"]
        check(release["sha256"] == digest(archive) and release["size"] == archive.stat().st_size,"ZIP changed")
        extract(archive,test,name,version)
        fingerprint=(folder/"ked-template.sha256").read_text().strip()
        check(digest(test/INVENTORY)==fingerprint, "Unpacked manifest changed")
        binding=dict(format="ked-player-selection/2", projectId=uuid.uuid4().hex,targetId=uuid.uuid4().hex,
                     templateId=name,version=version,fingerprint=fingerprint,contentVersion=1,saveVersion=1,story=spec.story)
        for studio in (True,False):
            mode="studioHome" if studio else "distributionHome"
            copy=root/("작품 "+mode)
            shutil.copytree(test/"Starter",copy)
            if studio:
                write(copy/"ked-player.json",binding)
                (copy/"ked-template.required").write_bytes(b"ked-player-selection/2")
            launch(test/"Player",copy,None,qa/(mode+".log"),binding=binding,studio=studio)
            if not studio:
                if name == "ked-template-classic":
                    launch(test/"Player", copy, spec.story, qa/"rejected.log",
                           binding=binding, expect_rejection=True)
                check(not (copy/"player.lock").exists() and not (copy/"player.log").exists(),"Distribution modified")
        if args.checker:
            check(args.ked_start and args.ked_start.is_file(),"Specify --ked-start")
            verifier=[str(args.checker.resolve())]
            if args.checker.suffix==".dll":
                verifier.insert(0,"dotnet")
            with (qa/"TemplateCheck.log").open("wb") as report:
                subprocess.run(verifier+[str(archive),fingerprint,str(args.ked_start.resolve())],
                               stdout=report,stderr=subprocess.STDOUT,check=True,timeout=300)
        for story in [None,spec.story]:
            copy=root/("견본 "+(story or "title"))
            shutil.copytree(test/"sample-project",copy)
            launch(test/"Player",copy,story,qa/((story or "title")+".log"))
        if args.capture:
            if spec.story == "summer_frequency":
                # Regression only. Never ship the previous Classic project in the new package.
                legacy = root/"모래 시장"
                copy_sample(project/"sample-project", legacy, project_files(project, "sample-project"))
                previous = dict(binding, story="dune_bazaar", projectId=uuid.uuid4().hex, targetId=uuid.uuid4().hex)
                write(legacy/"ked-player.json", previous)
                (legacy/"ked-template.required").write_bytes(b"ked-player-selection/2")
                launch(test/"Player", legacy, None, qa/"bazaar.log", binding=previous, studio=True)
            build(project,args.unity,root/"probe",qa,True)
            shots=qa/"screens"
            shots.mkdir()
            copy=root/"검수용 작품"
            shutil.copytree(test/"sample-project",copy)
            launch(root/"probe",copy,None,qa/"capture.log",shots)
            if spec.story=="cycle":
                compare(shots)
            else:
                for screen in ("title","settings","story","dialogue","dialogue-16x9","dialogue-21x9","dialogue-reset","save","load","backlog","choice","ending-a","ending-b","album","epilogue"):
                    path=shots/(screen+".png")
                    check(path.is_file() and path.read_bytes().startswith(b"\x89PNG\r\n\x1a\n"),"Missing Classic screen: "+screen)
        os.rename(folder,dest)
    print("Verified",dest)


if __name__=="__main__":
    parser=argparse.ArgumentParser()
    parser.add_argument("--template",choices=list(SAMPLES))
    parser.add_argument("--unity",type=Path)
    parser.add_argument("--output",type=Path,default=ROOT/"artifacts")
    parser.add_argument("--checker",type=Path)
    parser.add_argument("--ked-start",type=Path)
    parser.add_argument("--check",action="store_true")
    parser.add_argument("--capture",action="store_true")
    args=parser.parse_args()
    for name in ([args.template] if args.template else SAMPLES):
        run(name,args)
