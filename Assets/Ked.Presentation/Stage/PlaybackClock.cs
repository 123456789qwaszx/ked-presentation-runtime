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

    public float Rate { get; private set; } = NormalRate;

    public bool IsSlowed => Rate < NormalRate;

    public void SetRate(float rate)
    {
        Rate = Mathf.Clamp(rate, MinRate, NormalRate);
        DOTween.unscaledTimeScale = Rate;
    }
}