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
    ///   · 옷마다의 배율 · 자리(N3 — 플레이어 0.5부터): 옷에 적지 않은 칸은 칸마다 인물의 값. 옷 항목이 없으면 인물의 값.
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

            Assert.That(_anchors.TryGet("KAI", "", out RoleAnchorTuningDBSO.Entry anchor), Is.True, "이름은 대소문자를 가리지 않는다");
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

            Assert.That(_anchors.TryGet("kai", "", out RoleAnchorTuningDBSO.Entry anchor), Is.True);
            Assert.That(anchor.visualScale, Is.EqualTo(1f));
            Assert.That(anchor.offset, Is.EqualTo(Vector2.zero));
            Assert.That(_locators.TryResolve("kai", "", out _), Is.False, "이모지의 자리를 적지 않았으면 무대의 기본 자리");
            Assert.That(_anchors.TryGet("rin", "", out _), Is.False);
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
            Assert.That(_anchors.TryGet("kai", "", out _), Is.True);
            Assert.That(_anchors.TryGet("mio", "", out _), Is.False, "반쪽이 들어가지 않는다");
        }

        [Test]
        public void format이_다르면_읽지_않는다()
        {
            Write("kai", @"{ ""format"": ""ked-character/2"", ""scale"": 0.5 }");

            Assert.That(ProjectCharacters.Fill(_portraits, _anchors, _locators).Count, Is.EqualTo(1));
            Assert.That(_anchors.TryGet("kai", "", out _), Is.False);
        }

        [Test]
        public void 다시_채우면_전의_값은_사라진다()
        {
            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5 }");
            ProjectCharacters.Fill(_portraits, _anchors, _locators);

            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.25 }");
            ProjectCharacters.Fill(_portraits, _anchors, _locators);

            Assert.That(_anchors.TryGet("kai", "", out RoleAnchorTuningDBSO.Entry anchor), Is.True);
            Assert.That(anchor.visualScale, Is.EqualTo(0.25f));
        }

        [Test]
        public void 폴더가_없으면_표가_빈다()
        {
            Assert.That(ProjectCharacters.Fill(Path.Combine(_portraits, "none"), _anchors, _locators), Is.Empty);
            Assert.That(_anchors.TryGet("kai", "", out _), Is.False);
        }

        // ── 옷마다의 배율 · 자리(N3 — docs/PLAN_player.md §7.9) ──

        [Test]
        public void 옷의_배율과_자리는_그_옷일_때만_쓰인다()
        {
            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5, ""offset"": [10, 220],
                             ""outfits"": { ""tall"": { ""scale"": 0.4, ""offset"": [0, 180] } } }");

            CollectionAssert.IsEmpty(ProjectCharacters.Fill(_portraits, _anchors, _locators));

            Assert.That(_anchors.TryGet("kai", "TALL", out RoleAnchorTuningDBSO.Entry tall), Is.True, "옷의 이름도 대소문자를 가리지 않는다");
            Assert.That(tall.visualScale, Is.EqualTo(0.4f));
            Assert.That(tall.offset, Is.EqualTo(new Vector2(0f, 180f)));

            Assert.That(_anchors.TryGet("kai", "a", out RoleAnchorTuningDBSO.Entry other), Is.True);
            Assert.That(other.visualScale, Is.EqualTo(0.5f), "옷 항목이 없는 옷은 인물의 값");
            Assert.That(other.offset, Is.EqualTo(new Vector2(10f, 220f)));
        }

        [Test]
        public void 옷에_적지_않은_칸은_칸마다_인물의_값이다()
        {
            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5, ""offset"": [10, 220],
                             ""outfits"": { ""tall"": { ""scale"": 0.4 }, ""low"": { ""offset"": [0, 90] } } }");

            CollectionAssert.IsEmpty(ProjectCharacters.Fill(_portraits, _anchors, _locators));

            Assert.That(_anchors.TryGet("kai", "tall", out RoleAnchorTuningDBSO.Entry tall), Is.True);
            Assert.That(tall.visualScale, Is.EqualTo(0.4f));
            Assert.That(tall.offset, Is.EqualTo(new Vector2(10f, 220f)), "자리를 적지 않았으면 인물의 자리");

            Assert.That(_anchors.TryGet("kai", "low", out RoleAnchorTuningDBSO.Entry low), Is.True);
            Assert.That(low.visualScale, Is.EqualTo(0.5f), "배율을 적지 않았으면 인물의 배율");
            Assert.That(low.offset, Is.EqualTo(new Vector2(0f, 90f)));
        }

        [Test]
        public void 이모지만_적은_옷은_앵커가_인물의_값이다()
        {
            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5, ""outfits"": { ""sit"": { ""emoji"": [20, 600] } } }");

            CollectionAssert.IsEmpty(ProjectCharacters.Fill(_portraits, _anchors, _locators));

            Assert.That(_anchors.TryGet("kai", "sit", out RoleAnchorTuningDBSO.Entry sit), Is.True);
            Assert.That(sit.visualScale, Is.EqualTo(0.5f));
            Assert.That(_anchors.entries.Count, Is.EqualTo(1), "배율 · 자리를 적지 않은 옷은 앵커 항목을 짓지 않는다");
        }

        [Test]
        public void 옷이_비면_기본_옷의_값이다()
        {
            // 그림을 고르는 규칙과 같다 — 옷이 비면 a.
            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5, ""outfits"": { ""a"": { ""scale"": 0.3 } } }");

            CollectionAssert.IsEmpty(ProjectCharacters.Fill(_portraits, _anchors, _locators));

            Assert.That(_anchors.TryGet("kai", "", out RoleAnchorTuningDBSO.Entry anchor), Is.True);
            Assert.That(anchor.visualScale, Is.EqualTo(0.3f));
        }

        [Test]
        public void 옷의_배율이_0이면_그_인물은_빠지고_칸의_이름을_알린다()
        {
            Write("kai", @"{ ""format"": ""ked-character/1"", ""scale"": 0.5, ""outfits"": { ""tall"": { ""scale"": 0 } } }");

            var problems = ProjectCharacters.Fill(_portraits, _anchors, _locators);

            Assert.That(problems.Count, Is.EqualTo(1));
            StringAssert.Contains("outfits.tall.scale", problems[0]);
            Assert.That(_anchors.TryGet("kai", "", out _), Is.False, "반쪽이 들어가지 않는다");
        }

        [Test]
        public void 같은_옷의_항목이_둘이면_나중_것이_이긴다()
        {
            _anchors.UseEntries(new System.Collections.Generic.List<RoleAnchorTuningDBSO.Entry>
            {
                new() { key = "kai", variant = "", offset = Vector2.zero, visualScale = 1f },
                new() { key = "Kai", variant = "b", offset = Vector2.zero, visualScale = 0.5f },
                new() { key = "kai", variant = " B ", offset = Vector2.zero, visualScale = 0.25f },
            });

            Assert.That(_anchors.TryGet("kai", "b", out RoleAnchorTuningDBSO.Entry entry), Is.True);
            Assert.That(entry.visualScale, Is.EqualTo(0.25f));
        }
    }
}
