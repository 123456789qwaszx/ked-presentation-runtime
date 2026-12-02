using System;
using Ked.Presentation.Core;

/// <summary>
/// 곡선을 입힌 트윈 — CommandTweens.Play에 코어 이징(EaseFunctions)을 입힌 입구다.
/// apply는 곡선을 지난 진행도를 받는다(0 → 1. Back · Elastic은 그 범위를 벗어날 수 있다 — 값은 LerpUnclamped로 옮긴다).
/// 실행기는 이징을 모른다 — 곡선은 무대 쪽에서 입힌다.
/// </summary>
public static class EasedTween
{
    public static CommandTween Play(object target, float duration, EaseKind ease, Action<float> apply, Action onComplete = null)
        => CommandTweens.Play(target, duration, progress => apply(EaseFunctions.Evaluate(ease, progress)), onComplete);
}
