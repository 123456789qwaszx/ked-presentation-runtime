using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 등가성 하네스의 캡처 절반 — 살아 있는 무대에서 StageState를 읽어낸다.
///
/// 새로 발명한 것이 없다: 노드 상태 캡처는 Ledger 어댑터의 라이브 캡처와 같은 필드 읽기다.
///
/// **노드 열거는 이름 파싱이 아니라 타입 접근(GetRect)이다.** 실제 오브젝트 이름에는
/// role prefix가 붙지만 GetRect는 필드로 가져오므로, 이름과 무관하게 스키마 id로 키가 잡힌다.
/// 키 규약은 리듀서와 동일: "{slotKey}/{스키마 id}", 리그 루트는 "{slotKey}/__root".
///
/// 아무것도 쓰지 않는다 — 읽기 전용이다.
/// </summary>
public static class StageStateCapture
{
    public static StageState Capture(
        CharacterRigRegistry characterRigs,
        PresentationShotResponseSystem shotSystem,
        Vec2 baseResolution)
    {
        if (characterRigs == null)
            throw new ArgumentNullException(nameof(characterRigs));

        StageState state = new(new RectSpace(baseResolution, Vec2.Half));

        List<KeyValuePair<string, CharacterRigRefs>> rigs = new();
        characterRigs.CollectAliveRigEntries(rigs);

        foreach (KeyValuePair<string, CharacterRigRefs> pair in rigs)
        {
            // 폴드 밖 리그(컷인 판 · 팝업 그림)는 코어가 접지 않는다 — 비교할 짝이 없다.
            if (characterRigs.IsOutsideFold(pair.Key))
                continue;

            CaptureRig(state, pair.Key, pair.Value);
        }

        // 샷 축은 "저작된 의도"를 그대로 읽는다 — 카메라 트랜스폼이 아니라.
        if (shotSystem != null)
            state.Shot = shotSystem.Intent.ToCore();

        return state;
    }

    /// <summary>
    /// 샷이 무대에 쓴 것 — 무대마다 카메라 리그의 노드 값, 그 무대에 리그가 선 깊이마다 무대 루트에서 본 중심 · 전체 배율 · 기울기.
    /// 런타임이 값을 카메라와 리그 루트에 어떻게 나눠 썼는지 보지 않는다. 보이는 결과만 읽는다.
    /// 깊이가 같은 리그는 반응도 같으므로 깊이마다 하나만 적는다(LayerEntry의 Depth는 리그의 깊이 — level 눈금이다).
    /// </summary>
    public static StageViewSnapshot CaptureStageView(StageRigRegistry stages, CharacterRigRegistry characterRigs)
    {
        StageViewSnapshot snapshot = new();

        List<CharacterRigRefs> rigs = new();
        characterRigs?.CollectAliveRigs(rigs);

        HashSet<float> capturedDepths = new();

        foreach (StageRigRefs stage in stages.All)
        {
            CameraRigRefs camera = stage.Camera;

            // 카메라는 본 무대에만 있다 — 덮는 화면은 리그의 모습(아래)만 적는다.
            if (camera != null)
            snapshot.Cameras.Add(new StageViewSnapshot.CameraEntry(
                stage.StageKey,
                new CameraPose(
                    camera.Pan.anchoredPosition.ToCore(),
                    camera.Zoom.localScale.x,
                    camera.Roll.localEulerAngles.z,
                    camera.Dolly.localScale.x,
                    camera.Track.anchoredPosition.ToCore()),
                camera.Shake.anchoredPosition.ToCore(),
                camera.Shake.localEulerAngles.z));

            capturedDepths.Clear();

            foreach (CharacterRigRefs rig in rigs)
            {
                if (rig.Space != stage.Space || !capturedDepths.Add(rig.Depth))
                    continue;

                RectTransform root = rig.RigRoot;

                Vector3 center = stage.Root.InverseTransformPoint(root.TransformPoint(Vector3.zero));
                Vector3 right = stage.Root.InverseTransformVector(root.TransformVector(Vector3.right));
                Vector3 up = stage.Root.InverseTransformVector(root.TransformVector(Vector3.up));

                // 배율은 축 벡터의 길이로 읽는다 — 화면이 기울어 있어도 같은 크기가 나온다. 기울기는 오른쪽 축의 방향이다.
                snapshot.Layers.Add(new StageViewSnapshot.LayerEntry(
                    stage.StageKey,
                    rig.Depth,
                    new Vec2(center.x, center.y),
                    new Vec2(((Vector2)right).magnitude, ((Vector2)up).magnitude),
                    Mathf.Atan2(right.y, right.x) * Mathf.Rad2Deg));
            }
        }

        return snapshot;
    }

