using System;
using Ked.Presentation.Core;
using UnityEngine;

[Serializable]
public class MoveByCommandSpecCharR : CharacterRigCommandSpecBase
{
    [Header("Node (Track or Rig)")]
    public CharacterRigNode node = CharacterRigNode.CharSlot_Track;

    [Header("Move")]
    [Tooltip(
        "false: delta를 현재 anchoredPosition 기준 상대 오프셋으로 사용.\n" +
        "true: delta를 목표 anchoredPosition 절대값으로 사용.")]
    public bool useAbsolutePosition = false;

    [Tooltip(
        "useAbsolutePosition=false: 현재 anchoredPosition에 더해질 오프셋.\n" +
        "useAbsolutePosition=true: 이동할 목표 anchoredPosition.")]
    public Vector2 delta = Vector2.zero;

    [Header("Tween")]
    [Tooltip("트윈 시간. <= 0이면 즉시 dest로 스냅")]
    public float duration = 0.4f;

    public EaseKind ease = EaseKind.OutCubic;
}

public sealed class MoveByCommandCharR : ClaimTweenCommandBase
{
    private readonly PresentationStage _stage;
    private CharacterRigRefs _rig;
    private readonly MoveByCommandSpecCharR _spec;

    private RectTransform _rect;

    private Vector2 _startPos;
    private Vector2 _destPos;
    private NodeTarget _target;

    public override bool WaitForCompletion => _spec.wait;

    protected override float TweenDuration => _spec.duration;

    public MoveByCommandCharR(PresentationStage stage, MoveByCommandSpecCharR spec)
    {
        _stage = stage;
        _spec = spec;
    }

    protected override void ResolveRefs()
    {
        _rig = CharacterRigResolver.ResolveRig(_stage, _spec.roleKey);
        _rect = _rig.GetRect(_spec.node);
    }

    protected override void ClaimTarget()
    {
        CommandTweens.Complete(_rect);
        _startPos = _rect.anchoredPosition;

        _target = RigTargets.MoveBy(_rect, _spec, _startPos);
        _destPos = _target.Value.XY.ToUnity();
    }

    protected override CommandTween CreateTween(float duration)
    {
        Vector2 from = _rect.anchoredPosition;

        return CommandTweens.Play(
            _rect,
            duration,
            progress =>
            {
                float eased = EaseFunctions.Evaluate(_spec.ease, progress);
                _rect.anchoredPosition = Vector2.LerpUnclamped(from, _destPos, eased);
            });
    }

    protected override void OnCommitFinalState()
        => NodeTargetWriter.Write(_rect, _target);

}
