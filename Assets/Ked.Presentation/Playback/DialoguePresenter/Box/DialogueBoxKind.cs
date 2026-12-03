public enum DialogueBoxKind
{
    Portrait = 0,
    Speaker = 1,
    LetterBox = 2,
    OnlyText = 3,
    BlackBook = 4,
    Surface = 5,

    // 속말 — 줄 태그 #thought. 종류는 "어느 배치인가"다: 초상 칸을 켜는지 · 창 색 · 글자색은 그 배치 항목의 값이다
    // (DialogueSurfaceLayoutPresetDBSO.Entry — docs/PLAN_portrait-capture.md §1.5).
    Thought = 6,

    // ── 여기부터는 대사창이 아닌 제 표면에 서는 종류다(docs/PLAN_line-surfaces.md). 조립이 그 표면을 표(LineSurfaceTable)에 올린다 —
    //    올리지 않은 호스트에서는 대사창으로 보인다.

    // 메신저 줄 — #msg로 시작하는 줄 태그가 고른다(DialogueBoxKindParser). 이어지는 동안이 한 대화다(덩이 — MessengerRun).
    Messenger = 7,

    // 쌓이는 글 — 줄 태그 #stack. 대사창 없이 화면에 한 줄씩 쌓이고, 다음 줄이 오면 앞 줄은 흐려진다.
    // 같은 종류의 줄이 이어지는 동안 쌓고(덩이), 다른 종류의 줄이 오면 비운다. 화자 이름 자리(':' 앞)까지도 글이다.
    Stack = 8,
}