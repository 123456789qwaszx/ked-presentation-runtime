using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>
/// 무대 리그를 스키마대로 세우고, 있는 것은 검증·복구한다. CharacterRigBuilder와 같은 규율이다.
/// 씬에 무대가 남아 있어도 된다 — 이름·부모·컴포넌트·항등이 하나라도 어긋나면 부수고 다시 세운다.
/// 파괴 전에 SetParent(null)로 떼는 줄은 장식이 아니다 — 같은 프레임의 FindByName이 삭제 예정 노드를 다시 잡는다(b470fc88).
/// </summary>
public sealed class StageRigBuilder
{
    private readonly CameraRigBuilder _camera = new();

    /// <summary>mount 아래에 무대 하나를 세운다. 리그가 설 자리(카메라 리그의 가장 안쪽)는 빈 채로 선다.</summary>
    public StageRigRefs Build(RectTransform mount, string stageKey)
    {
        string rootName = StageRigSchema.NodeName(stageKey, StageRigSchema.Refs.Stage_Root);

        RectTransform root = FindByName(mount, rootName) as RectTransform;

        if (root == null)
        {
            GameObject go = new(rootName, typeof(RectTransform));
            root = (RectTransform)go.transform;
            root.SetParent(mount, false);
            StretchFull(root);
        }

        return BindRefsFromRoot(root, stageKey);
    }

    /// <summary>있는 루트에서 참조를 묶는다. 계층이 스키마와 다르면 자식을 전부 부수고 다시 세운다.</summary>
    public StageRigRefs BindRefsFromRoot(RectTransform root, string stageKey)
    {
        Dictionary<StageRigSchema.Refs, RectTransform> map = CollectRefMap(root, stageKey);

        // 빈 루트는 새로 세울 자리다 — 검증할 것이 없다. 무언가 있는데 스키마와 다르면 부수고 다시 세운다.
        if (root.childCount > 0 && !IsValidGraph(root, stageKey, map))
        {
            Debug.LogWarning(
                $"[StageRigBuilder] 무대 계층이 스키마와 다르다. StageRigSchema로 다시 세운다. stage='{stageKey}', root='{root.name}'.",
                root);

            for (int i = root.childCount - 1; i >= 0; i--)
            {
                Transform child = root.GetChild(i);
                child.SetParent(null, false);

                if (Application.isPlaying)
                    Object.Destroy(child.gameObject);
                else
                    Object.DestroyImmediate(child.gameObject);
            }

            map = CollectRefMap(root, stageKey);
        }

        EnsureGraph(root, stageKey, map);

        StageRigRefs refs = new(stageKey, root)
        {
            MaskRoot = map[StageRigSchema.Refs.Mask_Root],
            MaskEdgeRoot = map[StageRigSchema.Refs.MaskEdge_Root],
        };

        refs.Mask = EnsureMask(refs.MaskRoot, refs.MaskEdgeRoot);

        // 카메라는 본 무대에만 선다. 덮는 화면 · 촬영소는 마스크 바로 아래에 리그가 설 자리(Mount)만 둔다.
        RectTransform rigMount;

        if (HasCamera(stageKey))
        {
            refs.Camera = _camera.Build(refs.MaskRoot, stageKey);
            rigMount = refs.Camera.Mount;
        }
        else
        {
            rigMount = EnsureRect(refs.MaskRoot, MountName(stageKey));
        }

        refs.Space = new RigSpaceRefs(stageKey, root, rigMount);

        return refs;
    }

    private static bool HasCamera(string stageKey) => Ked.Presentation.Core.StageRoles.Of(stageKey) == Ked.Presentation.Core.StageRole.Main;

    /// <summary>카메라가 없는 무대(덮는 화면 · 촬영소)에서 리그가 서는 노드의 이름.</summary>
    public static string MountName(string stageKey) => $"{stageKey}_Mount";

    // ── 검증 ─────────────────────────────────────────────────────────

