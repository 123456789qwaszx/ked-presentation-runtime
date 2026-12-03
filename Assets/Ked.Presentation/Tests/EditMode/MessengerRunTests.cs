using System.Collections.Generic;
using NUnit.Framework;

namespace Ked.Presentation.Tests
{
    /// <summary>
    /// 메신저 대화 — 덩이(이어지는 메신저 줄)를 말풍선 목록과 머리글로 푼다(MessengerRun).
    /// 덩이는 대사창 상태가 쥔다 — 되감기 · 로드가 같은 줄을 다시 지나가면 같은 덩이이므로, 여기서는 "같은 덩이면 같은 대화"만 본다.
    /// </summary>
    public sealed class MessengerRunTests
    {
        private static SurfaceRunLine Line(string speaker, string text, params string[] tags)
            => new(speaker, text, speaker == null ? text : $"{speaker}: {text}", tags);

        private static List<MessengerEntry> Build(out MessengerHeader header, params SurfaceRunLine[] lines)
        {
            List<SurfaceRunLine> before = new(lines);
            SurfaceRunLine current = before[before.Count - 1];
            before.RemoveAt(before.Count - 1);

            List<MessengerEntry> entries = new();
            MessengerRun.Build(before, current, entries, out header);
            return entries;
        }

        [Test]
        public void 덩이의_줄이_순서대로_말풍선이_된다()
        {
            List<MessengerEntry> entries = Build(out _,
                Line("가람", "지금 어디야?", "msg", "msg_me=나래"),
                Line("나래", "가는 중!", "msg"),
                Line("가람", "빨리 와", "msg"));

            Assert.That(entries.Count, Is.EqualTo(3));
            Assert.That(entries[0].Text, Is.EqualTo("지금 어디야?"));
            Assert.That(entries[1].Text, Is.EqualTo("가는 중!"));
            Assert.That(entries[2].Text, Is.EqualTo("빨리 와"));
        }

        [Test]
        public void 나는_오른쪽_나머지는_왼쪽이다_나는_첫_줄의_태그에서_읽는다()
        {
            List<MessengerEntry> entries = Build(out _,
                Line("가람", "a", "msg_me=나래"),
                Line("나래", "b", "msg"),
                Line(null, "c", "msg"),
                Line(" 나래 ", "d", "msg"));

            Assert.That(entries[0].Side, Is.EqualTo(MessengerSide.Left));
            Assert.That(entries[1].Side, Is.EqualTo(MessengerSide.Right));
            Assert.That(entries[2].Side, Is.EqualTo(MessengerSide.Left), "화자 없는 줄은 왼쪽");
            Assert.That(entries[2].Speaker, Is.Empty);
            Assert.That(entries[3].Side, Is.EqualTo(MessengerSide.Right), "이름의 앞뒤 공백은 무시한다");
            Assert.That(entries[3].Speaker, Is.EqualTo("나래"));
        }

        [Test]
        public void 나를_적지_않으면_모두_왼쪽이다_첫_줄이_아닌_곳의_방_태그는_읽지_않는다()
        {
            List<MessengerEntry> entries = Build(out MessengerHeader header,
                Line("가람", "a", "msg"),
                Line("나래", "b", "msg", "msg_me=나래", "msg_room=늦은방"));

            Assert.That(entries[0].Side, Is.EqualTo(MessengerSide.Left));
            Assert.That(entries[1].Side, Is.EqualTo(MessengerSide.Left));
            Assert.That(header.Title, Is.Empty);
        }

        [Test]
        public void 지금_줄_하나뿐이면_그_줄이_첫_줄이다()
        {
            List<MessengerEntry> entries = new();
            SurfaceRunLine only = Line("나래", "혼잣말", "msg", "msg_me=나래", "msg_room=메모");

            bool ok = MessengerRun.Build(null, only, entries, out MessengerHeader header);

            Assert.That(ok, Is.True);
            Assert.That(entries.Count, Is.EqualTo(1));
            Assert.That(entries[0].Side, Is.EqualTo(MessengerSide.Right));
            Assert.That(header.Title, Is.EqualTo("메모"));
        }

