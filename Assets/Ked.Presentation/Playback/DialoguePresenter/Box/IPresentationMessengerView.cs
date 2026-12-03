using System.Collections.Generic;

// 메신저 패널 — 메신저 대화(MessengerRun이 덩이에서 푼 말풍선 목록)를 말풍선으로 그린다 (docs/PLAN_line-surfaces.md).
public interface IPresentationMessengerView : IPresentationLineSurfaceView
{
    // 기록 전체를 그린다. animateLast면 마지막 말풍선만 등장 연출, 나머지는 선 채로.
    // 같은 기록이면 몇 번을 불러도 같은 화면이어야 한다 — 되감기 도착 줄은 쌓인 기록을 한 번에 받는다.
    // entries는 살아 있는 목록이다. 이 호출 안에서 읽고, 들고 있지 않는다.
    // header = 대화의 머리글과 바탕(대화 첫 줄의 태그 — MessengerLineTag.ParseRoom).
    void Render(MessengerHeader header, IReadOnlyList<MessengerEntry> entries, bool animateLast);
}
