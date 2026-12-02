using System;
using System.Collections;
using UnityEngine;

/// <summary>popup — 화면 위에 그림 하나를 띄운다(PopupLayer). 뒤가 함께 어두워진다.</summary>
[Serializable]
public sealed class PopupOpenCommandSpec : CommandSpecBase
{
    [Tooltip("팝업의 이름 — 닫을 때 같은 이름을 쓴다.")]
    public string popup = "stage01";

    [Tooltip("그림 — Resources/Popups의 키.")]
    public string pictureKey;

    [Tooltip("그림 중심. 화면 중심 기준 px, y 위.")]
    public Vector2 center;

    [Tooltip("원본 픽셀에 곱하는 배율(프리셋 배율 × 대본 배율).")]
    public float pictureScale = 1f;

    [Tooltip("뒤를 어둡게 하는 세기(0 ~ 1). 0이면 어둡게 하지 않는다.")]
    public float dim;

    [Tooltip("페이드 인의 길이(초).")]
    public float seconds;
}

[Serializable]
public sealed class PopupCloseCommandSpec : CommandSpecBase
{
    public string popup = "stage01";

    [Tooltip("페이드 아웃의 길이(초).")]
    public float seconds;
}

public sealed class PopupOpenCommand : CommandBase
{
    private readonly PopupOpenCommandSpec _spec;
    private readonly PopupLayer _popups;

    public PopupOpenCommand(PopupOpenCommandSpec spec, PopupLayer popups)
    {
        _spec = spec;
        _popups = popups;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        Open(_spec.seconds);
        yield break;
    }

    protected override void OnSkip() => Open(0f);

    private void Open(float seconds)
    {
        Sprite sprite = ResourcesSpriteResolver.Resolve(PopupPresetDBSO.PictureResourcesRoot, _spec.pictureKey);
        _popups.Open(_spec.popup, sprite, _spec.center, _spec.pictureScale, _spec.dim, seconds);
    }
}

public sealed class PopupCloseCommand : CommandBase
{
    private readonly PopupCloseCommandSpec _spec;
    private readonly PopupLayer _popups;

    public PopupCloseCommand(PopupCloseCommandSpec spec, PopupLayer popups)
    {
        _spec = spec;
        _popups = popups;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        Close(_spec.seconds);
        yield break;
    }

    protected override void OnSkip() => Close(0f);

    private void Close(float seconds)
    {
        if (!_popups.Close(_spec.popup, seconds))
            Debug.LogWarning($"[PopupCloseCommand] 열린 팝업 '{_spec.popup}'이 없다 — 건너뛴다.");
    }
}
