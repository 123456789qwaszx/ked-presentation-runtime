using NUnit.Framework;

namespace Ked.Presentation.Tests
{
    /// <summary>
    /// 줄을 모아 보이는 종류(쌓이는 글 · 메신저)의 덩이는 대사창 상태가 쥔다(DialogueSurfaceState).
    /// 되감기 · 로드는 Reset 뒤 같은 줄을 다시 지나가므로(그리지 않는 줄도 적는다), "같은 줄이면 같은 덩이"만 본다.
    /// </summary>
    public sealed class DialogueSurfaceStateStackTests
    {
        // 쌓이는 글의 줄 — 이름까지 든 글 하나만 뜻이 있다.
        private static SurfaceRunLine Line(string fullText) => new(null, fullText, fullText, null);

        private static string[] Texts(DialogueSurfaceState state)
        {
            string[] texts = new string[state.RunBefore.Count];

            for (int i = 0; i < texts.Length; i++)
                texts[i] = state.RunBefore[i].FullText;

            return texts;
        }

        [Test]
        public void 이어지는_쌓이는_글은_앞_줄들이_쌓인다()
        {
            DialogueSurfaceState state = new();

            state.ObserveLine(DialogueBoxKind.Stack, Line("가: 1"), accumulates: true);
            Assert.That(state.RunBefore, Is.Empty);

            state.ObserveLine(DialogueBoxKind.Stack, Line("나: 2"), accumulates: true);
            state.ObserveLine(DialogueBoxKind.Stack, Line("다: 3"), accumulates: true);
            state.ObserveLine(DialogueBoxKind.Stack, Line("라: 4"), accumulates: true);

            Assert.That(Texts(state), Is.EqualTo(new[] { "가: 1", "나: 2", "다: 3" }));
        }

        [Test]
        public void 다른_종류의_줄이_오면_덩이가_끝난다()
        {
            DialogueSurfaceState state = new();

            state.ObserveLine(DialogueBoxKind.Stack, Line("가: 1"), accumulates: true);
            state.ObserveLine(DialogueBoxKind.Stack, Line("나: 2"), accumulates: true);
            state.ObserveLine(DialogueBoxKind.Surface, Line("대사"), accumulates: false);
            state.ObserveLine(DialogueBoxKind.Stack, Line("다: 3"), accumulates: true);

            Assert.That(state.RunBefore, Is.Empty);
        }

        [Test]
        public void 되감기는_Reset_뒤_같은_줄을_다시_지나_같은_덩이가_된다()
        {
            DialogueSurfaceState state = new();

            foreach (string line in new[] { "가: 1", "나: 2", "다: 3", "라: 4" })
                state.ObserveLine(DialogueBoxKind.Stack, Line(line), accumulates: true);

            // 「라」에서 「다」로 되감기 — 장면 루트부터 다시 달린다.
            state.Reset();

            foreach (string line in new[] { "가: 1", "나: 2", "다: 3" })
                state.ObserveLine(DialogueBoxKind.Stack, Line(line), accumulates: true);

            Assert.That(Texts(state), Is.EqualTo(new[] { "가: 1", "나: 2" }));
        }

        [Test]
        public void 덩이는_줄을_모아_보이는_종류에만_있다()
        {
            DialogueSurfaceState state = new();
            Assert.That(state.HasRun, Is.False);

            state.ObserveLine(DialogueBoxKind.Surface, Line("대사"), accumulates: false);
            Assert.That(state.HasRun, Is.False, "대사창의 줄은 모으지 않는다");

            state.ObserveLine(DialogueBoxKind.Stack, Line("가: 1"), accumulates: true);
            Assert.That(state.HasRun, Is.True);
            Assert.That(state.RunKind, Is.EqualTo(DialogueBoxKind.Stack));

            state.ObserveLine(DialogueBoxKind.LetterBox, Line("자막"), accumulates: false);
            Assert.That(state.HasRun, Is.False, "다른 종류의 줄이 오면 덩이가 끝난다");
            Assert.That(state.RunBefore, Is.Empty);
        }
    }
}