    private bool IsValidGraph(RectTransform root, string stageKey, Dictionary<StageRigSchema.Refs, RectTransform> map)
    {
        foreach (StageRigSchema.NodeDef node in StageRigSchema.Nodes)
        {
            if (!map.TryGetValue(node.Id, out RectTransform rect))
                return false;

            Transform expectedParent = node.Parent.HasValue
                ? (map.TryGetValue(node.Parent.Value, out RectTransform parentRect) ? parentRect : null)
                : root.parent;

            if (expectedParent == null || rect.parent != expectedParent)
                return false;

            if (node.Id != StageRigSchema.Refs.Stage_Root && !IsIdentityStretch(rect))
                return false;
        }

        // 자식 집합도 스키마 그대로여야 한다 — 엉뚱한 자리에 선 노드(옮겨진 층, 남은 옛 노드)는 어긋남이다.
        if (!ChildrenAreExactly(root, map[StageRigSchema.Refs.Mask_Root], map[StageRigSchema.Refs.MaskEdge_Root]))
            return false;

        // 마스크 아래는 하나다 — 본 무대는 카메라 리그(사슬이 스키마 그대로인지는 카메라 리그 빌더가 본다), 그 밖은 Mount.
        RectTransform mount;

        if (HasCamera(stageKey))
        {
            if (!_camera.IsValid(map[StageRigSchema.Refs.Mask_Root], stageKey, out mount))
                return false;
        }
        else
        {
            RectTransform maskNode = map[StageRigSchema.Refs.Mask_Root];
            mount = FindDirectChild(maskNode, MountName(stageKey));

            // 마스크 아래에는 Mount 하나와, 컷인을 연 화면이면 판 그림 노드가 있다(StageCutInSlot.SetPanel).
            int expected = maskNode.Find(StageCutInSlot.PanelNodeName(stageKey)) != null ? 2 : 1;

            if (mount == null || maskNode.childCount != expected || !IsIdentityStretch(mount))
                return false;
        }

        if (map[StageRigSchema.Refs.MaskEdge_Root].childCount != 0)
            return false;

        RectTransform maskRoot = map[StageRigSchema.Refs.Mask_Root];

        if (!maskRoot.TryGetComponent(out StageMaskGraphic _) || !maskRoot.TryGetComponent(out Mask _) || !maskRoot.TryGetComponent(out StageMaskSlot _))
            return false;

        if (!map[StageRigSchema.Refs.MaskEdge_Root].TryGetComponent(out StageMaskEdgeGraphic _))
            return false;

        // 리그가 설 자리(Mount)는 비어 있어야 한다 — 리그는 재생 중에 선다. 무언가 남아 있으면(옛 층 노드 · 남은 리그) 어긋남이다.
        if (mount.childCount != 0)
            return false;

        return true;
    }

    private static bool ChildrenAreExactly(Transform parent, params Transform[] expected)
    {
        if (parent.childCount != expected.Length)
            return false;

        for (int i = 0; i < expected.Length; i++)
        {
            bool found = false;

            for (int c = 0; c < parent.childCount; c++)
            {
                if (parent.GetChild(c) == expected[i])
                {
                    found = true;
                    break;
                }
            }

            if (!found)
                return false;
        }

        return true;
    }

    private static bool IsIdentityStretch(RectTransform rect)
        => rect.anchorMin == Vector2.zero
           && rect.anchorMax == Vector2.one
           && rect.pivot == new Vector2(0.5f, 0.5f)
           && rect.anchoredPosition == Vector2.zero
           && rect.sizeDelta == Vector2.zero
           && rect.localScale == Vector3.one
           && rect.localEulerAngles == Vector3.zero;

    // ── 생성 ─────────────────────────────────────────────────────────

    private static void EnsureGraph(RectTransform root, string stageKey, Dictionary<StageRigSchema.Refs, RectTransform> map)
    {
        foreach (StageRigSchema.NodeDef node in StageRigSchema.Nodes)
        {
            if (node.Id == StageRigSchema.Refs.Stage_Root)
            {
                map[node.Id] = root;
                continue;
            }

            RectTransform parent = map[node.Parent.Value];
            map[node.Id] = EnsureRect(parent, StageRigSchema.NodeName(stageKey, node.Id));
        }
    }

