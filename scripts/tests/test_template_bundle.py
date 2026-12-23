"""Local contract tests use inert Launcher fixture bytes, never a distributable Player."""
import os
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
        with patch.object(bundle,"validate_sample", return_value="0.6"):
            def cycle(version):
                return bundle.contract(None,"ked-template-cycle",version)
            self.assertEqual(cycle("0.7.1")["editVersion"],0)
            self.assertEqual(cycle("0.7.2")["editVersion"],1)
            self.assertEqual(cycle("0.7.2")["minimumLauncher"],"0.9.0")

    def test_projects(self):
        for name,spec in bundle.SAMPLES.items():
            story=spec.story
            with self.subTest(template=name), tempfile.TemporaryDirectory() as d:
                tmp=Path(d)
                project=bundle.ROOT/name
                if not project.exists():
                    continue
                version="0.7.2" if (project/"Editor/dialogue.json").exists() else "0.7.1"
                build=tmp/"build"
                for key,value in {"KedPlayer.exe":"test-player","UnityPlayer.dll":"unity","GameAssembly.dll":"il2cpp",
                                  "KedPlayer_Data/globalgamemanagers":story,"symbols.pdb":"debug"}.items():
                    path=build/key
                    path.parent.mkdir(parents=True, exist_ok=True)
                    path.write_bytes(value.encode())
                root=tmp/"template"
                with patch.object(bundle,"inspect_pe"):
                    bundle.stage(project,build,root,name,version,bundle.project_files(project))
                    self.assertFalse((root/"Player/symbols.pdb").exists())
                    manifest=bundle.read(root/bundle.INVENTORY)
                    if name == "ked-template-classic":
                        self.assertEqual((manifest["name"],manifest["story"],manifest["minimumLauncher"]),
                                         ("여름 주파수","summer_frequency","0.9.1"))
                        for folder in ("sample-project","Starter"):
                            for path in ("stories/summer_frequency/summer_frequency.vnproject.json",
                                         "game/story/summer_frequency/summer_frequency_01_booth.yarn",
                                         "game/archive.json","game/ending.json","assets/title/logo.png"):
                                self.assertEqual(bundle.digest(project/"summer-project"/path),
                                                 bundle.digest(root/folder/path))
                            self.assertFalse((root/folder/"stories/dune_bazaar").exists())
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
