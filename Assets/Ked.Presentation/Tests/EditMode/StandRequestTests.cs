using System.Collections.Generic;
using NUnit.Framework;

namespace Ked.Presentation.Tests
{
    /// <summary>
    /// 「세워 보기」 요청(docs/PLAN_player.md §5.3) — 요청 파일 · 명령줄을 읽고, 이름을 그림 목록과 맞추고, 짧은 대본을 짓는다.
    ///
    /// 고정하는 규율:
    ///   · stand가 있으면 그것을 읽는다 — line · story도 함께 돌려주지만 부르는 쪽은 stand를 따른다. 모르는 칸은 넘어간다.
    ///   · 옷 · 표정이 없으면 cast의 생략값(a · 01)이다 — 그 인물에게 없으면 첫 옷 · 첫 표정이다. 표정은 글로도 수로도 받는다.
    ///   · 인물 · 옷 · 배경은 대소문자를 가리지 않고, 표정 번호는 두 자리로 맞춘다 — 1.png도 01이다(대본과 같은 규칙).
    ///   · 못 맞추면 까닭과 있는 것의 목록을 돌려준다. 대본에 적을 수 없는 이름은 받지 않는다.
    ///   · 지은 대본은 그대로 구워진다(DialogueScriptAsset.FromSource).
    /// 인물 · 배경의 이름은 지어낸 것이다.
    /// </summary>
    public sealed class StandRequestTests
    {
        private static readonly string[] Pictures =
        {
            "portraits/kai/a/01.png",
            "portraits/kai/a/2.png",
            "portraits/kai/sit/01.png",
            "portraits/rin/a/01.png",
            "portraits/rin/a/05.png",
            "portraits/zed/run/07.png",
            "portraits/zed/run/03.png",
            "backgrounds/field.png",
            "backgrounds/ep1/hall.png",
            "emojis/star.png",
        };

        private static PlayerRequestFile Read(string json)
        {
            Assert.That(PlayerRequestFile.TryRead(json, out PlayerRequestFile request, out string problem), Is.True, problem);
            return request;
        }

        private static string ReadProblem(string json)
        {
            Assert.That(PlayerRequestFile.TryRead(json, out _, out string problem), Is.False);
            return problem;
        }

        private static StandRequest Resolve(StandRequest request)
        {
            Assert.That(request.TryResolve(Pictures, out StandRequest resolved, out string problem), Is.True, problem);
            return resolved;
        }

        private static string ResolveProblem(StandRequest request)
        {
            Assert.That(request.TryResolve(Pictures, out _, out string problem), Is.False);
            return problem;
        }

        // ── 요청 파일 ────────────────────────────────────────────

        [Test]
        public void 줄과_이야기는_전처럼_읽고_stand는_없다()
        {
            PlayerRequestFile request = Read(@"{ ""line"": ""line:a01"", ""story"": ""tale"", ""future"": 3 }");

            Assert.That(request.Line, Is.EqualTo("line:a01"));
            Assert.That(request.Story, Is.EqualTo("tale"));
            Assert.That(request.Stand, Is.Null);
        }

        [Test]
        public void stand의_칸을_모두_읽는다()
        {
            PlayerRequestFile request = Read(
                @"{ ""line"": ""line:a01"", ""stand"": { ""character"": ""Kai"", ""outfit"": ""sit"", ""expression"": 1,
                    ""background"": ""field"", ""beside"": { ""character"": ""rin"", ""expression"": ""05"" }, ""more"": true } }");

            StandRequest stand = request.Stand;

            Assert.That(stand.Figure.Character, Is.EqualTo("Kai"));
            Assert.That(stand.Figure.Outfit, Is.EqualTo("sit"));
            Assert.That(stand.Figure.Expression, Is.EqualTo("1"));
            Assert.That(stand.Background, Is.EqualTo("field"));
            Assert.That(stand.Beside.Character, Is.EqualTo("rin"));
            Assert.That(stand.Beside.Outfit, Is.Null);
            Assert.That(stand.Beside.Expression, Is.EqualTo("05"));
        }

        [Test]
        public void stand의_인물이_비었거나_꼴이_틀리면_까닭을_돌려준다()
        {
            Assert.That(ReadProblem(@"{ ""stand"": { } }"), Does.Contain("stand.character"));
            Assert.That(ReadProblem(@"{ ""stand"": ""kai"" }"), Does.Contain("\"stand\""));
            Assert.That(ReadProblem(@"{ ""stand"": { ""character"": ""kai"", ""beside"": [1] } }"), Does.Contain("stand.beside"));
            Assert.That(ReadProblem(@"{ ""stand"": { ""character"": [""kai""] } }"), Does.Contain("stand.character"));
            Assert.That(ReadProblem("{ \"line\": "), Does.Contain("JSON"));
            Assert.That(ReadProblem("[]"), Does.Contain("{ }"));
        }

