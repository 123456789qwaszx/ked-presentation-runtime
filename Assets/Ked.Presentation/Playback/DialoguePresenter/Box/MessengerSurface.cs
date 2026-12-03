using System.Collections.Generic;
using System.Threading;
using TMPro;
using UnityEngine;

/// <summary>
/// 메신저의 표면 — 메신저 패널을 감싼다. 메신저 줄(줄 태그 #msg …)이 이어지는 동안이 한 대화이고,
/// 그 줄들(덩이)을 말풍선으로 풀어 패널에 그린다(MessengerRun). 줄은 말풍선으로 한 번에 선다 — 타자기가 없다.
/// 구간을 여닫는 명령은 없다: 메신저가 아닌 줄이 오면 대화가 끝난다.
/// </summary>
public sealed class MessengerSurface : IPresentationLineSurface
{
    private readonly IPresentationMessengerView _messenger;

    // 덩이에서 푼 말풍선 목록 — 줄마다 다시 채운다. 뷰는 호출 안에서 읽고 들고 있지 않는다.
    private readonly List<MessengerEntry> _entries = new();

    private bool _warnedBackdrop;

    public MessengerSurface(IPresentationMessengerView messenger)
    {
        _messenger = messenger;
    }

    // 말풍선은 타자기를 쓰지 않는다.
    public TMP_Text LineTextTarget => null;

    public LineSurfaceTraits TraitsOf(DialogueBoxKind kind)
        => new(usesTypewriter: false, accumulates: true, keepsCharacterName: false);

    // 대화 전체를 그린다 — 마지막 말풍선만 등장을 연출한다.
    public void ShowLine(in LineSurfaceContent content)
    {
        SurfaceRunLine current = new(content.Speaker, content.Text, content.FullText, content.Tags);

        bool roomOk = MessengerRun.Build(content.RunBefore, current, _entries, out MessengerHeader header);

        if (!roomOk && !_warnedBackdrop)
        {
            _warnedBackdrop = true;
            Debug.LogWarning("[MessengerSurface] #msg_back의 값을 모른다 — dim · dim:<0~1> · black · keep. dim으로 간다.");
        }

        _messenger.Render(header, _entries, animateLast: content.Animate);
    }

    public void CloseImmediate() => _messenger.SetVisibleImmediate(false);

    public void SetVisibleImmediate(bool visible) => _messenger.SetVisibleImmediate(visible);
    public void PrepareHidden() => _messenger.PrepareHidden();
    public Awaitable FadeInAsync(float duration, CancellationToken token) => _messenger.FadeInAsync(duration, token);
    public Awaitable FadeOutAsync(float duration, CancellationToken token) => _messenger.FadeOutAsync(duration, token);
}
