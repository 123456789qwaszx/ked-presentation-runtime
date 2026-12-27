using System;
using System.IO;
using System.Text.RegularExpressions;
using Ked.AssetKeys;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ked.Presentation.Tests
{
    public sealed class R03PlayerTests
    {
        [Test]
        public void RuntimeFiles() => VerifyAssets();

        public static void VerifyAssets()
        {
            string fixture = Environment.GetEnvironmentVariable("KED_R03_KEYS") ??
                Path.GetFullPath("../ked-launcher/docs/R03/fixtures/keys.json");
            if (!File.Exists(fixture)) Assert.Ignore("Set KED_R03_KEYS to R03/fixtures/keys.json");
            var cases = JObject.Parse(File.ReadAllText(fixture));
            string project = Path.Combine(Application.temporaryCachePath, "여름 작품 " + Guid.NewGuid().ToString("N"));
            string assets = Path.Combine(project,"assets");
            Directory.CreateDirectory(assets);
            try
            {
                foreach (var row in cases["valid"])
                {
                    string file = Path.Combine(project,(string)row[1]);
                    Directory.CreateDirectory(Path.GetDirectoryName(file));
                    if ((string)row[0] == "Audio") WriteWav(file, (string)row[2] == "summer" ? 64 : 128);
                    else WritePng(file, (string)row[2] == "night/room" ? 16 : 8);
                }

                Directory.CreateDirectory(Path.Combine(assets,"title"));
                WritePng(Path.Combine(assets,"title/Logo.png"),32);
                ProjectPictures.UseFolder(assets);
                ProjectSounds.UseFolder(assets);
                Assert.AreEqual(32, ProjectPictures.ResolveFile("title/Logo.png").rect.width);
                Assert.IsNull(ProjectPictures.ResolveFile("title/logo.png"));
                Assert.AreEqual("assets/audio/se/Bell.wav", ProjectSounds.FindPath("se/bell"));
                Assert.AreEqual("assets/backgrounds/School/Room.PNG",
                    ProjectPictures.FindPath(AssetKind.Background,"school/room"));
                foreach (var row in cases["valid"])
                {
                    string name = ((string)row[1]).Substring("assets/".Length);
                    string key = (string)row[2];
                    if ((string)row[0] == "Audio")
                    {
                        var clip = ProjectSounds.Resolve(key);
                        Assert.AreEqual(name, clip.name);
                        Assert.AreEqual(key == "summer" ? 64 : 128, clip.samples);
                    }
                    else
                    {
                        var sprite = ProjectPictures.Resolve(name.Split('/')[0], key);
                        Assert.AreEqual(name, sprite.name);
                        Assert.AreEqual(key == "night/room" ? 16 : 8, sprite.rect.width);
                    }
                }

                foreach (var row in cases["invalid"])
                {
                    string kind = (string)row[0], key = (string)row[1];
                    LogAssert.Expect(LogType.Error, new Regex("Invalid .* key|Expected a one-"));
                    if (kind == "Audio") Assert.IsNull(ProjectSounds.Resolve(key));
                    else Assert.IsNull(ProjectPictures.Resolve(kind == "Portrait" ? "portraits" : "backgrounds", key));
                }
                foreach (var row in cases["collision"])
                {
                    var kind = (AssetKind)Enum.Parse(typeof(AssetKind), (string)row[0]);
                    string a = (string)row[1], b = (string)row[2];
                    var error = Assert.Throws<FormatException>(() => new AssetIndex(new[] { (kind,a), (kind,b) }));
                    Assert.That(error.Message, Does.Contain(a).And.Contain(b));
                }

                var stand = new StandRequest { Figure = new StandFigure { Character = "MINA", Expression = "1" },
                    Background = "School/room" };
                Assert.True(stand.TryResolve(ProjectPictures.Files,out var resolved,out var problem), problem);
                Assert.AreEqual("01", resolved.Figure.Expression);
                Assert.AreEqual("school/room", resolved.Background);
                LogAssert.Expect(LogType.Error, new Regex("그림이 없다"));
                Assert.IsNull(ProjectPictures.Resolve("backgrounds","room"));

                var old = ProjectPictures.Resolve("portraits","mina/a/1");
                Assert.AreSame(old, ProjectPictures.Resolve("portraits","MINA/a/01"));
                Assert.NotNull(old);
                string second = Path.Combine(assets,"portraits/Mina/a/01.png");
                WritePng(second, 24);
                LogAssert.Expect(LogType.Error, new Regex(@"Duplicate Portrait.*(?=.*assets/portraits/Mina/a/1\.png)(?=.*assets/portraits/Mina/a/01\.png)"));
                Assert.True(ProjectPictures.Rescan());
                Assert.IsNull(ProjectPictures.Resolve("portraits","mina/a/1"));
                File.Delete(Path.Combine(assets,"portraits/Mina/a/1.png"));
                Assert.False(ProjectPictures.Rescan());
                Assert.True(ProjectPictures.Rescan());
                Assert.AreEqual(24, ProjectPictures.Resolve("portraits","mina/a/1").rect.width);

                string bell = Path.Combine(assets,"audio/se/Bell.wav");
                var prior = ProjectSounds.Resolve("se/bell");
                File.WriteAllBytes(bell, new byte[] { 0 });
                Assert.False(ProjectSounds.Rescan());
                Assert.True(ProjectSounds.Rescan());
                LogAssert.Expect(LogType.Error, new Regex("WAV로 읽을 수 없다"));
                Assert.IsNull(ProjectSounds.Resolve("se/bell"));
                WriteWav(bell,256);
                Assert.False(ProjectSounds.Rescan());
                Assert.True(ProjectSounds.Rescan());
                Assert.AreEqual(256, ProjectSounds.Resolve("SE/bell").samples);
                Assert.AreNotSame(prior, ProjectSounds.Resolve("se/bell"));
                Debug.Log($"R03 PASS platform={Application.platform} school=8 night=16 se/bell=128→256 face=1/01");
            }
            finally
            {
                ProjectPictures.Close();
                ProjectSounds.Close();
                Directory.Delete(project,true);
            }
        }

        private static void WritePng(string path, int size)
        {
            var image = new Texture2D(size,8,TextureFormat.RGBA32,false);
            try
            {
                for (int y=0; y<8; y++)
                    for (int x=0; x<size; x++)
                        image.SetPixel(x,y,size == 16 ? Color.blue : Color.red);
                image.Apply();
                File.WriteAllBytes(path,image.EncodeToPNG());
            }
            finally
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(image);
                else UnityEngine.Object.DestroyImmediate(image);
            }
        }

        private static void WriteWav(string path, int samples)
        {
            using var w = new BinaryWriter(File.Create(path));
            w.Write("RIFF".ToCharArray());
            w.Write(36 + samples*2);
            w.Write("WAVEfmt ".ToCharArray());
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(8000);
            w.Write(16000);
            w.Write((short)2);
            w.Write((short)16);
            w.Write("data".ToCharArray());
            w.Write(samples*2);
            w.Write(new byte[samples*2]);
        }
    }
}
