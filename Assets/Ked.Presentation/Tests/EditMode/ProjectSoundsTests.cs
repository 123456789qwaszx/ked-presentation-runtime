using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ked.Presentation.Tests
{
    /// <summary>
    /// 프로젝트의 소리(ProjectSounds · WavReader) — assets/&lt;키&gt;.wav를 읽는 길(docs/PLAN_player.md §5 · §7.7 · P5).
    ///
    /// 고정하는 규율:
    ///   · 키는 대본에 적는 그대로(audio/&lt;이름&gt;) — assets/ 아래 경로(확장자 없음) · 대소문자를 가리지 않는다.
    ///   · WAV(PCM 8 · 16 · 24 · 32비트 · 부동소수 32비트)를 기다리지 않고 바로 푼다. 그 밖은 까닭을 알린다.
    ///   · 없는 소리는 알리고(키마다 한 번) null. assets/ 밖을 가리키는 키는 읽지 않는다.
    ///   · 다시 훑기는 한 박자 동안 그대로인 변화만 받는다 — 바뀐 소리는 그것 하나만 다시 읽는다.
    /// 소리는 시험 안에서 짓는다(견본의 소리에 기대지 않는다).
    /// </summary>
    public sealed class ProjectSoundsTests
    {
        private string _project;
        private string _assets;

        [SetUp]
        public void SetUp()
        {
            _project = Path.Combine(Path.GetTempPath(), "ked-sounds-" + Guid.NewGuid().ToString("N"));
            _assets = Path.Combine(_project, ProjectPictures.AssetsFolderName);
            Directory.CreateDirectory(Path.Combine(_assets, ProjectSounds.AudioFolder));
        }

        [TearDown]
        public void TearDown()
        {
            ProjectSounds.Close();

            if (Directory.Exists(_project))
                Directory.Delete(_project, recursive: true);
        }

        // PCM WAV를 바이트로 짓는다 — 표본은 채널이 번갈아 든 값(bits에 맞는 정수).
        private static byte[] Wav(int channels, int sampleRate, int bits, int[] samples, ushort format = 1, bool extensible = false)
        {
            int bytesPerSample = bits / 8;
            int dataLength = samples.Length * bytesPerSample;
            int fmtLength = extensible ? 40 : 16;

            using MemoryStream stream = new();
            using BinaryWriter w = new(stream);

            w.Write(new[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' });
            w.Write(4 + 8 + fmtLength + 8 + dataLength);
            w.Write(new[] { (byte)'W', (byte)'A', (byte)'V', (byte)'E' });

            w.Write(new[] { (byte)'f', (byte)'m', (byte)'t', (byte)' ' });
            w.Write(fmtLength);
            w.Write(extensible ? (ushort)0xFFFE : format);
            w.Write((ushort)channels);
            w.Write(sampleRate);
            w.Write(sampleRate * channels * bytesPerSample);
            w.Write((ushort)(channels * bytesPerSample));
            w.Write((ushort)bits);

            if (extensible)
            {
                w.Write((ushort)22);
                w.Write((ushort)bits);
                w.Write(0);
                w.Write(format);
                w.Write(new byte[14]);
            }

            w.Write(new[] { (byte)'d', (byte)'a', (byte)'t', (byte)'a' });
            w.Write(dataLength);

            foreach (int sample in samples)
            {
                switch (bits)
                {
                    case 8: w.Write((byte)sample); break;
                    case 16: w.Write((short)sample); break;
                    case 24: w.Write((byte)(sample & 0xFF)); w.Write((byte)((sample >> 8) & 0xFF)); w.Write((byte)((sample >> 16) & 0xFF)); break;
                    default: w.Write(sample); break;
                }
            }

            return stream.ToArray();
        }

        private void WriteSound(string relativePath, byte[] bytes)
        {
            string path = Path.Combine(_assets, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
        }

        // ── WavReader ──────────────────────────────────────────────────────

        [Test]
        public void WAV_16비트_두_채널을_번갈아_든_표본으로_푼다()
        {
            byte[] bytes = Wav(2, 22050, 16, new[] { 0, 16384, -32768, 32767 });

            Assert.IsTrue(WavReader.TryRead(bytes, out WavReader.Wav wav, out string problem), problem);
            Assert.AreEqual(2, wav.Channels);
            Assert.AreEqual(22050, wav.SampleRate);
            Assert.AreEqual(2, wav.Frames);
            Assert.AreEqual(0f, wav.Samples[0], 1e-6f);
            Assert.AreEqual(0.5f, wav.Samples[1], 1e-6f);
            Assert.AreEqual(-1f, wav.Samples[2], 1e-6f);
            Assert.AreEqual(32767f / 32768f, wav.Samples[3], 1e-6f);
        }

        [Test]
        public void WAV_8비트는_128이_가운데고_24비트는_부호를_넓힌다()
        {
            Assert.IsTrue(WavReader.TryRead(Wav(1, 8000, 8, new[] { 128, 0, 255 }), out WavReader.Wav eight, out _));
            Assert.AreEqual(new[] { 0f, -1f, 127f / 128f }, eight.Samples);

            Assert.IsTrue(WavReader.TryRead(Wav(1, 8000, 24, new[] { 0x400000, -0x800000 }), out WavReader.Wav wide, out _));
            Assert.AreEqual(0.5f, wide.Samples[0], 1e-6f);
            Assert.AreEqual(-1f, wide.Samples[1], 1e-6f);
        }

        [Test]
        public void 넓힌_형식은_그_안의_형식으로_읽는다()
        {
            Assert.IsTrue(WavReader.TryRead(Wav(1, 8000, 16, new[] { 16384 }, extensible: true), out WavReader.Wav wav, out string problem), problem);
            Assert.AreEqual(0.5f, wav.Samples[0], 1e-6f);
        }

        [Test]
        public void 받지_않는_형식은_까닭을_돌려준다()
        {
            Assert.IsFalse(WavReader.TryRead(new byte[] { 1, 2, 3 }, out _, out string notWav));
            StringAssert.Contains("WAV(RIFF/WAVE)가 아니다", notWav);

            // 형식 2(ADPCM) — 압축한 WAV는 읽지 않는다.
            Assert.IsFalse(WavReader.TryRead(Wav(1, 8000, 16, new[] { 0 }, format: 2), out _, out string adpcm));
            StringAssert.Contains("받지 않는 형식", adpcm);

            Assert.IsFalse(WavReader.TryRead(Wav(1, 8000, 16, new int[0]), out _, out string empty));
            StringAssert.Contains("비었다", empty);
        }

        // ── ProjectSounds ──────────────────────────────────────────────────

        [Test]
        public void 대본의_키로_assets_audio의_WAV를_읽는다()
        {
            WriteSound("audio/dune_wind.wav", Wav(2, 22050, 16, new[] { 0, 0, 100, 100, 200, 200 }));
            ProjectSounds.UseFolder(_assets);

            AudioClip clip = ProjectSounds.Resolve("audio/dune_wind");

            Assert.IsNotNull(clip);
            Assert.AreEqual(2, clip.channels);
            Assert.AreEqual(22050, clip.frequency);
            Assert.AreEqual(3, clip.samples);
            Assert.AreSame(clip, ProjectSounds.Resolve("AUDIO/Dune_Wind"), "대소문자를 가리지 않고, 같은 소리는 한 번만 읽어 쥔다");
        }

        [Test]
        public void 없는_소리는_키마다_한_번_알리고_null()
        {
            ProjectSounds.UseFolder(_assets);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("소리가 없다 — assets/audio/step.wav"));

            Assert.IsNull(ProjectSounds.Resolve("audio/step"));
            Assert.IsNull(ProjectSounds.Resolve("audio/step"));   // 두 번째는 알리지 않는다
        }

        [Test]
        public void audio로_시작하지_않는_키는_어디에_두는지_알린다()
        {
            ProjectSounds.UseFolder(_assets);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("audio/로 시작해야 한다"));

            Assert.IsNull(ProjectSounds.Resolve("step"));
        }

        [Test]
        public void audio_폴더가_없으면_소리마다가_아니라_한_줄로_알린다()
        {
            Directory.Delete(Path.Combine(_assets, ProjectSounds.AudioFolder));
            ProjectSounds.UseFolder(_assets);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("assets/audio/ 폴더가 없다"));

            Assert.IsNull(ProjectSounds.Resolve("audio/a"));
            Assert.IsNull(ProjectSounds.Resolve("audio/b"));
        }

        [Test]
        public void assets_밖을_가리키는_키는_읽지_않는다()
        {
            ProjectSounds.UseFolder(_assets);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("assets/ 밖을 가리킨다"));

            Assert.IsNull(ProjectSounds.Resolve("../secret"));
        }

        [Test]
        public void WAV로_읽을_수_없는_파일은_까닭과_함께_알린다()
        {
            WriteSound("audio/broken.wav", new byte[] { 1, 2, 3, 4 });
            ProjectSounds.UseFolder(_assets);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("WAV로 읽을 수 없다 — assets/audio/broken.wav"));

            Assert.IsNull(ProjectSounds.Resolve("audio/broken"));
        }

        [Test]
        public void 바뀐_소리는_한_박자_뒤에_그것_하나만_다시_읽는다()
        {
            WriteSound("audio/a.wav", Wav(1, 8000, 16, new[] { 1, 2 }));
            WriteSound("audio/b.wav", Wav(1, 8000, 16, new[] { 1, 2 }));
            ProjectSounds.UseFolder(_assets);

            AudioClip a = ProjectSounds.Resolve("audio/a");
            AudioClip b = ProjectSounds.Resolve("audio/b");

            WriteSound("audio/a.wav", Wav(1, 8000, 16, new[] { 1, 2, 3, 4, 5 }));

            Assert.IsFalse(ProjectSounds.Rescan(), "처음 본 변화는 한 박자 기다린다(저장하는 중일 수 있다)");
            Assert.IsTrue(ProjectSounds.Rescan(), "그대로면 받는다");

            AudioClip a2 = ProjectSounds.Resolve("audio/a");

            Assert.AreNotSame(a, a2);
            Assert.AreEqual(5, a2.samples);
            Assert.IsTrue(a != null, "옛 소리는 아직 흐를 수 있어 이야기를 닫을 때까지 쥔다");
            Assert.AreSame(b, ProjectSounds.Resolve("audio/b"), "바뀌지 않은 소리는 그대로 둔다");
            Assert.IsFalse(ProjectSounds.Rescan(), "받은 뒤로는 조용하다");
        }

        [Test]
        public void 새_소리와_지운_소리는_목록에_더하고_뺀다()
        {
            WriteSound("audio/a.wav", Wav(1, 8000, 16, new[] { 1 }));
            ProjectSounds.UseFolder(_assets);

            WriteSound("audio/ep1/b.wav", Wav(1, 8000, 16, new[] { 1 }));
            File.Delete(Path.Combine(_assets, "audio", "a.wav"));

            ProjectSounds.Rescan();
            Assert.IsTrue(ProjectSounds.Rescan());

            CollectionAssert.AreEquivalent(new[] { "audio/ep1/b.wav" }, ProjectSounds.Files.ToArray());
            Assert.IsNotNull(ProjectSounds.Resolve("audio/ep1/b"), "하위 폴더도 키의 일부다");
        }

        [Test]
        public void 이야기를_닫으면_쥔_소리를_놓는다()
        {
            WriteSound("audio/a.wav", Wav(1, 8000, 16, new[] { 1 }));
            ProjectSounds.UseFolder(_assets);

            AudioClip a = ProjectSounds.Resolve("audio/a");
            ProjectSounds.ReleaseAll();

            Assert.IsTrue(a == null, "놓은 소리는 없어진다");
            Assert.IsNotNull(ProjectSounds.Resolve("audio/a"), "목록은 그대로라 다시 부르면 다시 읽는다");
        }
    }
}
