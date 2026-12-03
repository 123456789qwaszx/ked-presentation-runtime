using System.Collections.Generic;
using TMPro;

// 쌓이는 글의 화면 — 대사창 없이 화면에 글이 한 줄씩 쌓인다(docs/PLAN_line-surfaces.md).
// 앞 줄들은 선 채로(흐리게), 지금 줄은 그 아래에 타자기로 선다. 줄을 모으는 일은 본체가 한다(덩이) — 화면은 받은 대로 그린다.
public interface IPresentationStackView : IPresentationLineSurfaceView
{
    // 지금 줄의 글상자 — 타자기가 글자를 채운다.
    TMP_Text GetLineText();

    // 앞 줄들(오래된 것부터)과 지금 줄을 놓는다. 같은 입력이면 몇 번을 불러도 같은 화면이어야 한다 —
    // 되감기로 닿은 줄은 쌓인 줄을 한 번에 받는다. previous는 살아 있는 목록이다: 이 호출 안에서 읽고, 들고 있지 않는다.
    // current는 지금 줄의 글이다 — 자리를 잡는 데 쓴다. 글자를 드러내는 것은 타자기다.
    void Render(IReadOnlyList<string> previous, string current);
}
