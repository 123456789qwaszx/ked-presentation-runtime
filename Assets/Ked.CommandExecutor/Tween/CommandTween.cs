using System;

/// <summary>
/// 시간에 따른 진행도(0~1)를 제공하는 단일 트윈.
/// 값의 보간과 이징은 onProgress에 위임한다.
/// 
/// 종료 방식:
/// - 자연 완료: 진행도 1 적용 후 OnComplete 호출
/// - Complete: 즉시 진행도 1 적용 후 OnComplete 호출
/// - Stop: 현재 값 유지, 콜백 없이 종료
/// </summary>
public sealed class CommandTween
{
    private readonly Action<float> _onProgress;
    private double _elapsed;

    internal CommandTween(object target, float duration, Action<float> onProgress, Action onComplete)
    {
        Target = target;
        Duration = duration;
        _onProgress = onProgress;
        OnComplete = onComplete;
    }

    /// <summary>트윈이 제어하는 대상. 대상별 일괄 제어에 사용한다.</summary>
    public object Target { get; }

    /// <summary>트윈의 지속 시간(초).</summary>
    public float Duration { get; }

    /// <summary>실행 중 여부.</summary>
    public bool IsActive { get; private set; } = true;

    /// <summary>진행 속도 배율.</summary>
    public float Speed { get; set; } = 1f;

    /// <summary>완료 시 호출된다. Stop으로 종료하면 호출되지 않는다.</summary>
    public Action OnComplete { get; set; }

    /// <summary>진행도 1을 적용하고 트윈을 완료한다.</summary>
    public void Complete()
    {
        if (!IsActive)
            return;

        IsActive = false;

        _onProgress?.Invoke(1f);
        OnComplete?.Invoke();
    }

    /// <summary>현재 값을 유지하고 트윈을 종료한다.</summary>
    public void Stop()
    {
        IsActive = false;
    }

    internal void Advance(double deltaSeconds, bool sample)
    {
        if (!IsActive)
            return;

        // 일반 프레임은 기존 float 연산을 유지한다. 시각 지정은 글자마다 나누어도
        // 누적 오차가 생기지 않도록 double로 더하고 가장 가까운 마이크로초에 끝낸다.
        _elapsed = sample
            ? _elapsed + deltaSeconds * Speed
            : (float)_elapsed + (float)deltaSeconds * Speed;

        if (_elapsed >= Duration || (sample && Duration - _elapsed < 0.5e-6))
        {
            Complete();
            return;
        }

        _onProgress?.Invoke((float)_elapsed / Duration);
    }
}
