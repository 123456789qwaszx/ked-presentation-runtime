using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

public sealed class CharacterRigRegistry
{
    private readonly Dictionary<string, CharacterRigRefs> _rigs = new(StringComparer.Ordinal);

    // 폴드 밖 리그 — 코어가 접지 않는다(컷인 판 · 팝업 그림). 하네스의 캡처가 건너뛴다(docs/PLAN_stage-visibility.md §3.5).
    private readonly HashSet<string> _outsideFold = new(StringComparer.Ordinal);

    /// <summary>
    /// 같은 키로 다시 등록하면 옛 리그를 부수고 새 리그로 바꾼다 — 재선언(`slot`·`bg_spawn`)의 의미다(그림만 바꾸는 것은 `bg_sprite`).
    /// 코어 StageReducer.SpawnSlot도 같은 규칙으로 접는다(노드·α가 스키마로, 배역은 남는다).
    /// outsideFold는 다시 등록할 때마다 새로 정한다.
    /// </summary>
    public void Register(string rigKey, CharacterRigRefs rigRefs, bool outsideFold = false)
    {
        if (_rigs.TryGetValue(rigKey, out CharacterRigRefs existingRig))
            DestroyRig(existingRig);

        _rigs[rigKey] = rigRefs;

        if (outsideFold)
            _outsideFold.Add(rigKey);
        else
            _outsideFold.Remove(rigKey);
    }

    /// <summary>폴드 밖으로 세운 리그인가 — 등가성 하네스의 캡처가 건너뛴다.</summary>
    public bool IsOutsideFold(string rigKey) => rigKey != null && _outsideFold.Contains(rigKey);

    public bool TryGetRig(string rigKey, out CharacterRigRefs rigRefs)
    {
        if (!_rigs.TryGetValue(rigKey, out rigRefs))
            return false;

        if (rigRefs?.RigRoot == null)
        {
            rigRefs = null;
            return false;
        }

        return true;
    }

    /// <summary>그 리그 공간에 선 리그를 모두 부수고 장부에서 뺀다 — 덮는 화면이 닫힐 때. 뺀 수를 돌려준다.</summary>
    public int RemoveIn(RigSpaceRefs space)
    {
        if (space == null)
            return 0;

        List<string> doomed = new();

        foreach (KeyValuePair<string, CharacterRigRefs> pair in _rigs)
        {
            if (pair.Value != null && pair.Value.Space == space)
                doomed.Add(pair.Key);
        }

        for (int i = 0; i < doomed.Count; i++)
        {
            DestroyRig(_rigs[doomed[i]]);
            _rigs.Remove(doomed[i]);
            _outsideFold.Remove(doomed[i]);
        }

        return doomed.Count;
    }

    public void Clear()
    {
        foreach (CharacterRigRefs rigRefs in _rigs.Values)
            DestroyRig(rigRefs);

        _rigs.Clear();
        _outsideFold.Clear();
    }
    
    public bool TryPeekRig(string rigKey, out CharacterRigRefs rigRefs)
    {
        if (!_rigs.TryGetValue(rigKey, out rigRefs))
            return false;

        return true;
    }
    
    public void CollectAliveRigs(List<CharacterRigRefs> results)
    {
        if (results == null)
            return;

        foreach (CharacterRigRefs rigRefs in _rigs.Values)
        {
            if (rigRefs == null)
                continue;

            if (rigRefs.RigRoot == null)
                continue;

            results.Add(rigRefs);
        }
    }

    /// <summary>
    /// 키와 함께 살아 있는 리그를 모은다 — 등가성 하네스의 캡처용.
    /// 슬롯 키가 코어 노드 키의 prefix가 되므로 키가 같이 나와야 한다.
    /// </summary>
    public void CollectAliveRigEntries(List<KeyValuePair<string, CharacterRigRefs>> results)
    {
        if (results == null)
            return;

        foreach (KeyValuePair<string, CharacterRigRefs> pair in _rigs)
        {
            if (pair.Value == null || pair.Value.RigRoot == null)
                continue;

            results.Add(pair);
        }
    }

    private static void DestroyRig(CharacterRigRefs rigRefs)
    {
        if (rigRefs == null)
            return;

        // runtime material 명시적 회수. RigRoot가 이미 파괴됐어도 material 누수를 막기 위해 먼저 처리.
        rigRefs.VisualEffect?.Dispose();
        rigRefs.VisualEffect = null;

        if (rigRefs.RigRoot == null)
            return;

        KillTweenOnHierarchy(rigRefs.RigRoot);
        Object.Destroy(rigRefs.RigRoot.gameObject);
    }

    private static void KillTweenOnHierarchy(Transform root)
    {
        if (root == null)
            return;

        RectTransform[] rects = root.GetComponentsInChildren<RectTransform>(true);
        for (int i = 0; i < rects.Length; i++)
        {
            if (rects[i] != null)
                CommandTweens.Stop(rects[i]);
        }

        CanvasGroup[] canvasGroups = root.GetComponentsInChildren<CanvasGroup>(true);
        for (int i = 0; i < canvasGroups.Length; i++)
        {
            if (canvasGroups[i] != null)
                CommandTweens.Stop(canvasGroups[i]);
        }

        Graphic[] graphics = root.GetComponentsInChildren<Graphic>(true);
        for (int i = 0; i < graphics.Length; i++)
        {
            if (graphics[i] != null)
                CommandTweens.Stop(graphics[i]);
        }

        CommandTweens.Stop(root);
        CommandTweens.Stop(root.gameObject);
    }
}