using System;
using System.Collections.Generic;
using Ked.Presentation.Core;

/// <summary>
/// 어둡게 — 리그마다 검정을 곱한다(docs/PLAN_slot-depth.md D14). 층의 어둡기 판을 대신한다.
/// 출처는 둘이고 서로 지우지 않는다 — 리그의 밝기는 (1 − 슬롯의 세기) × (1 − 무대의 세기)다.
///   슬롯   dim 슬롯 세기        그 리그 하나. 전환은 리그(RigVisualEffectController)가 갖는다
///   무대   stage_dim all 세기   그 무대에 선 리그 전부. 의도는 무대마다 여기서 들고, 나중에 선 리그도 같은 세기로 선다
/// 커맨드는 의도만 넘기고 전환은 스텝 경계에 묶이지 않는다 — 줄을 넘는다.
/// </summary>
public sealed class RigDimSystem
{
    private sealed class StageDim
    {
        public float Amount;
        public IntentTransition<float> Transition;
    }

    private readonly StageRigRegistry _stages;
    private readonly CharacterRigRegistry _rigs;

    private readonly Dictionary<string, StageDim> _stageDims = new(StringComparer.Ordinal);
    private readonly List<CharacterRigRefs> _alive = new();

    public RigDimSystem(StageRigRegistry stages, CharacterRigRegistry rigs)
    {
        _stages = stages ?? throw new ArgumentNullException(nameof(stages));
        _rigs = rigs ?? throw new ArgumentNullException(nameof(rigs));
    }

    /// <summary>그 무대의 지금 세기(보이는 값). 0 = 그대로, 1 = 검정.</summary>
    public float StageAmount(string stageKey)
        => _stageDims.TryGetValue(stageKey, out StageDim dim) ? dim.Amount : 0f;

    public bool IsStageTransitioning(string stageKey)
        => _stageDims.TryGetValue(stageKey, out StageDim dim) && dim.Transition.IsTransitioning;

    // 무대 — 없는 무대는 레지스트리가 예외로 알린다.
    public void FollowStage(string stageKey, float amount, float duration, EaseKind ease)
        => Ensure(stageKey).Transition.Follow(Clamp01(amount), duration, ease);

    public void SnapStage(string stageKey, float amount)
        => Ensure(stageKey).Transition.Snap(Clamp01(amount));

    // 슬롯
    public void FollowSlot(CharacterRigRefs rig, float amount, float duration, EaseKind ease)
        => rig.VisualEffect?.FollowSlotDim(amount, duration, ease);

    public void SnapSlot(CharacterRigRefs rig, float amount)
        => rig.VisualEffect?.SnapSlotDim(amount);

    /// <summary>모든 어둡게를 걷는다(stage_dim_reset) — 무대의 세기와 살아 있는 리그의 슬롯 세기 전부.</summary>
    public void FollowReset(float duration, EaseKind ease)
    {
        foreach (StageDim dim in _stageDims.Values)
            dim.Transition.Follow(0f, duration, ease);

        _alive.Clear();
        _rigs.CollectAliveRigs(_alive);

        for (int i = 0; i < _alive.Count; i++)
            _alive[i].VisualEffect?.FollowSlotDim(0f, duration, ease);
    }

    /// <summary>기준 상태 — 전환을 멈추고 모두 걷는다(정지 · 장면 경계 · 압축 중의 reset). 되감기는 정지 → 루트부터 시크라 시크가 다시 세운다.</summary>
    public void ClearImmediate()
    {
        foreach (StageDim dim in _stageDims.Values)
            dim.Transition.Snap(0f);

        _alive.Clear();
        _rigs.CollectAliveRigs(_alive);

        for (int i = 0; i < _alive.Count; i++)
            _alive[i].VisualEffect?.SnapSlotDim(0f);
    }

    /// <summary>새로 선 리그에 그 무대의 지금 세기를 쓴다 — 어두운 무대에 들어서는 인물은 어두운 채로 선다.</summary>
    public void ApplyTo(CharacterRigRefs rig)
    {
        if (rig?.VisualEffect == null || rig.Stage == null)
            return;

        rig.VisualEffect.SetStageDim(StageAmount(rig.Stage.StageKey));
    }

    private StageDim Ensure(string stageKey)
    {
        if (_stageDims.TryGetValue(stageKey, out StageDim dim))
            return dim;

        // 무대가 있는지 본다 — 없으면 여기서 예외.
        string key = _stages.Get(stageKey).StageKey;

        dim = new StageDim();
        dim.Transition = new IntentTransition<float>(
            0f,
            () => dim.Amount,
            amount => Present(key, dim, amount),
            (from, to, t) => from + (to - from) * t,
            dim);

        _stageDims[key] = dim;
        return dim;
    }

    private void Present(string stageKey, StageDim dim, float amount)
    {
        dim.Amount = amount;

        _alive.Clear();
        _rigs.CollectAliveRigs(_alive);

        for (int i = 0; i < _alive.Count; i++)
        {
            CharacterRigRefs rig = _alive[i];

            if (rig.Stage != null && rig.Stage.StageKey == stageKey)
                rig.VisualEffect?.SetStageDim(amount);
        }
    }

    private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
}
