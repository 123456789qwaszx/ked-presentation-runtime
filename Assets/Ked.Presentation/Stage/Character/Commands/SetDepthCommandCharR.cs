using System;
using Ked.Presentation.Core;
using UnityEngine;

[Serializable]
public sealed class SetDepthCommandSpecCharR : CharacterRigCommandSpecBase
{
    [Header("Depth")]
    public CharacterDepthKey preset = CharacterDepthKey.Mid;

    [Tooltip("true이면 preset 대신 level을 사용합니다.")]
    public bool useLevel = false;
    public float level = 5f;

    [Tooltip("true이면 level · preset 대신 배율을 직접 놓습니다(size 슬롯 x1.04). Y는 건드리지 않습니다.")]
    public bool useScale = false;
    public float scale = 1f;

    [Tooltip("true이면 배율만 놓고 Y(DepthOffset)는 지금 값 그대로 둡니다(size 슬롯 14 keep_y).")]
    public bool keepY = false;

    [Header("Nodes")]
    public CharacterRigNode depthYNode = CharacterRigNode.CharacterPortrait_DepthOffset;
    public CharacterRigNode depthScaleNode = CharacterRigNode.CharacterPortrait_DepthScale;

    [Header("Tween")]
    public float duration = 0.4f;
    public EaseKind ease = EaseKind.OutCubic;
}

/// <summary>
/// size — 그 사람의 크기. 깊이 레벨의 Y(DepthOffset)와 배율(DepthScale)을 그대로 놓는다. 무대를 재지 않는다 —
/// level 커브가 낸 값(또는 적힌 배율)이 곧 목표다. keep_y · x배율이면 Y를 건드리지 않는다(docs/PLAN_rig-layers.md L6).
/// 깊이는 초상만 곱한다 — 슬롯의 자리 · 움직임(place · left · right · up · down)은 어느 크기에서나 그대로다.
/// 코어 폴드(NodeTargets.TrySetDepth)와 같은 값을 낸다.
/// </summary>
public sealed class SetDepthCommandCharR : ClaimTweenCommandBase
{
    private readonly SetDepthCommandSpecCharR _spec;
    private readonly CharacterDepthTuningSO _globalTuning;

    private RectTransform _depthYRect;
    private RectTransform _depthScaleRect;

    private bool _movesY;
    private Vector2 _destDepthY;
    private Vector2 _destDepthScale;
    private NodeTarget _depthYTarget;
    private NodeTarget _depthScaleTarget;

    public override bool WaitForCompletion => _spec.wait;

    protected override float TweenDuration => _spec.duration;

    private readonly PresentationStage _stage;
    private CharacterRigRefs _rig;

    public SetDepthCommandCharR(
        PresentationStage stage,
        SetDepthCommandSpecCharR spec,
        CharacterDepthTuningSO globalTuning)
    {
        _stage = stage;
        _spec = spec;
        _globalTuning = globalTuning;
    }

    protected override void ResolveRefs()
    {
        _rig = CharacterRigResolver.ResolveRig(_stage, _spec.roleKey);

        _depthYRect = _rig.GetRect(_spec.depthYNode);
        _depthScaleRect = _rig.GetRect(_spec.depthScaleNode);
    }

    protected override void ClaimTarget()
    {
        CommandTweens.Complete(_depthYRect);
        CommandTweens.Complete(_depthScaleRect);

        if (_spec.useScale)
        {
            // 배율을 직접 — 레벨이 없어 Y의 근거가 없다.
            _movesY = false;
            _destDepthScale = new Vector2(_spec.scale, _spec.scale);
        }
        else
        {
            CharacterDepthPresetValue depth = _spec.useLevel
                ? _globalTuning.ResolveLevel(_spec.level)
                : _globalTuning.ResolveLevel(LevelOf(_spec.preset));

            _movesY = !_spec.keepY;
            _destDepthY = depth.depthY;
            _destDepthScale = new Vector2(depth.depthScale, depth.depthScale);
        }

        if (_movesY)
        {
            _depthYTarget = NodeTarget.AnchoredPosition(_depthYRect.name, _destDepthY.ToCore());
            _rig.PlacementTargets.Reserve(_depthYRect, _depthYTarget, Releases);
        }

        _depthScaleTarget = NodeTarget.LocalScaleXY(_depthScaleRect.name, _destDepthScale.ToCore());
        _rig.PlacementTargets.Reserve(_depthScaleRect, _depthScaleTarget, Releases);
    }

    /// <summary>
    /// 깊이는 Y와 배율이 함께 움직여야 한 몸이라, 트윈 하나가 두 노드를 같은 진행도로 쓴다. 트윈의 대상은 배율 노드다 —
    /// Y를 건드리지 않는 size도 앞 size의 트윈을 끝낼 수 있게(ClaimTarget이 두 노드를 다 확정한다).
    /// </summary>
    protected override CommandTween CreateTween(float duration)
    {
        Vector2 fromY = _depthYRect.anchoredPosition;
        Vector3 fromScale = _depthScaleRect.localScale;
        // z는 라이브 그대로 — 확정(NodeTargetWriter)과 같은 규칙이다.
        Vector3 toScale = new(_destDepthScale.x, _destDepthScale.y, fromScale.z);

        return EasedTween.Play(_depthScaleRect, duration, _spec.ease, t =>
        {
            if (_movesY)
                _depthYRect.anchoredPosition = Vector2.LerpUnclamped(fromY, _destDepthY, t);

            _depthScaleRect.localScale = Vector3.LerpUnclamped(fromScale, toScale, t);
        });
    }

    protected override void OnCommitFinalState()
    {
        if (_movesY)
            NodeTargetWriter.Write(_depthYRect, _depthYTarget);

        NodeTargetWriter.Write(_depthScaleRect, _depthScaleTarget);
    }


    // 라벨은 깊이 곡선 위의 눈금이다(코어 DepthLevelLabels) — 독립된 프리셋 값이 없다.
    private static float LevelOf(CharacterDepthKey preset)
    {
        DepthLevelLabels.TryGetLevel(preset.ToString(), out float level);
        return level;
    }
}
