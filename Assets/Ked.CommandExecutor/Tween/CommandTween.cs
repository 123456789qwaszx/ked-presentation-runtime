using System;

/// <summary>
/// 트윈 하나 — 값 하나를 시간에 걸쳐 옮기는 일. CommandTweens.Play가 만들고 CommandTweens.Tick이 돌린다.
///
/// 아는 것은 진행도(0 → 1, 곧은 시간)뿐이다. 무엇을 어떤 곡선으로 옮기는지는 만든 쪽이 진행도 콜백에서 정한다 —
/// 실행기는 이징도 무대도 모른다.
///
/// 끝나는 길은 셋이다:
///   - 제 길이를 다 돌았다      → 진행도 1을 쓰고 OnComplete를 부른다
///   - Complete()              → 지금 바로 위와 같이 끝낸다(앞 트윈을 끝값으로 확정할 때)
///   - Stop()                  → 아무것도 쓰지 않고, 부르지 않고 내린다(지금 자리에서 멈출 때)
/// 어느 길이든 한 번 끝난 트윈은 다시 돌지 않는다(IsActive가 false).
/// </summary>
public sealed class CommandTween
{
    private readonly Action<float> _onProgress;
    private float _elapsed;

    internal CommandTween(object target, float duration, Action<float> onProgress, Action onComplete)
    {
        Target = target;
        Duration = duration;
        _onProgress = onProgress;
        OnComplete = onComplete;
    }

    /// <summary>이 트윈이 움직이는 것 — CommandTweens.Complete(target) · Stop(target)이 이것으로 가린다(참조 비교).</summary>
    public object Target { get; }

    /// <summary>길이(초). 0 이하면 처음 도는 순간에 끝난다.</summary>
    public float Duration { get; }

    /// <summary>아직 도는 중인가. 끝났거나 내려졌으면 false — 기다리는 쪽은 이것이 false가 될 때까지 기다린다.</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>빠르기 배율. 스텝 경계에서 남은 움직임을 서둘러 끝낼 때 올린다(같은 곡선을 이어 간다).</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>끝값을 쓴 뒤에 한 번 불린다. Stop()으로 내리면 불리지 않는다.</summary>
    public Action OnComplete { get; set; }

    /// <summary>지금 바로 끝낸다 — 진행도 1을 쓰고 OnComplete를 부른다. 이미 끝난 트윈이면 아무것도 안 한다.</summary>
    public void Complete()
    {
        if (!IsActive)
            return;

        // 먼저 내린다 — 콜백 안에서 같은 대상을 다시 Complete해도 이 트윈으로 돌아오지 않는다.
        IsActive = false;

        _onProgress?.Invoke(1f);
        OnComplete?.Invoke();
    }

    /// <summary>확정 없이 내린다 — 값은 지금 자리에 남고 OnComplete는 불리지 않는다.</summary>
    public void Stop()
    {
        IsActive = false;
    }

    // CommandTweens.Tick이 부른다.
    internal void Advance(float deltaSeconds)
    {
        if (!IsActive)
            return;

        _elapsed += deltaSeconds * Speed;

        if (_elapsed >= Duration)
        {
            Complete();
            return;
        }

        _onProgress?.Invoke(_elapsed / Duration);
    }
}