    private static void CaptureRig(StageState state, string slotKey, CharacterRigRefs refs)
    {
        state.RegisterSlot(slotKey);

        string rootKey = StageState.NodeKeyOf(slotKey, RigSchemaLoader.RootKey);
        state.Nodes.Add(rootKey, null, CaptureRigRootNeutral(refs.RigRoot));
        CaptureAlpha(state, rootKey, refs.RigRoot);

        // 스키마 선언 순서(부모 먼저)를 그대로 탄다 — 트리 Add의 부모 선행 조건과 맞는다.
        foreach (CharacterRigSchema.NodeDef def in CharacterRigSchema.Nodes)
        {
            if (!TryToNode(def.Id, out CharacterRigNode node))
                continue;

            RectTransform rect = refs.GetRect(node);

            string key = StageState.NodeKeyOf(slotKey, def.Id.ToString());

            string parentKey = def.Parent.HasValue
                ? StageState.NodeKeyOf(slotKey, def.Parent.Value.ToString())
                : rootKey;

            state.Nodes.Add(key, parentKey, CaptureNode(rect));
            CaptureAlpha(state, key, rect);
        }
    }

    // 리그 루트의 위치 · 배율은 샷이 쓰는 값이다(깊이만큼의 카메라 반응) — 폴드의 노드 트리는 그것을 접지 않는다.
    // 그래서 중립(항등)으로 적고, 샷이 쓴 값은 무대 뷰(CaptureStageView)에서 따로 견준다.
    private static RectNodeState CaptureRigRootNeutral(RectTransform rect)
    {
        return new RectNodeState(
            anchoredPosition: Vec2.Zero,
            anchorMin: rect.anchorMin.ToCore(),
            anchorMax: rect.anchorMax.ToCore(),
            pivot: rect.pivot.ToCore(),
            sizeDelta: rect.sizeDelta.ToCore(),
            localScale: Vector3.one.ToCore(),
            localEulerAngles: rect.localEulerAngles.ToCore());
    }

    private static RectNodeState CaptureNode(RectTransform rect)
    {
        return new RectNodeState(
            anchoredPosition: rect.anchoredPosition.ToCore(),
            anchorMin: rect.anchorMin.ToCore(),
            anchorMax: rect.anchorMax.ToCore(),
            pivot: rect.pivot.ToCore(),
            sizeDelta: rect.sizeDelta.ToCore(),
            localScale: rect.localScale.ToCore(),
            localEulerAngles: rect.localEulerAngles.ToCore());
    }

    private static void CaptureAlpha(StageState state, string key, RectTransform rect)
    {
        // CanvasGroup이 없는 노드는 기록하지 않는다 — 상태의 기본값(1)이 곧 답이다.
        if (rect.TryGetComponent(out CanvasGroup group))
            state.SetAlpha(key, group.alpha);
    }

    private static bool TryToNode(CharacterRigSchema.Refs id, out CharacterRigNode node)
    {
        // 두 enum은 이름이 1:1이다 (CharacterRigNode가 RigRoot 하나를 더 가질 뿐).
        return Enum.TryParse(id.ToString(), out node);
    }
}