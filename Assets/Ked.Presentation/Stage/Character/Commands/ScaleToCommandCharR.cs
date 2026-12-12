using System;
using Ked.Presentation.Core;
using UnityEngine;

[Serializable]
public class ScaleToCommandSpecCharR : CharacterRigCommandSpecBase
{
    [Header("Node")]
    public CharacterRigNode node = CharacterRigNode.CharacterPortrait_ActingScale;

    [Header("Scale (XY)")]
    public Vector2 toScale = Vector2.one;

    [Header("Mode")]
    [Tooltip("false면 toScale을 절대 scale로 사용합니다. true면 현재 scale에 toScale을 곱한 값을 목표로 사용합니다.")]
    public bool relativeToCurrent = false;

    [Header("From")]
    public bool overrideFromScale = false;
    public Vector2 fromScale = Vector2.one;

    [Header("Tween")]
    public float duration = 0.4f;
    public EaseKind ease = EaseKind.OutCubic;
}

public sealed class ScaleToCommandCharR : ClaimTweenCommandBase
{
    private readonly PresentationStage _stage;
    private CharacterRigRefs _rig;
    private readonly ScaleToCommandSpecCharR _spec;

    private RectTransform _rect;

    private Vector2 _startScale;
    private NodeTarget _target;
    private Vector3 _endScale;

    public override bool WaitForCompletion => _spec.wait;

    protected override float TweenDuration => _spec.duration;

    public ScaleToCommandCharR(PresentationStage stage, ScaleToCommandSpecCharR spec)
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

        if (_spec.overrideFromScale)
            ApplyScaleXY(_rect, _spec.fromScale);

        Vector3 currentScale = _rect.localScale;
        _startScale = new Vector2(currentScale.x, currentScale.y);

        // ── 코어: 목표 계산. z는 타깃이 건드리지 않는다 (라이브 z 유지 규약) ──
        _target = RigTargets.ScaleTo(_rect, _spec, _startScale);

        Vector2 targetScale = _target.Value.XY.ToUnity();

        _endScale = currentScale;
        _endScale.x = targetScale.x;
        _endScale.y = targetScale.y;
    }

    protected override CommandTween CreateTween(float duration)
    {
        Vector3 from = _rect.localScale;

        return CommandTweens.Play(
            _rect,
            duration,
            progress =>
            {
                float eased = EaseFunctions.Evaluate(_spec.ease, progress);
                _rect.localScale = Vector3.LerpUnclamped(from, _endScale, eased);
            });
    }

    protected override void OnCommitFinalState()
        => NodeTargetWriter.Write(_rect, _target);

    private static void ApplyScaleXY(RectTransform rect, Vector2 targetXY)
    {
        Vector3 scale = rect.localScale;
        scale.x = targetXY.x;
        scale.y = targetXY.y;
        rect.localScale = scale;
    }
}