"""Local contract tests use inert Launcher fixture bytes, never a distributable Player."""
import os
import shutil
from pathlib import Path
import tempfile
import unittest
import subprocess
import sys
from unittest.mock import patch
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import template_bundle as bundle


class TemplateTest(unittest.TestCase):
    def test_missing_or_wrong_platform(self):
        with tempfile.TemporaryDirectory() as d:
            root = Path(d)
            with self.assertRaises(ValueError):
                bundle.runtime_files(root)
            exe = root / bundle.EXE
            exe.write_bytes(b"test-player")
            with self.assertRaises(ValueError):
                bundle.inspect_pe(exe)

    def test_paths(self):
        for name in ("../save", "/absolute", "C:/test", "COM1.txt", "a\\b", "lpt0", "a/./b", "a ", "a:b", "conin$"):
            with self.assertRaises(ValueError, msg=name):
                bundle.safe(name)
        with tempfile.TemporaryDirectory() as d:
            root=Path(d)
            with zipfile.ZipFile(root/"bad.zip","x") as z:
                z.writestr("a.txt","a")
                z.writestr("A.txt","b")
            with self.assertRaises(ValueError):
                bundle.extract(root/"bad.zip",root/"out","ked-template-cycle","0.7.0")

    def test_schedule_generation(self):
        cycle = bundle.contract("ked-template-cycle","0.7.2")
        classic = bundle.contract("ked-template-classic","0.7.2")
        self.assertEqual(bundle.contract("ked-template-cycle","0.7.1")["editVersion"],0)
        self.assertEqual(cycle["editVersion"],1)
        self.assertEqual(cycle["minimumLauncher"],"0.9.0")
        self.assertIn("schedule",cycle["features"])
        self.assertNotIn("previewStart",cycle["features"])
        self.assertIn("previewStart",classic["features"])
        self.assertNotIn("schedule",classic["features"])

    def test_l08_packages(self):
        docs = Path(os.environ.get("KED_L08",bundle.ROOT/"ked-launcher/docs/L08"))
        if not docs.is_dir():
            self.skipTest("Set KED_L08")
        for name,spec in bundle.SAMPLES.items():
            with self.subTest(template=name), tempfile.TemporaryDirectory() as d:
                tmp = Path(d)
                project = tmp/name
                source = project/spec.folder
                cycle = "schedule" in spec.features
                fixture = docs/"fixtures"/("cycle" if cycle else "classic")
                bundle.copy_sample(fixture,source,[f for f in bundle.files(fixture) if f != "ked-project.json"])
                paths = (["assets/portraits/seoha/a/01.png", "assets/backgrounds/harbor.png",
                          "assets/backgrounds/cafe.png", "assets/backgrounds/library.png",
                          "assets/audio/tide.wav", "assets/audio/page.wav"] if cycle else
                         ["game/archive.json","game/ending.json","assets/backgrounds/cover.png",
                          "assets/backgrounds/booth_listen.png","assets/title/logo.png","assets/audio/reply.wav"])
                for path in paths:
                    file = source/path
                    file.parent.mkdir(parents=True,exist_ok=True)
                    file.write_bytes(b"{}")
                for path in ["Assets/Classic/UI/Fonts/OFL.txt","Assets/KedUI/Common/Fonts/OFL.txt",
                             "Assets/Game/Fonts/OFL.txt","Assets/TextMesh Pro/Fonts/LiberationSans - OFL.txt",
                             "Assets/TextMesh Pro/Sprites/EmojiOne Attribution.txt"]:
                    file = project/path
                    file.parent.mkdir(parents=True,exist_ok=True)
                    file.write_bytes(b"inert")
                build = tmp/"build"
                for path in bundle.BASE | {"GameAssembly.dll","symbols.pdb"}:
                    file = build/path
                    file.parent.mkdir(parents=True,exist_ok=True)
                    file.write_bytes(b"inert")
                root = tmp/"template"
                version = "0.7.2"
                with patch.object(bundle,"inspect_pe"), patch.object(bundle,"dialogue_editor",return_value=[file]*3):
                    bundle.stage(project,build,root,name,version,bundle.files(source))
                    archive = bundle.package(root,tmp,name,version)
                    bundle.extract(archive,tmp/"clean",name,version)
                    manifest = bundle.read(root/bundle.INVENTORY)
                    if shutil.which("pwsh"):
                        subprocess.run(["pwsh","-NoProfile","-Command",
                                        "if (!(Test-Json -LiteralPath $env:KED_MANIFEST -SchemaFile $env:KED_SCHEMA)) { exit 1 }"],
                                       env=dict(os.environ,KED_MANIFEST=str(root/bundle.INVENTORY),
                                                KED_SCHEMA=str(docs/"schemas/template.schema.json")),check=True)
                    self.assertEqual(manifest["format"],"ked-template/2")
                    self.assertEqual(manifest["launch"],"ked-launch/2")
                    self.assertNotIn("story",manifest)
                    self.assertFalse((root/"Player/symbols.pdb").exists())
                    fingerprint = bundle.digest(root/bundle.INVENTORY)
                    self.assertEqual(fingerprint,(tmp/"ked-template.sha256").read_text().strip())
                    ids = set()
                    for folder in ("Starter","sample-project"):
                        self.assertFalse((root/folder/"ked-project.json").exists())
                        copy = tmp/folder
                        info = bundle.materialize(root/folder,copy,manifest,fingerprint,distribution=True)
                        self.assertFalse((copy/"story").exists())
                        self.assertEqual(info["template"]["fingerprint"],fingerprint)
                        ids.add(info["projectId"])
                        bundle.validate_script(copy,manifest["features"])
                    self.assertEqual(len(ids),2)
                    (root/"Player/UnityPlayer.dll").write_bytes(b"tampered")
                    with self.assertRaises(ValueError):
                        bundle.validate(root,name,version)
                    with self.assertRaises(ValueError):
                        bundle.materialize(copy,tmp/"bad",manifest,fingerprint)

    def test_projects(self):
        for name,spec in bundle.SAMPLES.items():
            with self.subTest(template=name), tempfile.TemporaryDirectory() as d:
                tmp=Path(d)
                project=bundle.ROOT/name
                if not project.exists():
                    self.skipTest("Template checkout absent")
                if not (project/spec.folder/"game/script/index.json").is_file():
                    self.skipTest(name+" awaits L08 content")
                version="0.7.2" if (project/"Editor/dialogue.json").exists() else "0.7.1"
                build=tmp/"build"
                for key,value in {"KedPlayer.exe":"test-player","UnityPlayer.dll":"unity","GameAssembly.dll":"il2cpp",
                                  "KedPlayer_Data/globalgamemanagers":name,"symbols.pdb":"debug"}.items():
                    path=build/key
                    path.parent.mkdir(parents=True, exist_ok=True)
                    path.write_bytes(value.encode())
                root=tmp/"template"
                with patch.object(bundle,"inspect_pe"):
                    bundle.stage(project,build,root,name,version,bundle.project_files(project))
                    self.assertFalse((root/"Player/symbols.pdb").exists())
                    manifest=bundle.read(root/bundle.INVENTORY)
                    if name == "ked-template-classic":
                        self.assertEqual((manifest["name"],manifest["minimumLauncher"]),
                                         ("여름 주파수","0.9.1"))
                        for folder in ("sample-project","Starter"):
                            for path in ("story/project.vnproject.json",
                                         "game/script/index.json",
                                         "game/archive.json","game/ending.json","assets/title/logo.png"):
                                self.assertEqual(bundle.digest(project/("Starter" if folder == "Starter" and (project/"Starter").exists() else spec.folder)/path),
                                                 bundle.digest(root/folder/path))
                            self.assertFalse((root/folder/"ked-project.json").exists())
                        dialogue=bundle.read(root/"Editor/dialogue.json")
                        self.assertEqual(dialogue["background"],"assets/backgrounds/booth_listen.png")
                        self.assertNotIn("portrait",dialogue)
                    editor=name=="ked-template-classic" or version=="0.7.2"
                    self.assertEqual(manifest["editVersion"], 1 if editor else 0)
                    artwork={f["path"] for f in manifest["files"] if f["path"].startswith("Editor/")}
                    self.assertEqual(artwork, {"Editor/dialogue.json","Editor/dialogue_box.png",
                                               "Editor/speaker_nameplate.png"} if editor else set())
                    archive=bundle.package(root,tmp,name,version)
                    bundle.extract(archive,tmp/"clean",name,version)
                    fingerprint=bundle.digest(root/bundle.INVENTORY)
                    self.assertEqual(fingerprint,(tmp/"ked-template.sha256").read_text().strip())
                    self.assertEqual(bundle.digest(archive),bundle.read(tmp/"release.json")["packages"]["win-x64"]["sha256"])
                    checker=os.environ.get("KED_TEMPLATE_CHECK_DLL")
                    if checker:
                        print(name, "Launcher fixture runtime + real sample and starter",flush=True)
                        subprocess.run([os.environ.get("KED_DOTNET","dotnet"),checker,str(archive),fingerprint,os.environ["KED_START"]],check=True)
                    (root/"Player/UnityPlayer.dll").write_bytes(b"tampered")
                    with self.assertRaises(ValueError):
                        bundle.validate(root,name,version)


if __name__=="__main__":
    unittest.main()
