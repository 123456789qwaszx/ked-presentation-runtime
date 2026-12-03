using System.Collections.Generic;
using System.Threading;
using TMPro;
using UnityEngine;

/// <summary>
/// 쌓이는 글의 표면 — 쌓이는 글의 화면을 감싼다. 쌓이는 글 줄(#stack)이 이어지는 동안 앞 줄들(덩이)이 화면에 남고,
/// 지금 줄이 그 아래에 타자기로 선다. 화자 이름 자리(':' 앞)까지도 글이다.
/// </summary>
public sealed class StackSurface : IPresentationLineSurface
{
    private readonly IPresentationStackView _view;

    // 앞 줄들의 글 — 덩이의 줄에서 이름까지 든 글만 뽑는다. 줄마다 다시 채운다.
    private readonly List<string> _previous = new();

    public StackSurface(IPresentationStackView view)
    {
        _view = view;
    }

    public TMP_Text LineTextTarget => _view.GetLineText();

    public LineSurfaceTraits TraitsOf(DialogueBoxKind kind)
        => new(usesTypewriter: true, accumulates: true, keepsCharacterName: true);

    public void ShowLine(in LineSurfaceContent content)
    {
        _previous.Clear();

        for (int i = 0; i < content.RunBefore.Count; i++)
            _previous.Add(content.RunBefore[i].FullText);

        _view.Render(_previous, content.FullText);
    }

    public void CloseImmediate() => _view.SetVisibleImmediate(false);

    public void SetVisibleImmediate(bool visible) => _view.SetVisibleImmediate(visible);
    public void PrepareHidden() => _view.PrepareHidden();
    public Awaitable FadeInAsync(float duration, CancellationToken token) => _view.FadeInAsync(duration, token);
    public Awaitable FadeOutAsync(float duration, CancellationToken token) => _view.FadeOutAsync(duration, token);
}
