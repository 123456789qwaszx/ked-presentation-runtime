using System;

// 호스트가 프레임마다 한 번 전진시킨다. 글 · 간격 · 트윈 · 이모지는 같은 경과 시간을 쓴다.
// 게임의 UI와 입력은 이 시계를 쓰지 않는다(docs/PLAN_playback-clock.md).
public sealed class PlaybackClock
{
    public const float NormalRate = 1f;
    private const float MinRate = 0.05f;

    public float Rate { get; private set; } = NormalRate;
    public bool IsSlowed => Rate < NormalRate;

    /// <summary>지금까지 흘러간 재생 시간(초).</summary>
    public double Now { get; private set; }

    /// <summary>이번 프레임의 재생 시간(초). 트윈과 이모지에 그대로 전달한다.</summary>
    public float DeltaTime { get; private set; }

    // 새 배율은 다음 프레임부터 적용한다.
    public void SetRate(float rate)
    {
        if (IsFinite(rate))
            Rate = Math.Max(MinRate, Math.Min(rate, NormalRate));
    }

    // 긴 프레임의 상한도 한 번만 적용한다. 시각을 읽는 쪽만 앞서 가면 앵커와 연출이 어긋난다.
    public void AdvanceFrame(float unscaledSeconds, float maximumSeconds)
    {
        DeltaTime = IsFinite(unscaledSeconds) && IsFinite(maximumSeconds) && unscaledSeconds > 0 && maximumSeconds > 0
            ? Math.Min(unscaledSeconds, maximumSeconds) * Rate
            : 0f;
        Now += DeltaTime;
    }

    private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
