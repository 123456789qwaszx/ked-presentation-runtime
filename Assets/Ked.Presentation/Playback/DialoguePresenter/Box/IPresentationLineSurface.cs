using System.Collections.Generic;
using TMPro;

// 표면 — 줄의 글이 서는 곳 하나(대사창 · 메신저 …). docs/PLAN_line-surfaces.md §2.
//
// 컨트롤러(DialogueBoxPresentationController)는 종류를 풀어 표(LineSurfaceTable)에서 표면을 찾고,
// 그 종류의 줄을 어떻게 다루는지(TraitsOf)를 묻고, 전환을 돌린 뒤 줄을 얹는다(ShowLine). 종류마다의 갈래는 표면 안에 있다 —
// 새 표면을 더할 때 컨트롤러를 고치지 않는다.
public interface IPresentationLineSurface : IPresentationLineSurfaceView
{
    /// <summary>이 표면이 그 종류의 줄을 어떻게 다루는가 — 타자기 · 덩이 · 화자 이름.</summary>
    LineSurfaceTraits TraitsOf(DialogueBoxKind kind);

    /// <summary>이 줄을 얹는다. 보이기 · 감추기는 전환이 한다 — 여기서는 내용만 바꾼다.</summary>
    void ShowLine(in LineSurfaceContent content);

    /// <summary>타자기가 글자를 채울 글상자. 타자기를 쓰지 않는 표면은 null. ShowLine 뒤에 읽는다.</summary>
    TMP_Text LineTextTarget { get; }

    /// <summary>바로 닫는다 — 감추고, 줄과 함께 켠 것(초상 칸 같은 것)을 끈다. 장면을 닫거나 시크가 지나갈 때.</summary>
    void CloseImmediate();
}

/// <summary>표면이 한 종류의 줄을 다루는 법.</summary>
public readonly struct LineSurfaceTraits
{
    /// <summary>글자를 하나씩 내는가. 아니면 줄이 한 번에 선다 — 줄 흐름이 타자기 단계를 건너뛴다.</summary>
    public readonly bool UsesTypewriter;

    /// <summary>이어지는 줄을 모아 보이는가 — 같은 종류의 줄이 이어지는 동안 앞 줄들이 덩이로 남는다(DialogueSurfaceState).</summary>
    public readonly bool Accumulates;

    /// <summary>화자 이름 자리까지 줄의 글로 보이는가 — 타자기에 넘길 글이 달라진다.</summary>
    public readonly bool KeepsCharacterName;

    public LineSurfaceTraits(bool usesTypewriter, bool accumulates, bool keepsCharacterName)
    {
        UsesTypewriter = usesTypewriter;
        Accumulates = accumulates;
        KeepsCharacterName = keepsCharacterName;
    }
}

/// <summary>표면에 얹을 줄 하나 — 지금 줄과 그 앞의 덩이.</summary>
public readonly struct LineSurfaceContent
{
    public readonly DialogueBoxKind Kind;

    /// <summary>화자 이름을 뗀 글.</summary>
    public readonly string Text;

    /// <summary>화자 이름 자리까지 든 글.</summary>
    public readonly string FullText;

    /// <summary>대본의 화자 이름 그대로. 없으면 빈 문자열.</summary>
    public readonly string Speaker;

    /// <summary>보일 화자 이름 — 화자 정책의 대신 이름이 있으면 그것이다.</summary>
    public readonly string CharacterName;

    public readonly bool HasCharacterName;

    /// <summary>줄 태그(#line: 제외).</summary>
    public readonly string[] Tags;

    /// <summary>지금 줄 앞의 덩이 줄들(오래된 것부터). 살아 있는 목록이다 — 이 호출 안에서 읽고 들고 있지 않는다. 모으지 않는 종류면 비어 있다.</summary>
    public readonly IReadOnlyList<SurfaceRunLine> RunBefore;

    /// <summary>이 줄의 등장을 연출하는가. 되감기 · 건너뛰기로 닿은 줄은 연출 없이 선다.</summary>
    public readonly bool Animate;

    public LineSurfaceContent(
        DialogueBoxKind kind,
        string text,
        string fullText,
        string speaker,
        string characterName,
        bool hasCharacterName,
        string[] tags,
        IReadOnlyList<SurfaceRunLine> runBefore,
        bool animate)
    {
        Kind = kind;
        Text = text;
        FullText = fullText;
        Speaker = speaker;
        CharacterName = characterName;
        HasCharacterName = hasCharacterName;
        Tags = tags;
        RunBefore = runBefore;
        Animate = animate;
    }
}
