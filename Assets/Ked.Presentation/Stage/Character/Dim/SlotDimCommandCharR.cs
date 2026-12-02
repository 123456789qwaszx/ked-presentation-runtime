using System;
using System.Collections;
using Ked.Presentation.Core;
using UnityEngine;

[Serializable]
public sealed class SlotDimCommandSpecCharR : CharacterRigCommandSpecBase
{
    [Header("Dim")]
    [Tooltip("세기 — 그 리그의 밝기는 ×(1 − 세기). 0이면 걷는다.")]
    [Range(0f, 1f)] public float amount;

    [Header("Tween")]
    public float duration = 0.3f;
    public EaseKind ease = EaseKind.Linear;
}

/// <summary>
/// dim 슬롯 세기 [길이] [이징] — 리그 하나를 어둡게 한다(검정을 곱한다). 배경만 어둡게는 배경 슬롯에 적는다.
/// 커맨드는 의도만 넘기고 전환은 리그가 갖는다 — 스텝 경계에 묶이지 않아 줄을 넘는다. 기다리지 않는다.
/// 압축(빨리 넘기기 · 스텝 서두르기 · 시크)에서는 끝값을 바로 세운다(OnSkip).
/// </summary>
public sealed class SlotDimCommandCharR : CommandBase
{
    private readonly PresentationStage _stage;
    private readonly SlotDimCommandSpecCharR _spec;
    private readonly RigDimSystem _dim;

    public SlotDimCommandCharR(PresentationStage stage, SlotDimCommandSpecCharR spec, RigDimSystem dim)
    {
        _stage = stage;
        _spec = spec;
        _dim = dim;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        _dim.FollowSlot(CharacterRigResolver.ResolveRig(_stage, _spec.roleKey), _spec.amount, _spec.duration, _spec.ease);
        yield break;
    }

    protected override void OnSkip()
        => _dim.SnapSlot(CharacterRigResolver.ResolveRig(_stage, _spec.roleKey), _spec.amount);
}
