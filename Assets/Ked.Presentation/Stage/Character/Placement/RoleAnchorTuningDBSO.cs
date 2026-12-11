using System;
using System.Collections.Generic;
using UnityEngine;

// 인물마다의 배율 · 서는 자리 — 앵커 커맨드(SetAnchorCommandCharR)가 읽는다. 표에 없는 인물은 기본값(자리 0 · 배율 1)이다.
// 값은 프로젝트의 assets/portraits/<인물>/character.json에 있다 — 플레이어가 켤 때 이 그릇을 지어 채운다(ProjectCharacters).
[CreateAssetMenu(menuName = "CPS/CharRig/Tuning/Role Anchor Tuning DB", fileName = "RoleAnchorTuningDB")]
public sealed class RoleAnchorTuningDBSO : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [Tooltip("캐릭터 키(예: seina). 대소문자는 가리지 않는다. 변형은 키에 들어가지 않는다 — 캐릭터마다 항목 하나.")]
        public string key;
        
        [Header("Anchor Offsets")]
        public Vector2 offset;

        [Tooltip("프리셋별 캐릭터 추가 배율")]
        public float visualScale = 1f;
    }

    public List<Entry> entries = new();

    private Dictionary<string, Entry> _map;

    /// <summary>표를 통째로 바꾼다 — 인물의 설정을 읽을 때마다(ProjectCharacters.Fill).</summary>
    public void UseEntries(List<Entry> source)
    {
        entries = source ?? new List<Entry>();
        _map = null;
    }

    public bool TryGet(string key, out Entry entry)
    {
        if (_map == null)
            Build();

        if (string.IsNullOrWhiteSpace(key))
        {
            entry = null;
            return false;
        }

        return _map.TryGetValue(key.Trim(), out entry) && entry != null;
    }

    private void OnEnable() => _map = null;
    private void OnValidate() => _map = null;

    private void Build()
    {
        _map = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);

        for (int i = 0; i < entries.Count; i++)
        {
            Entry entry = entries[i];
            if (entry == null || string.IsNullOrWhiteSpace(entry.key))
                continue;

            string key = entry.key.Trim();

#if UNITY_EDITOR
            if (_map.TryGetValue(key, out Entry prev) && prev != null && !ReferenceEquals(prev, entry))
                Debug.LogWarning($"[RoleAnchorTuningDB] Duplicate key: '{key}'", this);
#endif

            _map[key] = entry;
        }
    }
}