        // ── 명령줄 ──────────────────────────────────────────────

        [Test]
        public void 명령줄은_인물_옷_표정을_쌍점으로_가른다()
        {
            Assert.That(StandRequest.TryParseArguments("kai:sit:01", "ep1/hall", "rin::05", out StandRequest request, out string problem), Is.True, problem);

            Assert.That(request.Figure.Describe(), Is.EqualTo("kai · sit · 01"));
            Assert.That(request.Beside.Outfit, Is.Null);
            Assert.That(request.Beside.Expression, Is.EqualTo("05"));
            Assert.That(request.Background, Is.EqualTo("ep1/hall"));
        }

        [Test]
        public void 명령줄에_stand가_없으면_세워_보기가_아니다()
        {
            Assert.That(StandRequest.TryParseArguments(null, null, null, out _, out string none), Is.False);
            Assert.That(none, Is.Null);

            Assert.That(StandRequest.TryParseArguments("", "field", null, out _, out string lonely), Is.False);
            Assert.That(lonely, Does.Contain("--stand"));

            Assert.That(StandRequest.TryParseArguments("kai:a:01:x", null, null, out _, out string extra), Is.False);
            Assert.That(extra, Does.Contain("인물[:옷[:표정]]"));
        }

        // ── 이름 맞추기 ──────────────────────────────────────────

        [Test]
        public void 옷과_표정이_없으면_cast의_생략값이다()
        {
            StandRequest resolved = Resolve(new StandRequest { Figure = new StandFigure { Character = "kai" } });

            Assert.That(resolved.Figure.Describe(), Is.EqualTo("kai · a · 01"));
            Assert.That(resolved.Background, Is.Null);
            Assert.That(resolved.Beside, Is.Null);
        }

        [Test]
        public void 생략값의_그림이_없으면_첫_옷_첫_표정을_세운다()
        {
            // zed에게는 옷 a도 표정 01도 없다 — 이름 순으로 첫 옷(run), 번호 순으로 첫 표정(03).
            StandRequest resolved = Resolve(new StandRequest { Figure = new StandFigure { Character = "zed" } });

            Assert.That(resolved.Figure.Describe(), Is.EqualTo("zed · run · 03"));

            // 적은 것은 그대로 본다 — 없으면 고르지 않고 알린다.
            Assert.That(ResolveProblem(new StandRequest { Figure = new StandFigure { Character = "zed", Outfit = "a" } }),
                Does.Contain("'a'").And.Contain("run"));
            Assert.That(ResolveProblem(new StandRequest { Figure = new StandFigure { Character = "zed", Expression = "1" } }),
                Does.Contain("표정 01").And.Contain("03 · 07"));
        }

        [Test]
        public void 대소문자를_가리지_않고_표정은_두_자리로_맞춘다()
        {
            StandRequest resolved = Resolve(new StandRequest
            {
                Figure = new StandFigure { Character = "KAI", Outfit = "A", Expression = "2" },
                Background = "EP1\\Hall",
            });

            // 2.png도 02다 — 초상의 표(PortraitResolver)와 같다.
            Assert.That(resolved.Figure.Describe(), Is.EqualTo("kai · a · 02"));
            Assert.That(resolved.Background, Is.EqualTo("ep1/hall"));
        }

        [Test]
        public void 없는_인물_옷_표정_배경은_있는_것과_함께_알린다()
        {
            Assert.That(ResolveProblem(new StandRequest { Figure = new StandFigure { Character = "nobody" } }),
                Does.Contain("'nobody'가 없다").And.Contain("kai · rin · zed"));

            Assert.That(ResolveProblem(new StandRequest { Figure = new StandFigure { Character = "kai", Outfit = "run" } }),
                Does.Contain("'run'").And.Contain("a · sit"));

            Assert.That(ResolveProblem(new StandRequest { Figure = new StandFigure { Character = "rin", Expression = "7" } }),
                Does.Contain("표정 07").And.Contain("01 · 05"));

            Assert.That(ResolveProblem(new StandRequest { Figure = new StandFigure { Character = "rin" }, Background = "sea" }),
                Does.Contain("배경 'sea'가 없다"));

            Assert.That(ResolveProblem(new StandRequest
                {
                    Figure = new StandFigure { Character = "kai" },
                    Beside = new StandFigure { Character = "mio" },
                }),
                Does.StartWith("곁에 세울 인물 'mio'"));
        }

