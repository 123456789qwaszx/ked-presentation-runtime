using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

// 리그 노드의 트윈 끝값을 적어 두는 장부의 유니티 쪽 창구 — 참조를 논리 키로 바꿔 코어 장부에 싣는다.
// 끝값을 읽어 재던 정착 측정은 걷었다(2026-12-12).
public sealed class CharacterPlacementTargetLedger : ICommitRelease
{
    private readonly PlacementTargetLedger _core = new();

    // RectTransform 참조 -> 리그 내 논리 키
    // 노드 이름의 유일성은 스키마가 보장함.
    private readonly Dictionary<RectTransform, string> _keyByRect = new();

    /// <summary>
    /// 노드의 목표 상태를 장부에 예약.
    /// </summary>
    public void Publish(RectTransform node, in NodeTarget target)
    {
        _core.Publish(target.WithNodeKey(KeyOf(node)));
    }

    public void Clear(RectTransform node)
    {
        if (_keyByRect.TryGetValue(node, out string key))
            _core.Clear(key);
    }

    /// <summary>
    /// ClaimTweenCommandBase의 목표 상태를 예약하고, Commit 시 해제하도록 등록.
    /// </summary>
    public void Reserve(RectTransform node, in NodeTarget target, CommitReleases releases)
    {
        Publish(node, target);
        releases.Add(this, node);
    }

    void ICommitRelease.Release(Object target) => Clear((RectTransform)target);

    /// <summary>
    /// 참조 → 논리 키. 이름이 키다. 같은 이름의 다른 참조가 들어오면 스키마의 이름 계약이 깨진 것이라 예외다 —
    /// 종전엔 접미사를 붙여 넘겼는데, 도달 불가 상태를 방어하면 깨졌을 때 조용히 지나간다.
    /// </summary>
    private string KeyOf(RectTransform rect)
    {
        if (_keyByRect.TryGetValue(rect, out string existing))
            return existing;

        string key = rect.name;

        foreach (KeyValuePair<RectTransform, string> pair in _keyByRect)
        {
            if (pair.Value == key && pair.Key != rect)
            {
                throw new System.InvalidOperationException(
                    $"[CharacterPlacementTargetLedger] 한 리그 안에 이름이 겹치는 노드가 있다: '{key}'. " +
                    "리그 노드 이름은 스키마가 유일하게 정한다.");
            }
        }

        _keyByRect[rect] = key;

        return key;
    }
}