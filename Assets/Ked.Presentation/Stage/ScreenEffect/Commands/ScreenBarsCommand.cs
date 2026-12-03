using System;
using System.Collections;
using Ked.Presentation.Core;
using UnityEngine;

[Serializable]
public sealed class ScreenBarsCommandSpec : CommandSpecBase
{
    [Tooltip("true면 띠를 걷는다(screen_bars_clear). top · bottom은 쓰지 않는다.")]
    public bool clear;

    [Header("Bars")]
    [Tooltip("위 띠의 높이 — 화면 높이에 대한 비(0~1).")]
    public float top = ScreenBarsEffectController.DefaultHeight;

    [Tooltip("아래 띠의 높이 — 화면 높이에 대한 비(0~1).")]
    public float bottom = ScreenBarsEffectController.DefaultHeight;

    [Header("Tween")]
    public float duration;
    public EaseKind ease = EaseKind.Linear;
}

// 띠 — 화면 위아래에 검은 띠를 세우고(screen_bars) 걷는다(screen_bars_clear). docs/PLAN_screen-cover.md §8.
// 글의 모양과는 따로다 — 세우면 걷을 때까지 여러 줄에 걸쳐 남는다. 덮개 아래에 서서, 덮으면 띠도 덮인다.
// 커맨드는 의도만 넘기고 전환은 컨트롤러가 갖는다. 기다리지 않는다.
// 압축 중에 온 세우기 · 걷기는 끝값을 바로 세운다(OnSkip) — 끝 상태가 남는 명령이다.
public sealed class ScreenBarsCommand : CommandBase
{
    private readonly ScreenBarsCommandSpec _spec;
    private readonly ScreenEffectRig _screenEffects;

    public ScreenBarsCommand(ScreenBarsCommandSpec spec, ScreenEffectRig screenEffects)
    {
        _spec = spec;
        _screenEffects = screenEffects;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        ScreenBarsEffectController controller = _screenEffects.Bars;

        if (controller == null)
        {
            Debug.LogWarning("[ScreenBarsCommand] 화면 효과 리그에 띠(Bars_Graphic)가 없다. 건너뛴다.", _screenEffects);
            yield break;
        }

        controller.Follow(Target(), _spec.duration, _spec.ease);
    }

    protected override void OnSkip()
    {
        ScreenBarsEffectController controller = _screenEffects.Bars;

        if (controller == null)
            return;

        controller.Snap(Target());
    }

    private ScreenBarsEffectController.State Target()
        => _spec.clear
            ? new ScreenBarsEffectController.State(0f, 0f)
            : new ScreenBarsEffectController.State(_spec.top, _spec.bottom);
}
