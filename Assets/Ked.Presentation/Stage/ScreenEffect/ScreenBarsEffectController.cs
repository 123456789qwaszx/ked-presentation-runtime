using Ked.Presentation.Core;
using UnityEngine;
using UnityEngine.UI;

// 띠는 장면 전역 의도다 — 커맨드가 "띠가 이만큼 서 있어야 한다 / 걷혀 있어야 한다"를 쓰고, 화면은 이 컨트롤러가 따라간다(IntentTransition).
// 전환은 이 컨트롤러가 갖는다 — 줄이 바뀌어도 제 길이로 간다(덮개와 같다 — docs/PLAN_screen-cover.md §8).
// 띠는 화면 위아래에서 자라 들어오고 줄어 나간다. 다 걷히면 그리지 않는다.
[DisallowMultipleComponent]
[RequireComponent(typeof(ScreenBarsGraphic))]
public sealed class ScreenBarsEffectController :
    MonoBehaviour,
    IScreenEffectController
{
    /// <summary>높이를 적지 않았을 때의 띠 — 위 · 아래 각각 화면 높이의 이만큼.</summary>
    public const float DefaultHeight = 0.124f;

    public readonly struct State
    {
        /// <summary>위 띠의 높이 — 화면 높이에 대한 비(0 = 없음).</summary>
        public readonly float Top;

        /// <summary>아래 띠의 높이 — 화면 높이에 대한 비(0 = 없음).</summary>
        public readonly float Bottom;

        public State(float top, float bottom)
        {
            Top = Mathf.Clamp01(top);
            Bottom = Mathf.Clamp01(bottom);
        }

        public static State Lerp(State from, State to, float t)
        {
            t = Mathf.Clamp01(t);

            return new State(
                Mathf.Lerp(from.Top, to.Top, t),
                Mathf.Lerp(from.Bottom, to.Bottom, t));
        }
    }

    private ScreenBarsGraphic _graphic;
    private float _top;
    private float _bottom;

    private IntentTransition<State> _transition;

    public State Presented => new(_top, _bottom);
    public State Intent => Transition.Intent;
    public bool IsTransitioning => Transition.IsTransitioning;

    // 띠는 단색이라 머티리얼이 없다 — 빌더가 Resources에서 찾지 않는다.
    public Material SourceMaterial => null;

    private IntentTransition<State> Transition
    {
        get
        {
            if (_transition != null)
                return _transition;

            _transition = new IntentTransition<State>(Presented, () => Presented, ApplyState, State.Lerp, this);
            return _transition;
        }
    }

    private void Awake() => ApplyToGraphic();

    private void OnDestroy()
    {
        KillTween(false);
    }

    // 띠는 제 그림(ScreenBarsGraphic)을 쓴다 — 빌더가 넘기는 Image · 머티리얼은 없다.
    public void Bind(Image image, Material sourceMaterial) => ApplyToGraphic();

    public void Follow(in State intent, float duration, EaseKind ease) => Transition.Follow(intent, duration, ease);

    public void Snap(in State intent) => Transition.Snap(intent);

    // 기준 상태 — 전환을 멈추고 걷는다.
    public void ClearImmediate()
    {
        Snap(new State(0f, 0f));
    }

    public void KillTween(bool complete)
    {
        if (complete)
            Snap(Intent);
        else
            Transition.Stop();
    }

    private void ApplyState(State state)
    {
        _top = state.Top;
        _bottom = state.Bottom;

        ApplyToGraphic();
    }

    private void ApplyToGraphic()
    {
        if (_graphic == null)
            _graphic = GetComponent<ScreenBarsGraphic>();

        if (_graphic == null)
            return;

        _graphic.raycastTarget = false;
        _graphic.color = Color.black;
        _graphic.SetBars(_top, _bottom);

        // 다 걷힌 띠는 그리지 않는다 — 평소에는 비용이 없다.
        _graphic.enabled = _top > 0f || _bottom > 0f;
    }
}
