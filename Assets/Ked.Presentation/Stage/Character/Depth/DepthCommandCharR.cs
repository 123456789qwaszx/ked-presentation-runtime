using System;
using System.Collections;
using Ked.Presentation.Core;
using UnityEngine;

[Serializable]
public sealed class DepthCommandSpecCharR : CharacterRigCommandSpecBase
{
    [Header("Depth")]
    [Tooltip("깊이(level 눈금 — far 0 · back 10 · mid 14 · front 16 · close 20).")]
    public float level = DepthLevelLabels.Mid;

    [Header("Tween")]
    [Tooltip("0 이하이면 즉시 맞춥니다.")]
    public float duration = 0.4f;

    public EaseKind ease = EaseKind.OutCubic;
}

/// <summary>
/// depth — 슬롯의 깊이 숫자를 바꾼다(docs/PLAN_slot-depth.md). 샷 커맨드와 같은 꼴이다:
/// 다음 깊이를 넘기기만 하고, 전환과 화면(크기 · Y)은 SlotDepthSystem이 소유한다.
/// 코어 폴드(StageReducer.ApplyDepth)와 같은 끝값을 낸다.
/// </summary>
public sealed class DepthCommandCharR : CommandBase
{
    // 스텝 경계에서 남은 전환을 몇 배로 돌릴지 — 크기는 그 줄의 연기라 다음 줄이 열리면 서둘러 끝낸다(size와 같다).
    private const float StepFinishSpeedUp = 30f;

    private readonly PresentationStage _stage;
    private readonly DepthCommandSpecCharR _spec;
    private readonly SlotDepthSystem _depth;

    private CharacterRigRefs _rig;

    public override bool WaitForCompletion => _spec.wait;

    public DepthCommandCharR(PresentationStage stage, DepthCommandSpecCharR spec, SlotDepthSystem depth)
    {
        _stage = stage;
        _spec = spec;
        _depth = depth;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        ResolveRig();

        _depth.Follow(_rig, _spec.level, _spec.duration, _spec.ease);

        if (!_spec.wait)
            yield break;

        while (_depth.IsTransitioning(_rig))
            yield return null;
    }

    protected override void OnSkip()
    {
        ResolveRig();

        _depth.Snap(_rig, _spec.level);
    }

    protected override void OnStepLifetimeFinished()
    {
        if (_rig != null)
            _depth.Accelerate(_rig, StepFinishSpeedUp);
    }

    private void ResolveRig()
    {
        if (_rig == null)
            _rig = CharacterRigResolver.ResolveRig(_stage, _spec.roleKey);
    }
}
