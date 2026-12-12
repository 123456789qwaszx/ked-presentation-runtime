using System;
using Ked.Presentation.Core;
using UnityEngine;

[Serializable]
public class RotateToCommandSpecCharR : CharacterRigCommandSpecBase
{
    [Header("Node")]
    public CharacterRigNode node = CharacterRigNode.CharSlot_Rotation;

    [Header("Rotation (localEulerAngles)")]
    public Vector3 toEuler = Vector3.zero;

    [Header("Mode")]
    [Tooltip("false면 toEuler를 절대 localEulerAngles로 사용합니다. true면 현재 localEulerAngles에 toEuler를 더합니다.")]
    public bool relativeToCurrent = false;

    [Header("From")]
    public bool overrideFromEuler = false;
    public Vector3 fromEuler = Vector3.zero;

    [Header("Tween")]
    public float duration = 0.4f;
    public EaseKind ease = EaseKind.OutCubic;
}

public sealed class RotateToCommandCharR : ClaimTweenCommandBase
{
    private readonly PresentationStage _stage;
    private CharacterRigRefs _rig;
    private readonly RotateToCommandSpecCharR _spec;

    private RectTransform _rect;

    private Vector3 _startEuler;
    private Vector3 _targetEuler;
    private NodeTarget _target;

    public override bool WaitForCompletion => _spec.wait;

    protected override float TweenDuration => _spec.duration;

    public RotateToCommandCharR(PresentationStage stage, RotateToCommandSpecCharR spec)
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

        if (_spec.overrideFromEuler)
            _rect.localEulerAngles = _spec.fromEuler;

        _startEuler = _rect.localEulerAngles;

        // ── 코어: 목표 계산 ──
        // 회전도 게시한다. SwayPivot은 측정 체인 위라 RectChainMath가 euler를 읽는다 —
        // 같은 줄의 place가 회전 중간값을 보면 일반 재생과 롤백이 다른 자리를 낸다.
        _target = RigTargets.RotateTo(_rect, _spec, _startEuler);
        _rig.PlacementTargets.Reserve(_rect, _target, Releases);
        _targetEuler = _target.Value.ToUnity();
    }

    // 가까운 쪽으로 돈다 — 축마다 180°를 넘는 변화는 반대로 돈다. 도는 동안은 시작값 + 변화 × 진행도를 쓰고, 끝값은 확정이 쓴다.
    protected override CommandTween CreateTween(float duration)
    {
        Vector3 from = _rect.localEulerAngles;

        Vector3 change = new(
            ShortestChange(from.x, _targetEuler.x),
            ShortestChange(from.y, _targetEuler.y),
            ShortestChange(from.z, _targetEuler.z));

        return EasedTween.Play(_rect, duration, _spec.ease, t => _rect.localEulerAngles = from + change * t);
    }

    protected override void OnCommitFinalState()
        => NodeTargetWriter.Write(_rect, _target);

    private static float ShortestChange(float from, float to)
    {
        if (to > 360f)
            to %= 360f;

        float change = to - from;
        float size = Mathf.Abs(change);

        if (size > 180f)
            change = change > 0f ? -(360f - size) : 360f - size;

        return change;
    }

}