        [Test]
        public void 같은_덩이를_다시_풀면_같은_대화다()
        {
            SurfaceRunLine[] lines =
            {
                Line("가람", "a", "msg", "msg_me=나래"),
                Line("나래", "b", "msg"),
                Line("가람", "c", "msg=system"),
            };

            List<MessengerEntry> first = Build(out _, lines);
            List<MessengerEntry> again = Build(out _, lines);

            Assert.That(again.Count, Is.EqualTo(first.Count));

            for (int i = 0; i < first.Count; i++)
            {
                Assert.That(again[i].Speaker, Is.EqualTo(first[i].Speaker));
                Assert.That(again[i].Text, Is.EqualTo(first[i].Text));
                Assert.That(again[i].Side, Is.EqualTo(first[i].Side));
                Assert.That(again[i].Kind, Is.EqualTo(first[i].Kind));
            }
        }

        [Test]
        public void 종류_태그가_없으면_글_말풍선이다()
        {
            MessengerEntry entry = Build(out _, Line("가람", "a", "msg", "auto"))[0];

            Assert.That(entry.Kind, Is.EqualTo(MessengerEntryKind.Text));
            Assert.That(entry.ImageKey, Is.Empty);
            Assert.That(entry.Instant, Is.False);
            Assert.That(entry.TypingSeconds, Is.LessThan(0f));
        }

        [Test]
        public void 줄_태그가_종류와_그림_키를_정한다()
        {
            List<MessengerEntry> entries = Build(out _,
                Line(null, "안내", "msg=system", "msg_me=나래"),
                Line("가람", "", "msg=sticker:Sticker_happy_a"),
                Line("나래", "", "#MSG:photo=Photo_015"));

            Assert.That(entries[0].Kind, Is.EqualTo(MessengerEntryKind.System));
            Assert.That(entries[1].Kind, Is.EqualTo(MessengerEntryKind.Sticker));
            Assert.That(entries[1].ImageKey, Is.EqualTo("Sticker_happy_a"), "그림 키는 대소문자를 지킨다");
            Assert.That(entries[2].Kind, Is.EqualTo(MessengerEntryKind.Photo));
            Assert.That(entries[2].ImageKey, Is.EqualTo("Photo_015"));
            Assert.That(entries[2].Side, Is.EqualTo(MessengerSide.Right));
        }

        [Test]
        public void 바로_뜨기와_입력_표시_길이()
        {
            List<MessengerEntry> entries = Build(out _,
                Line("가람", "a", "msg_now"),
                Line("가람", "b", "msg_typing=0.4"),
                Line("가람", "c", "msg_typing=-1"));

            Assert.That(entries[0].Instant, Is.True);
            Assert.That(entries[1].Instant, Is.False);
            Assert.That(entries[1].TypingSeconds, Is.EqualTo(0.4f).Within(0.0001f));
            Assert.That(entries[2].TypingSeconds, Is.LessThan(0f));
        }

        [Test]
        public void 방의_설정은_첫_줄의_태그에서_읽는다()
        {
            Build(out MessengerHeader header,
                Line("가람", "a", "msg", "msg_me=나래", "msg_room=가람", "msg_status=휴가", "msg_avatar=Garam", "msg_back=dim:0.84"),
                Line("나래", "b", "msg"));

            Assert.That(header.Title, Is.EqualTo("가람"));
            Assert.That(header.Status, Is.EqualTo("휴가"));

            // 꼬리표는 '#'에서만 끊긴다 — 값에 빈칸을 써도 된다.
            Build(out MessengerHeader spaced, Line("가람", "a", "msg_room=늦은 밤의 방", "msg_status=자리 비움"));
            Assert.That(spaced.Title, Is.EqualTo("늦은 밤의 방"));
            Assert.That(spaced.Status, Is.EqualTo("자리 비움"));
            Assert.That(header.Avatar, Is.EqualTo("Garam"));
            Assert.That(header.Backdrop, Is.EqualTo(MessengerBackdrop.Dim));
            Assert.That(header.DimLevel, Is.EqualTo(0.84f).Within(0.0001f));
        }

