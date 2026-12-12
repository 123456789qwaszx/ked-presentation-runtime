using Ked.Presentation.Core;
using UnityEngine;

// 캐릭터의 깊이(Depth)를 특정 논리 값으로 관리.
// 그 값에 따라
// 크기, Y 위치, 카메라 반응, 렌더링 순서를 갱신하는 시스템
public sealed class SlotDepthSystem
{
    private readonly CharacterDepthTuningSO _tuning;
    private readonly PresentationShotResponseSystem _shot;
    private readonly RigDrawOrder _drawOrder;

    public SlotDepthSystem(
        CharacterDepthTuningSO tuning,
        PresentationShotResponseSystem shot,
        RigDrawOrder drawOrder)
    {
        _tuning = tuning;
        _shot = shot;
        _drawOrder = drawOrder;
    }

    // 목표 깊이. 현재 화면에 반영된 깊이는 rig.Depth.
    public float IntentOf(CharacterRigRefs rig)
        => rig.DepthTransition != null ? rig.DepthTransition.Intent : rig.Depth;

    public bool IsTransitioning(CharacterRigRefs rig)
        => rig.DepthTransition != null && rig.DepthTransition.IsTransitioning;

    // 현재 깊이에서 목표 깊이까지 전환한다.
    public void Follow(CharacterRigRefs rig, float level, float duration, EaseKind ease)
    {
        ClaimDepthTargets(rig, level);
        TransitionOf(rig).Follow(level, duration, ease);
    }

    public void Snap(CharacterRigRefs rig, float level)
    {
        ClaimDepthTargets(rig, level);
        TransitionOf(rig).Snap(level);
    }

    // 스텝 경계에서 진행 중인 전환을 가속한다.
    public void Accelerate(CharacterRigRefs rig, float speedUp)
        => rig.DepthTransition?.Accelerate(speedUp);

    // 깊이 전환의 목표 크기와 위치를 장부에 예약한다.
    // 기존 크기 트윈은 끝값으로 확정하며, 예약은 전환 완료 시 해제한다.
    private void ClaimDepthTargets(CharacterRigRefs rig, float level)
    {
        if (!rig.DepthDrivesSize)
            return;

        RectTransform offset = rig.CharacterPortrait_DepthOffset;
        RectTransform scale = rig.CharacterPortrait_DepthScale;

        CommandTweens.Complete(offset);
        CommandTweens.Complete(scale);

        TargetsAt(rig, level, out NodeTarget endY, out NodeTarget endScale);

        rig.PlacementTargets.Publish(offset, endY);
        rig.PlacementTargets.Publish(scale, endScale);
    }

    // 깊이 변경을 화면에 반영한다.
    private void Present(CharacterRigRefs rig, float level)
    {
        rig.Depth = level;

        // 깊이에 따른 카메라 반응과 그리기 순서를 갱신한다.
        _shot.ApplyResponseTo(rig);
        _drawOrder.Apply(rig.Space);

        if (!rig.DepthDrivesSize)
            return;

        TargetsAt(rig, level, out NodeTarget y, out NodeTarget scale);

        NodeTargetWriter.Write(rig.CharacterPortrait_DepthOffset, y);
        NodeTargetWriter.Write(rig.CharacterPortrait_DepthScale, scale);

        // 전환이 완료되면 예약된 목표값을 해제한다.
        if (!rig.DepthTransition.IsTransitioning)
        {
            rig.PlacementTargets.Clear(rig.CharacterPortrait_DepthOffset);
            rig.PlacementTargets.Clear(rig.CharacterPortrait_DepthScale);
        }
    }

    // 깊이 Level 을 캐릭터의 Y 위치와 크기 타겟으로 변환한다.
    private void TargetsAt(CharacterRigRefs rig, float level, out NodeTarget y, out NodeTarget scale)
    {
        CharacterDepthPresetValue value = _tuning.ResolveLevel(level);

        y = NodeTarget.AnchoredPosition(
            rig.CharacterPortrait_DepthOffset.name,
            value.depthY.ToCore());
        
        scale = NodeTarget.LocalScaleXY(
            rig.CharacterPortrait_DepthScale.name,
            new Vec2(value.depthScale, value.depthScale));
    }

    // 리그 루트를 수명 소유자로 하는 깊이 전환을 생성하거나 반환한다.
    private IntentTransition<float> TransitionOf(CharacterRigRefs rig)
        => rig.DepthTransition ??= new IntentTransition<float>(
            rig.Depth,
            () => rig.Depth,
            level => Present(rig, level),
            Mathf.LerpUnclamped,
            rig.RigRoot);
}
