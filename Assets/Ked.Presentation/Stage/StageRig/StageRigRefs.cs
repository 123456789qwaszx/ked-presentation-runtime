using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 무대 하나의 노드 참조. 빌더가 만들고 보장한다 — null 검사하지 않는다.
/// 층은 없다(2026-12-02 — docs/PLAN_slot-depth.md): 리그는 리그 공간의 Mount 아래에 바로 서고,
/// 깊이에 따른 카메라 반응은 샷이 리그 루트에 쓴다. 이 무대에서 샷이 쓰는 노드는 카메라 리그의 것이다: IsShotOwned.
///
/// 본 무대 = 마스크 + 카메라 리그 + 리그 공간. 덮는 화면 · 촬영소 = 마스크 + 리그 공간 — 카메라가 없다
/// (docs/PLAN_overlay-screens.md D4: 샷은 본 무대만 움직인다. 덮는 화면 안의 클로즈업은 리그의 자리 · 크기로 한다).
/// </summary>
public sealed class StageRigRefs
{
    public string StageKey { get; }

    /// <summary>본 무대만 샷을 따른다. 덮는 화면에는 카메라가 없다.</summary>
    public StageRole Role => StageRoles.Of(StageKey);

    public RectTransform Root { get; }
    public RectTransform MaskRoot { get; internal set; }
    public RectTransform MaskEdgeRoot { get; internal set; }
    public StageMaskSlot Mask { get; internal set; }

    /// <summary>본 무대의 카메라 리그 — 마스크 아래에 선다. 덮는 화면 · 촬영소는 null이다.</summary>
    public CameraRigRefs Camera { get; internal set; }

    /// <summary>리그가 서는 곳 — 본 무대는 카메라 리그의 가장 안쪽, 덮는 화면은 마스크 바로 아래의 Mount. 형제 순서가 그리는 차례다(깊이 순 — RigDrawOrder).</summary>
    public RectTransform RigMount => Space.Mount;

    /// <summary>이 무대의 리그 공간(Root · RigMount) — 리그는 무대가 아니라 이것을 안다. 빌더가 카메라를 세운 뒤에 묶는다.</summary>
    public RigSpaceRefs Space { get; internal set; }

    public StageRigRefs(string stageKey, RectTransform root)
    {
        StageKey = stageKey;
        Root = root;
    }

    /// <summary>샷이 쓰는 이 무대의 노드인가 — 카메라 리그의 노드. 중립값 조회(IStageViewNeutral)의 근거다(중립은 항등).</summary>
    public bool IsShotOwned(RectTransform rect) => Camera != null && Camera.Owns(rect);
}
