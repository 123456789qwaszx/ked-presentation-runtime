using Ked.Presentation.Core;
using UnityEngine;

// 슬롯의 깊이 — 슬롯마다 숫자 하나(level 눈금, 코어 DepthLevelLabels)이고, 화면은 이 시스템이 그 숫자에서 푼다
// (docs/PLAN_slot-depth.md). 샷과 같은 꼴이다: 커맨드는 다음 깊이를 넘기기만 하고, 전환은 여기가 소유한다.
//
// 깊이에서 풀리는 것:
//   · 크기 · Y     level 커브(CharacterDepthTuningSO) → 초상의 DepthOffset · DepthScale. 인물만 — 배경 · 판 · 그림은 끈다
//   · 카메라 반응   샷 시스템이 리그 루트에 쓴다 — 깊이가 바뀔 때마다 그 리그를 다시 쓰게 한다
//   · 그리는 차례   깊이 순(RigDrawOrder) — 깊이가 바뀔 때마다 그 무대를 다시 맞춘다
//
// 전환은 슬롯마다 하나이고 리그가 든다(CharacterRigRefs.DepthTransition) — 리그가 부서지면 함께 사라진다.
// 전환은 깊이 숫자를 보간하고, 숫자가 바뀔 때마다 커브에서 크기 · Y를 다시 푼다. 그래서 가는 길도 커브를 따른다.
public sealed class SlotDepthSystem
{
    private readonly CharacterDepthTuningSO _tuning;
    private readonly PresentationShotResponseSystem _shot;
    private readonly RigDrawOrder _drawOrder;

    public SlotDepthSystem(CharacterDepthTuningSO tuning, PresentationShotResponseSystem shot, RigDrawOrder drawOrder)
    {
        _tuning = tuning;
        _shot = shot;
        _drawOrder = drawOrder;
    }

    /// <summary>저작된 깊이 — 전환이 끝나면 닿는 값. 화면에 보이는 값은 rig.Depth다.</summary>
    public float IntentOf(CharacterRigRefs rig)
        => rig.DepthTransition != null ? rig.DepthTransition.Intent : rig.Depth;

    public bool IsTransitioning(CharacterRigRefs rig)
        => rig.DepthTransition != null && rig.DepthTransition.IsTransitioning;

    /// <summary>깊이를 level로 다시 조준한다 — 지금 보이는 깊이에서 출발한다. duration이 0 이하면 바로 맞춘다.</summary>
    public void Follow(CharacterRigRefs rig, float level, float duration, EaseKind ease)
    {
        Claim(rig, level);
        TransitionOf(rig).Follow(level, duration, ease);
    }

    // 압축(빨리 넘기기 · 시크) — 깊이를 바로 맞춘다.
    public void Snap(CharacterRigRefs rig, float level)
    {
        Claim(rig, level);
        TransitionOf(rig).Snap(level);
    }

    // 스텝 경계 — 남은 전환을 배율만큼 빠르게 끝까지 돌린다.
    public void Accelerate(CharacterRigRefs rig, float speedUp)
        => rig.DepthTransition?.Accelerate(speedUp);

    // 크기 노드를 잡는다 — 앞 size의 트윈을 끝값으로 확정하고, 끝나면 닿을 값을 장부에 올린다
    // (전환이 도는 중에 자리를 재는 쪽이 끝값을 보게). 끝값은 Present가 닿았을 때 장부에서 내린다.
    private void Claim(CharacterRigRefs rig, float level)
    {
        if (!rig.DepthDrivesSize)
            return;

        RectTransform offset = rig.CharacterPortrait_DepthOffset;
        RectTransform scale = rig.CharacterPortrait_DepthScale;

        CommandTweens.Complete(offset);
        CommandTweens.Complete(scale);

        CharacterDepthPresetValue end = _tuning.ResolveLevel(level);

        rig.PlacementTargets.Publish(offset, NodeTarget.AnchoredPosition(offset.name, end.depthY.ToCore()));
        rig.PlacementTargets.Publish(scale, NodeTarget.LocalScaleXY(scale.name, new Vec2(end.depthScale, end.depthScale)));
    }

    // 깊이 숫자 하나 → 화면. 전환이 숫자를 옮길 때마다, 그리고 닿았을 때 한 번 더 불린다.
    private void Present(CharacterRigRefs rig, float level)
    {
        rig.Depth = level;

        // 카메라 반응은 깊이의 함수다 — 깊이가 바뀌었으니 이 리그를 지금 샷으로 다시 쓴다.
        _shot.ApplyResponseTo(rig);

        // 그리는 차례도 깊이의 함수다 — 다른 리그와 엇갈렸으면 그 순간 뒤집는다.
        _drawOrder.Apply(rig.Space);

        if (!rig.DepthDrivesSize)
            return;

        CharacterDepthPresetValue value = _tuning.ResolveLevel(level);

        rig.CharacterPortrait_DepthOffset.anchoredPosition = value.depthY;
        rig.CharacterPortrait_DepthScale.localScale = new Vector3(value.depthScale, value.depthScale, 1f);

        // 닿았다(전환이 끝났거나 바로 맞췄다) — 노드의 값이 곧 끝값이라 장부의 예약을 내린다.
        if (!rig.DepthTransition.IsTransitioning)
        {
            rig.PlacementTargets.Clear(rig.CharacterPortrait_DepthOffset);
            rig.PlacementTargets.Clear(rig.CharacterPortrait_DepthScale);
        }
    }

    // 전환의 대상은 리그 루트다 — 리그가 부서지면 트윈도 함께 내려간다.
    private IntentTransition<float> TransitionOf(CharacterRigRefs rig)
        => rig.DepthTransition ??= new IntentTransition<float>(
            rig.Depth,
            () => rig.Depth,
            level => Present(rig, level),
            Mathf.LerpUnclamped,
            rig.RigRoot);
}
