using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ked.Presentation.Tests
{
    /// <summary>
    /// 프로젝트의 그림(ProjectPictures) — assets/&lt;종류&gt;/&lt;키&gt;.png를 읽는 길(docs/PLAN_player.md §5 · P4).
    ///
    /// 고정하는 규율:
    ///   · 키는 종류 폴더 아래 경로(확장자 없음) · 대소문자를 가리지 않는다 · 하위 폴더도 키의 일부다.
    ///   · 그림은 가운데 축 · 100 px/unit · 파일의 픽셀 크기 그대로다.
    ///   · 없는 그림은 알리고(키마다 한 번) null. assets/ 밖을 가리키는 키는 읽지 않는다.
    ///   · 다시 훑기는 한 박자 동안 그대로인 변화만 받는다 — 바뀐 그림은 그것 하나만 다시 읽는다.
    /// 그림은 시험 안에서 짓는다(견본의 그림에 기대지 않는다).
    /// </summary>
    public sealed class ProjectPicturesTests
    {
        private string _project;
        private string _assets;

        [Test]
        public void R03ProjectAssets() => R03PlayerTests.VerifyAssets();

        [SetUp]
        public void SetUp()
        {
            _project = Path.Combine(Path.GetTempPath(), "ked-pictures-" + System.Guid.NewGuid().ToString("N"));
            _assets = Path.Combine(_project, ProjectPictures.AssetsFolderName);
            Directory.CreateDirectory(_assets);
        }

        [TearDown]
        public void TearDown()
        {
            ProjectPictures.Close();

            if (Directory.Exists(_project))
                Directory.Delete(_project, recursive: true);
        }

        // 넓이 · 높이가 정해진 PNG를 assets/ 아래에 쓴다.
        private void WritePng(string relativePath, int width, int height)
        {
            string path = Path.Combine(_assets, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            Texture2D texture = new(width, height, TextureFormat.RGBA32, false);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
        }

        [Test]
        public void 종류_폴더의_키로_그림을_읽는다_가운데_축_100px_원본_크기()
        {
            WritePng("backgrounds/dune.png", 64, 32);
            ProjectPictures.UseFolder(_assets);

            Sprite sprite = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, "dune");

            Assert.IsNotNull(sprite);
            Assert.AreEqual(new Vector2(64, 32), sprite.rect.size);
            Assert.AreEqual(100f, sprite.pixelsPerUnit);
            Assert.AreEqual(new Vector2(32, 16), sprite.pivot, "축은 가운데");
        }

        [Test]
        public void 키는_대소문자를_가리지_않고_하위_폴더도_키의_일부다()
        {
            WritePng("emojis/Ep1/Angry.png", 8, 8);
            ProjectPictures.UseFolder(_assets);

            Assert.IsNotNull(ProjectPictures.Resolve(ProjectPictures.EmojisFolder, "ep1/angry"));
            Assert.AreSame(
                ProjectPictures.Resolve(ProjectPictures.EmojisFolder, "EP1/ANGRY"),
                ProjectPictures.Resolve(ProjectPictures.EmojisFolder, "ep1/angry"),
                "같은 그림은 한 번만 읽어 쥔다");
        }

        [Test]
        public void 초상과_배경은_줄인_판을_만들고_나머지는_만들지_않는다()
        {
            WritePng("portraits/kai/a/01.png", 64, 64);
            WritePng("cutin-panels/star.png", 64, 64);
            ProjectPictures.UseFolder(_assets);

            Sprite portrait = ProjectPictures.ResolveFile("portraits/kai/a/01.png");
            Sprite panel = ProjectPictures.Resolve(ProjectPictures.CutInPanelsFolder, "star");

            Assert.Greater(portrait.texture.mipmapCount, 1);
            Assert.AreEqual(FilterMode.Trilinear, portrait.texture.filterMode);
            Assert.AreEqual(1, panel.texture.mipmapCount);
            Assert.AreEqual(FilterMode.Bilinear, panel.texture.filterMode);
        }

        [Test]
        public void 없는_그림은_키마다_한_번_알리고_null()
        {
            Directory.CreateDirectory(Path.Combine(_assets, "popups"));
            ProjectPictures.UseFolder(_assets);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("그림이 없다 — assets/popups/letter.png"));

            Assert.IsNull(ProjectPictures.Resolve(ProjectPictures.PopupsFolder, "letter"));
            Assert.IsNull(ProjectPictures.Resolve(ProjectPictures.PopupsFolder, "letter"));   // 두 번째는 알리지 않는다
        }

        [Test]
        public void assets_폴더가_없으면_그림마다가_아니라_한_줄로_알린다()
        {
            Directory.Delete(_assets);
            ProjectPictures.UseFolder(_assets);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("assets/ 폴더가 없다"));

            Assert.IsNull(ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, "a"));
            Assert.IsNull(ProjectPictures.Resolve(ProjectPictures.EmojisFolder, "b"));
        }

        [Test]
        public void assets_밖을_가리키는_키는_읽지_않는다()
        {
            WritePng("backgrounds/a.png", 4, 4);
            ProjectPictures.UseFolder(_assets);

            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Invalid EmojiImage key"));

            Assert.IsNull(ProjectPictures.Resolve(ProjectPictures.EmojisFolder, "../backgrounds/a"));
        }

        [Test]
        public void 바뀐_그림은_한_박자_뒤에_그것_하나만_다시_읽는다()
        {
            WritePng("backgrounds/a.png", 4, 4);
            WritePng("backgrounds/b.png", 4, 4);
            ProjectPictures.UseFolder(_assets);

            Sprite a = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, "a");
            Sprite b = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, "b");

            WritePng("backgrounds/a.png", 8, 6);

            Assert.IsFalse(ProjectPictures.Rescan(), "처음 본 변화는 한 박자 기다린다(저장하는 중일 수 있다)");
            Assert.IsTrue(ProjectPictures.Rescan(), "그대로면 받는다");

            Sprite a2 = ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, "a");

            Assert.AreNotSame(a, a2);
            Assert.AreEqual(new Vector2(8, 6), a2.rect.size);
            Assert.AreSame(b, ProjectPictures.Resolve(ProjectPictures.BackgroundsFolder, "b"), "바뀌지 않은 그림은 그대로 둔다");
            Assert.IsFalse(ProjectPictures.Rescan(), "받은 뒤로는 조용하다");
        }

        [Test]
        public void 새_그림과_지운_그림은_목록에_더하고_빼며_판이_오른다()
        {
            WritePng("portraits/kai/a/01.png", 4, 4);
            ProjectPictures.UseFolder(_assets);

            int revision = ProjectPictures.Revision;

            WritePng("portraits/kai/a/02.png", 4, 4);
            File.Delete(Path.Combine(_assets, "portraits", "kai", "a", "01.png"));

            ProjectPictures.Rescan();
            Assert.IsTrue(ProjectPictures.Rescan());

            CollectionAssert.AreEquivalent(new[] { "portraits/kai/a/02.png" }, ProjectPictures.Files.ToArray());
            Assert.Greater(ProjectPictures.Revision, revision, "초상의 표를 다시 지을 때를 알린다");
        }

        [Test]
        public void PNG가_아닌_파일은_없는_것으로_본다()
        {
            Directory.CreateDirectory(Path.Combine(_assets, "backgrounds"));
            File.WriteAllBytes(Path.Combine(_assets, "backgrounds", "a.jpg"), new byte[] { 1, 2, 3 });
            ProjectPictures.UseFolder(_assets);

            CollectionAssert.IsEmpty(ProjectPictures.Files.ToArray());
        }
    }
}
