using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 무대 하나의 노드 참조. 빌더가 만들고 보장한다 — null 검사하지 않는다.
/// 층은 없다(2026-12-02 — docs/PLAN_slot-depth.md): 리그는 카메라 리그의 가장 안쪽(RigMount) 아래에 바로 서고,
/// 깊이에 따른 카메라 반응은 샷이 리그 루트에 쓴다. 이 무대에서 샷이 쓰는 노드는 카메라 리그의 것이다: IsShotOwned.
/// </summary>
public sealed class StageRigRefs
{
    public string StageKey { get; }

    /// <summary>본 무대만 샷을 따른다. 덮는 무대의 카메라는 빌더가 세운 항등 그대로다.</summary>
    public StageRole Role => StageRoles.Of(StageKey);

    public RectTransform Root { get; }
    public RectTransform MaskRoot { get; internal set; }
    public RectTransform MaskEdgeRoot { get; internal set; }
    public StageMaskSlot Mask { get; internal set; }

    /// <summary>이 무대의 카메라 리그 — 마스크 아래에 선다.</summary>
    public CameraRigRefs Camera { get; internal set; }

    /// <summary>리그가 서는 곳 — 카메라 리그의 가장 안쪽. 형제 순서가 그리는 차례다(깊이 순 — RigDrawOrder).</summary>
    public RectTransform RigMount => Camera.Mount;

    /// <summary>이 무대의 리그 공간(Root · RigMount) — 리그는 무대가 아니라 이것을 안다. 빌더가 카메라를 세운 뒤에 묶는다.</summary>
    public RigSpaceRefs Space { get; internal set; }

    public StageRigRefs(string stageKey, RectTransform root)
    {
        StageKey = stageKey;
        Root = root;
    }

    /// <summary>샷이 쓰는 이 무대의 노드인가 — 카메라 리그의 노드. 중립값 조회(IStageViewNeutral)의 근거다(중립은 항등).</summary>
    public bool IsShotOwned(RectTransform rect) => Camera.Owns(rect);
}
