using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace Ked.Presentation.Tests
{
    /// <summary>
    /// 인물의 설정(ProjectCharacters) — assets/portraits/&lt;인물&gt;/character.json을 표 둘에 채운다(docs/PLAN_player.md §5.2 · P4).
    ///
    /// 고정하는 규율:
    ///   · 배율 · 자리는 앵커 표에, 이모지의 자리(인물 · 옷마다)는 로케이터 표에 든다.
    ///   · 적지 않은 칸은 기본값이다. 파일이 없는 인물은 표에 없다(부르는 쪽이 기본값을 쓴다).
    ///   · 깨진 파일은 까닭을 돌려주고 그 인물만 빠진다 — 반쪽이 들어가지 않는다.
    /// 인물의 이름과 값은 지어낸 것이다.
    /// </summary>
    public sealed class ProjectCharactersTests
    {
        private string _portraits;
        private RoleAnchorTuningDBSO _anchors;
        private EmojiLocatorTuningDBSO _locators;

        [SetUp]
        public void SetUp()
        {
            _portraits = Path.Combine(Path.GetTempPath(), "ked-characters-" + System.Guid.NewGuid().ToString("N"), "portraits");
            Directory.CreateDirectory(_portraits);
            _anchors = ScriptableObject.CreateInstance<RoleAnchorTuningDBSO>();
            _locators = ScriptableObject.CreateInstance<EmojiLocatorTuningDBSO>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_anchors);
            Object.DestroyImmediate(_locators);
            Directory.Delete(Path.GetDirectoryName(_portraits), recursive: true);
        }

        private void Write(string character, string json)
        {
            string folder = Path.Combine(_portraits, character);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, ProjectCharacters.FileName), json);
        }

        [Test]
        public void 배율과_자리는_앵커_표에_이모지의_자리는_로케이터_표에_든다()
        {
            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5, ""offset"": [10, 220],
                             ""emoji"": [0, 900], ""outfits"": { ""sit"": { ""emoji"": [20, 600] } } }");

            CollectionAssert.IsEmpty(ProjectCharacters.Fill(_portraits, _anchors, _locators));

            Assert.That(_anchors.TryGet("KAI", out RoleAnchorTuningDBSO.Entry anchor), Is.True, "이름은 대소문자를 가리지 않는다");
            Assert.That(anchor.visualScale, Is.EqualTo(0.5f));
            Assert.That(anchor.offset, Is.EqualTo(new Vector2(10f, 220f)));

            Assert.That(_locators.TryResolve("kai", "sit", out Vector2 sit), Is.True);
            Assert.That(sit, Is.EqualTo(new Vector2(20f, 600f)));
            Assert.That(_locators.TryResolve("kai", "a", out Vector2 other), Is.True, "옷의 값이 없으면 인물의 값");
            Assert.That(other, Is.EqualTo(new Vector2(0f, 900f)));
        }

        [Test]
        public void 적지_않은_칸은_기본값이고_파일이_없는_인물은_표에_없다()
        {
            Write("kai", @"{ ""format"": ""ked-character/1"" }");
            Directory.CreateDirectory(Path.Combine(_portraits, "rin"));

            CollectionAssert.IsEmpty(ProjectCharacters.Fill(_portraits, _anchors, _locators));

            Assert.That(_anchors.TryGet("kai", out RoleAnchorTuningDBSO.Entry anchor), Is.True);
            Assert.That(anchor.visualScale, Is.EqualTo(1f));
            Assert.That(anchor.offset, Is.EqualTo(Vector2.zero));
            Assert.That(_locators.TryResolve("kai", "", out _), Is.False, "이모지의 자리를 적지 않았으면 무대의 기본 자리");
            Assert.That(_anchors.TryGet("rin", out _), Is.False);
        }

        [Test]
        public void 깨진_파일은_까닭을_돌려주고_그_인물만_빠진다()
        {
            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5 }");
            Write("mio", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5, ""emoji"": [0] }");
            Write("rin", @"{ ""scale"": 0.5 ");

            var problems = ProjectCharacters.Fill(_portraits, _anchors, _locators);

            Assert.That(problems.Count, Is.EqualTo(2));
            StringAssert.Contains("mio", problems[0]);
            StringAssert.Contains("rin", problems[1]);
            Assert.That(_anchors.TryGet("kai", out _), Is.True);
            Assert.That(_anchors.TryGet("mio", out _), Is.False, "반쪽이 들어가지 않는다");
        }

        [Test]
        public void format이_다르면_읽지_않는다()
        {
            Write("kai", @"{ ""format"": ""ked-character/2"", ""scale"": 0.5 }");

            Assert.That(ProjectCharacters.Fill(_portraits, _anchors, _locators).Count, Is.EqualTo(1));
            Assert.That(_anchors.TryGet("kai", out _), Is.False);
        }

        [Test]
        public void 다시_채우면_전의_값은_사라진다()
        {
            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5 }");
            ProjectCharacters.Fill(_portraits, _anchors, _locators);

            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.25 }");
            ProjectCharacters.Fill(_portraits, _anchors, _locators);

            Assert.That(_anchors.TryGet("kai", out RoleAnchorTuningDBSO.Entry anchor), Is.True);
            Assert.That(anchor.visualScale, Is.EqualTo(0.25f));
        }

        [Test]
        public void 폴더가_없으면_표가_빈다()
        {
            Assert.That(ProjectCharacters.Fill(Path.Combine(_portraits, "none"), _anchors, _locators), Is.Empty);
            Assert.That(_anchors.TryGet("kai", out _), Is.False);
        }
    }
}
