/// <summary>
/// 덩이의 줄 하나 — 표면이 그릴 재료다(docs/PLAN_line-surfaces.md §2).
/// 본체는 줄의 화자 · 글 · 줄 태그를 그대로 든다. 그것을 어떻게 읽는가는 표면이 정한다 —
/// 쌓이는 글은 이름까지 든 글만 쓰고, 메신저는 화자와 태그에서 말풍선의 쪽 · 종류를 푼다.
/// </summary>
public readonly struct SurfaceRunLine
{
    /// <summary>대본의 화자 이름. 없으면 빈 문자열.</summary>
    public readonly string Speaker;

    /// <summary>화자 이름을 뗀 글.</summary>
    public readonly string Text;

    /// <summary>화자 이름 자리까지 든 글.</summary>
    public readonly string FullText;

    /// <summary>줄 태그(#line: 제외). 없으면 빈 배열.</summary>
    public readonly string[] Tags;

    public SurfaceRunLine(string speaker, string text, string fullText, string[] tags)
    {
        Speaker = speaker ?? string.Empty;
        Text = text ?? string.Empty;
        FullText = fullText ?? string.Empty;
        Tags = tags ?? System.Array.Empty<string>();
    }
}