    // 마스크 컴포넌트는 코드 기본값으로 선다 — 씬 값이 세 무대 모두 기본값과 같았다(2026-11-05 확인).
    private static StageMaskSlot EnsureMask(RectTransform maskRoot, RectTransform edgeRoot)
    {
        if (!maskRoot.TryGetComponent(out StageMaskGraphic graphic))
        {
            graphic = maskRoot.gameObject.AddComponent<StageMaskGraphic>();
            graphic.raycastTarget = false;
        }

        if (!maskRoot.TryGetComponent(out Mask mask))
        {
            mask = maskRoot.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
        }

        if (!edgeRoot.TryGetComponent(out StageMaskEdgeGraphic edge))
        {
            edge = edgeRoot.gameObject.AddComponent<StageMaskEdgeGraphic>();
            edge.raycastTarget = false;
        }

        // Mask를 그림이 있는 상태로 한 번 다시 켠다 — 장식이 아니다.
        // StageMaskGraphic의 [RequireComponent(typeof(Mask))] 때문에 AddComponent<StageMaskGraphic>은 Mask를 먼저 붙인다.
        // 그 순간 Mask.OnEnable은 그림을 못 찾아 canvasRenderer.hasPopInstruction(아래를 다 그린 뒤 스텐실을 0으로 되돌리는 단계)을
        // 켜지 않고, 그림이 붙은 뒤에는 OnEnable이 다시 오지 않는다. 그러면 마스크는 스텐실에 1을 쓰기만 하고 지우지 않아,
        // 먼저 그린 무대(화면 전체 크기)가 남긴 1 위에서 뒤에 그리는 무대의 인물이 마스크 모양과 상관없이 어디서나 통과한다 —
        // 컷인 판 아래로 인물 몸이 통째로 보이던 원인이다. 무대 마스크를 한 번 끄고 켜는 명령(stage_mask_reset)을 지나면
        // 그 뒤로는 맞았던 까닭도 이것이다(ked-vn-workspace에서 찾아 소유자가 Unity 화면으로 확인, 2026-11-14).
        // 비활성 계층에 세운 무대는 켜질 때 OnEnable이 그림과 함께 오므로 껐다 켜지 않아도 맞다.
        if (mask.isActiveAndEnabled)
        {
            mask.enabled = false;
            mask.enabled = true;
        }

        if (!maskRoot.TryGetComponent(out StageMaskSlot slot))
            slot = maskRoot.gameObject.AddComponent<StageMaskSlot>();

        slot.BindFromBuilder(graphic, mask, edge);

        return slot;
    }

    private static RectTransform EnsureRect(RectTransform parent, string name)
    {
        RectTransform existing = FindDirectChild(parent, name);

        if (existing != null)
            return existing;

        GameObject go = new(name, typeof(RectTransform));
        RectTransform rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        StretchFull(rt);

        return rt;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = Vector2.zero;
        rt.localScale = Vector3.one;
        rt.localEulerAngles = Vector3.zero;
    }

    // ── 조회 ─────────────────────────────────────────────────────────

    private static Dictionary<StageRigSchema.Refs, RectTransform> CollectRefMap(RectTransform root, string stageKey)
    {
        Dictionary<StageRigSchema.Refs, RectTransform> map = new();

        foreach (StageRigSchema.Refs id in Enum.GetValues(typeof(StageRigSchema.Refs)))
        {
            RectTransform t = FindByName(root, StageRigSchema.NodeName(stageKey, id)) as RectTransform;

            if (t != null)
                map[id] = t;
        }

        return map;
    }

    private static RectTransform FindDirectChild(Transform parent, string name)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);

            if (child.name == name)
                return (RectTransform)child;
        }

        return null;
    }

    private static Transform FindByName(Transform root, string name)
    {
        if (root.name == name)
            return root;

        for (int i = 0; i < root.childCount; i++)
        {
            Transform found = FindByName(root.GetChild(i), name);

            if (found != null)
                return found;
        }

        return null;
    }
}
