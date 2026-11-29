using DG.Tweening;
using UnityEngine;

// 재생의 시계 — 연출 · 글 · 줄의 간격 · 이모지가 함께 읽는 배율 하나(docs/PLAN_playback-clock.md).
// 보통은 1이다. 느린 배속(0.5 · 0.25)은 이 배율을 낮춰, 재생 전체를 같은 비율로 늘여 보인다.
//
// 재생의 시간은 유니티의 시간 배율(Time.timeScale)과 떨어져 있다 — 게임이 그것을 무엇에 쓰든 재생은 제 박자로 돈다.
// 그래서 배율도 여기 따로 둔다. 바꾸는 곳은 한 군데다(PlaybackFeatureController).
//
// 연출의 트윈은 모두 유니티의 시간 배율과 떨어진 트윈(SetUpdate(true))이라, DOTween이 그런 트윈에만 거는
// 전체 배율(DOTween.unscaledTimeScale)로 맞춘다 — 트윈을 만드는 곳마다 배율을 넘기지 않는다.
// 이 값은 전역이다: 게임이 UI에 같은 종류의 트윈을 쓰면 그것도 함께 느려진다. 그때는 트윈마다 배율을 준다.
public sealed class PlaybackClock
{
    public const float NormalRate = 1f;

    // 0에 가까운 배율은 재생을 세운다 — 멈춤은 이 시계의 일이 아니다.
    private const float MinRate = 0.05f;

    // 배율을 마지막으로 바꾼 때의 재생 시각과 실제 시각 — 지금의 재생 시각은 거기서부터 배율만큼 흐른 것이다.
    private double _nowAtRateChange;
    private double _realAtRateChange;

    public float Rate { get; private set; } = NormalRate;

    public bool IsSlowed => Rate < NormalRate;

    // 재생의 시각(초) — 배율만큼 느리게 흐른다. 줄의 간격 · 머무름 · 글자 사이의 기다림을 이것으로 잰다.
    public double Now => _nowAtRateChange + (Time.unscaledTimeAsDouble - _realAtRateChange) * Rate;

    // 이번 프레임에 재생의 시간이 흐른 만큼(초). 프레임이 오래 멈췄다 돌아오면 유니티의 상한까지만 흐른다.
    public float DeltaTime => Mathf.Min(Time.unscaledDeltaTime, Time.maximumDeltaTime) * Rate;

    public void SetRate(float rate)
    {
        // 지금까지 흐른 시각을 먼저 굳힌다 — 새 배율은 여기서부터만 걸린다.
        _nowAtRateChange = Now;
        _realAtRateChange = Time.unscaledTimeAsDouble;

        Rate = Mathf.Clamp(rate, MinRate, NormalRate);
        DOTween.unscaledTimeScale = Rate;
    }
}