        [Test]
        public void 표정이_번호가_아니거나_대본에_적을_수_없는_이름은_받지_않는다()
        {
            Assert.That(ResolveProblem(new StandRequest { Figure = new StandFigure { Character = "kai", Expression = "smile" } }),
                Does.Contain("번호가 아니다"));

            Assert.That(ResolveProblem(new StandRequest { Figure = new StandFigure { Character = "k ai" } }),
                Does.Contain("대본에 적을 수 없는"));

            Assert.That(ResolveProblem(new StandRequest { Figure = new StandFigure { Character = "kai" }, Background = "../field" }),
                Does.Contain("대본에 적을 수 없는"));
        }

        [Test]
        public void 그림의_자리는_플레이어의_것과_같다()
        {
            Assert.That(StandRequest.PortraitsFolder, Is.EqualTo(ProjectPictures.PortraitsFolder));
            Assert.That(StandRequest.BackgroundsFolder, Is.EqualTo(ProjectPictures.BackgroundsFolder));
            Assert.That(StandRequest.PictureExtension, Is.EqualTo(ProjectPictures.PictureExtension));
            Assert.That(StandRequest.DefaultOutfit, Is.EqualTo(PortraitResolver.DefaultVariant));
        }

        // ── 대본 ────────────────────────────────────────────────

        [Test]
        public void 혼자면_가운데에_곁이_있으면_둘이_나란히_선다()
        {
            string alone = StandScript.Build(Resolve(new StandRequest { Figure = new StandFigure { Character = "kai" } }));

            Assert.That(alone, Does.Contain("<<at start cast stand kai a 01>>"));
            Assert.That(alone, Does.Contain("<<at start place stand 0u 0u 0fr>>"));
            Assert.That(alone, Does.Not.Contain("bg_spawn"));
            Assert.That(alone, Does.Not.Contain(StandScript.BesideSlot));

            string pair = StandScript.Build(Resolve(new StandRequest
            {
                Figure = new StandFigure { Character = "kai" },
                Beside = new StandFigure { Character = "rin", Expression = "5" },
                Background = "field",
            }));

            Assert.That(pair, Does.Contain("<<at start bg_spawn stand_bg field stage00 far>>"));
            Assert.That(pair, Does.Contain("<<at start place stand -6u 0u 0fr>>"));
            Assert.That(pair, Does.Contain("<<at start cast stand_beside rin a 05>>"));
            Assert.That(pair, Does.Contain("<<at start place stand_beside 6u 0u 0fr>>"));
        }

        [Test]
        public void 인물은_드러낸_채로_선다()
        {
            // 슬롯의 초상(CharacterPortraitSprite_Root)은 알파 0으로 태어난다 — fade_in이 없으면 배경만 보인다(플레이어 0.5.0의 알려진 문제).
            // slot은 다시 세울 때도 새 리그를 지으므로 fade_in은 그 슬롯의 slot보다 뒤에 있어야 한다.
            string alone = StandScript.Build(Resolve(new StandRequest { Figure = new StandFigure { Character = "kai" } }));

            Assert.That(alone, Does.Contain("<<at start fade_in stand 0fr>>"));
            Assert.That(alone.IndexOf("<<at start fade_in stand 0fr>>", System.StringComparison.Ordinal),
                Is.GreaterThan(alone.IndexOf("<<at start slot stand stage00 mid>>", System.StringComparison.Ordinal)));

            string pair = StandScript.Build(Resolve(new StandRequest
            {
                Figure = new StandFigure { Character = "kai" },
                Beside = new StandFigure { Character = "rin" },
                Background = "field",
            }));

            Assert.That(pair, Does.Contain("<<at start fade_in stand 0fr>>"));
            Assert.That(pair, Does.Contain("<<at start fade_in stand_beside 0fr>>"));
            Assert.That(pair.IndexOf("<<at start fade_in stand_beside 0fr>>", System.StringComparison.Ordinal),
                Is.GreaterThan(pair.IndexOf("<<at start slot stand_beside stage00 mid>>", System.StringComparison.Ordinal)));
        }

        [Test]
        public void 지은_대본은_그대로_구워진다()
        {
            string yarn = StandScript.Build(Resolve(new StandRequest
            {
                Figure = new StandFigure { Character = "kai", Outfit = "sit" },
                Beside = new StandFigure { Character = "rin" },
                Background = "ep1/hall",
            }));

            List<string> unbaked = new();
            List<string> notes = new();
            DialogueScriptAsset asset = DialogueScriptAsset.FromSource(StandScript.File, yarn, unbaked, notes);

            try
            {
                Assert.That(unbaked, Is.Empty, string.Join("\n", unbaked));
                Assert.That(asset.EpisodeNames, Is.EqualTo(new[] { StandScript.EpisodeName }));
                Assert.That(asset.LineIds, Is.EqualTo(new[] { StandScript.LineId }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