        [Test]
        public void 방의_설정을_적지_않으면_빈_머리글과_dim이다_모르는_바탕은_알린다()
        {
            List<MessengerEntry> entries = new();

            Assert.That(MessengerRun.Build(null, Line("가람", "a", "msg"), entries, out MessengerHeader none), Is.True);
            Assert.That(none.Title, Is.Empty);
            Assert.That(none.Backdrop, Is.EqualTo(MessengerBackdrop.Dim));
            Assert.That(none.DimLevel, Is.LessThan(0f));

            Assert.That(MessengerRun.Build(null, Line("가람", "a", "msg_back=black"), entries, out MessengerHeader black), Is.True);
            Assert.That(black.Backdrop, Is.EqualTo(MessengerBackdrop.Black));

            Assert.That(MessengerRun.Build(null, Line("가람", "a", "msg_back=purple"), entries, out MessengerHeader unknown), Is.False);
            Assert.That(unknown.Backdrop, Is.EqualTo(MessengerBackdrop.Dim));
        }

        // ── 고르기 — #msg로 시작하는 태그가 있는 줄이 메신저 줄이다 ──

        [Test]
        public void msg로_시작하는_태그는_메신저_종류다()
        {
            foreach (string tag in new[] { "msg", "#msg", "msg=system", "msg=sticker:Sticker_a", "msg_now", "msg_typing=0.4", "msg_me=나래", "MSG_ROOM=방" })
            {
                Assert.That(DialogueBoxKindParser.TryParse(tag, out DialogueBoxKind kind), Is.True, tag);
                Assert.That(kind, Is.EqualTo(DialogueBoxKind.Messenger), tag);
            }

            Assert.That(DialogueBoxKindParser.TryParse("stack", out DialogueBoxKind stack), Is.True);
            Assert.That(stack, Is.EqualTo(DialogueBoxKind.Stack));
            Assert.That(DialogueBoxKindParser.TryParse("auto", out _), Is.False);
        }

        // ── 덩이 — 메신저 줄이 이어지는 동안이 한 대화다 ──

        [Test]
        public void 메신저가_아닌_줄이_오면_대화가_끝나고_다시_오면_새_대화다()
        {
            DialogueSurfaceState state = new();

            state.ObserveLine(DialogueBoxKind.Messenger, Line("가람", "a", "msg"), accumulates: true);
            state.ObserveLine(DialogueBoxKind.Messenger, Line("나래", "b", "msg"), accumulates: true);
            Assert.That(state.RunBefore.Count, Is.EqualTo(1));

            state.ObserveLine(DialogueBoxKind.Surface, Line("가람", "대사"), accumulates: false);
            Assert.That(state.HasRun, Is.False);

            state.ObserveLine(DialogueBoxKind.Messenger, Line("가람", "c", "msg"), accumulates: true);
            Assert.That(state.RunBefore, Is.Empty, "앞 대화의 줄은 남지 않는다");
        }

        [Test]
        public void 쌓이는_글에서_바로_메신저로_넘어가도_덩이가_섞이지_않는다()
        {
            DialogueSurfaceState state = new();

            state.ObserveLine(DialogueBoxKind.Stack, Line(null, "기록 1", "stack"), accumulates: true);
            state.ObserveLine(DialogueBoxKind.Stack, Line(null, "기록 2", "stack"), accumulates: true);
            state.ObserveLine(DialogueBoxKind.Messenger, Line("가람", "a", "msg"), accumulates: true);

            Assert.That(state.RunKind, Is.EqualTo(DialogueBoxKind.Messenger));
            Assert.That(state.RunBefore, Is.Empty);
        }
    }
}
