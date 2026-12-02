using System;
using System.Collections;
using Ked.Presentation.Core;
using UnityEngine;

[Serializable]
public sealed class StageDimCommandSpec : CommandSpecBase
{
    [Header("Target")]
    public string stage = StageKeyParser.DefaultStage;

    [Tooltip("true면 모든 어둡게를 걷는다(stage_dim_reset) — 무대의 세기와 슬롯의 세기 전부. stage · amount는 쓰지 않는다.")]
    public bool resetAll;

    [Header("Dim")]
    [Tooltip("세기 — 그 무대에 선 리그의 밝기는 ×(1 − 세기). 0이면 걷는다.")]
    [Range(0f, 1f)] public float amount;

    [Header("Tween")]
    public float duration = 0.3f;
    public EaseKind ease = EaseKind.Linear;
}

/// <summary>
/// stage_dim all 세기 [길이] [이징] [무대] — 그 무대에 선 리그 전부를 어둡게 한다. stage_dim_reset은 모든 어둡게를 걷는다.
/// 커맨드는 의도만 넘기고 전환은 RigDimSystem이 갖는다 — 스텝 경계에 묶이지 않아 줄을 넘는다. 기다리지 않는다.
/// 압축(빨리 넘기기 · 스텝 서두르기 · 시크)에서는 끝값을 바로 세운다(OnSkip).
/// </summary>
public sealed class StageDimCommand : CommandBase
{
    private readonly StageDimCommandSpec _spec;
    private readonly RigDimSystem _dim;

    public StageDimCommand(StageDimCommandSpec spec, RigDimSystem dim)
    {
        _spec = spec;
        _dim = dim;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        if (_spec.resetAll)
            _dim.FollowReset(_spec.duration, _spec.ease);
        else
            _dim.FollowStage(_spec.stage, _spec.amount, _spec.duration, _spec.ease);

        yield break;
    }

    protected override void OnSkip()
    {
        if (_spec.resetAll)
            _dim.ClearImmediate();
        else
            _dim.SnapStage(_spec.stage, _spec.amount);
    }
}
