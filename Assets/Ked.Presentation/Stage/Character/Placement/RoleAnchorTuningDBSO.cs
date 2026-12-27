using System;
using System.Collections.Generic;
using UnityEngine;

// 인물마다의 배율 · 서는 자리 — 앵커 커맨드(SetAnchorCommandCharR)가 읽는다. 표에 없는 인물은 기본값(자리 0 · 배율 1)이다.
// 값은 프로젝트의 assets/portraits/<인물>/character.json에 있다 — 플레이어가 켤 때 이 그릇을 지어 채운다(ProjectCharacters).
//
// 찾는 차례: 인물 + 옷 → 인물(옷 칸이 빈 항목) → 없다(부르는 쪽이 기본값을 쓴다) — 이모지의 자리 표(EmojiLocatorTuningDBSO)와 같은 꼴.
// 옷의 항목은 완성된 값이다 — 옷에 적지 않은 칸을 인물의 값으로 채우는 일은 ProjectCharacters가 항목을 지을 때 한다.
// 코어의 RoleAnchorTuningBodyDto.TryGet(리듀서가 읽는다)과 같은 답을 내야 한다 — 바꿀 때 함께 바꾼다.
[CreateAssetMenu(menuName = "CPS/CharRig/Tuning/Role Anchor Tuning DB", fileName = "RoleAnchorTuningDB")]
public sealed class RoleAnchorTuningDBSO : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        [Tooltip("캐릭터 키(예: seina). 대소문자는 가리지 않는다.")]
        public string key;

        [Tooltip("옷(변형) 키(예: b). 비우면 그 인물의 모든 옷에 쓰인다 — 옷을 적은 항목이 있으면 그 옷일 때는 그것이 이긴다.")]
        public string variant;

        [Header("Anchor Offsets")]
        public Vector2 offset;

        [Tooltip("프리셋별 캐릭터 추가 배율")]
        public float visualScale = 1f;
    }

    public List<Entry> entries = new();

    private sealed class CharacterEntries
    {
        public Entry Base;
        public readonly Dictionary<string, Entry> ByVariant = new(StringComparer.Ordinal);
    }

    private Dictionary<string, CharacterEntries> _map;

    /// <summary>표를 통째로 바꾼다 — 인물의 설정을 읽을 때마다(ProjectCharacters.Fill).</summary>
    public void UseEntries(List<Entry> source)
    {
        entries = source ?? new List<Entry>();
        _map = null;
    }

    /// <summary>
    /// 인물과 옷의 항목을 찾는다 — 옷 항목 → 인물 항목 순서다. 옷이 비면 기본 옷(a)으로 찾는다(그림을 고르는 규칙과 같다).
    /// 둘 다 없으면 false — 부르는 쪽이 기본값을 쓴다.
    /// </summary>
    public bool TryGet(string key, string variantKey, out Entry entry)
    {
        if (_map == null)
            Build();

        entry = null;

        string character = PresentationKeyNormalizer.NormalizeCharacterKey(key?.Trim());

        if (character.Length == 0 || !_map.TryGetValue(character, out CharacterEntries found))
            return false;

        string variant = PresentationKeyNormalizer.NormalizeVariantKey(variantKey?.Trim());

        if (variant.Length == 0)
            variant = PortraitResolver.DefaultVariant;

        if (found.ByVariant.TryGetValue(variant, out entry))
            return true;

        entry = found.Base;
        return entry != null;
    }

    private void OnEnable() => _map = null;
    private void OnValidate() => _map = null;

    // 키는 초상과 같은 정규화를 거친다(CastRegistry가 든 값과 같은 모양). 같은 키가 둘이면 나중 것이 이긴다.
    private void Build()
    {
        _map = new Dictionary<string, CharacterEntries>(StringComparer.Ordinal);

        for (int i = 0; i < entries.Count; i++)
        {
            Entry entry = entries[i];

            if (entry == null)
                continue;

            string character = PresentationKeyNormalizer.NormalizeCharacterKey(entry.key?.Trim());

            if (character.Length == 0)
                continue;

            if (!_map.TryGetValue(character, out CharacterEntries found))
            {
                found = new CharacterEntries();
                _map[character] = found;
            }

            string variant = PresentationKeyNormalizer.NormalizeVariantKey(entry.variant?.Trim());

#if UNITY_EDITOR
            bool duplicate = variant.Length == 0 ? found.Base != null : found.ByVariant.ContainsKey(variant);

            if (duplicate)
                Debug.LogWarning($"[RoleAnchorTuningDB] Duplicate key: '{character}' / '{variant}'", this);
#endif

            if (variant.Length == 0)
                found.Base = entry;
            else
                found.ByVariant[variant] = entry;
        }
    }
}
