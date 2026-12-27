using Ked.AssetKeys;
using System;
using System.Collections.Generic;

namespace Ked.Presentation.Core
{
    /// <summary>
    /// portrait-dimensions.json — (캐릭터 · 변형 · 표정) → 초상 스프라이트 픽셀 치수.
    ///
    /// 초상은 **원본 픽셀 크기 그대로** 그린다(2026-11-09, NodeTargets.SourcePixelsSizing) — 그래서 쓰는 값은 픽셀 크기다.
    ///
    /// 조회 규약은 런타임 PortraitResolver를 그대로 따른다. 그게 요점이다 —
    /// 폴드가 다른 스프라이트를 고르면 크기가 달라지고, 그건 곧 불일치다.
    ///   · 키 정규화: 캐릭터 소문자 · 변형은 **문자열 전체**(`school` ≠ `casual`) · 표정 2자리
    /// </summary>
    [Serializable]
    public sealed class PortraitDimensionsFileDto
    {
        /// <summary>PortraitResolver.DefaultVariant. 변형 인자가 없을 때 서는 자리.</summary>
        public const string DefaultVariantKey = PortraitKeyNormalizer.DefaultVariantKey;

        public string sourceAsset;
        public List<PortraitDimensionDto> entries;

        [NonSerialized] private Dictionary<AssetKey, PortraitDimensionDto> _index;
        [NonSerialized] private string _problem;

        /// <summary>
        /// 픽셀 크기(가로, 세로). 초상 사이징이 쓰는 값이다 — 캔버스 기준 1px = 원본 1px.
        /// 찾지 못하면 false — 짐작으로 잇지 않는다(Unhandled로 소리를 낸다).
        /// </summary>
        public bool TryGetSize(
            string characterKey, string variantKey, string emotionKey,
            out Vec2 size, out string reason)
        {
            size = default;

            // 비어 있는 인자만 기본값으로 채운다 — PortraitResolver.Resolve와 같은 자리다.
            if (string.IsNullOrEmpty(variantKey))
                variantKey = DefaultVariantKey;

            if (string.IsNullOrEmpty(emotionKey))
                emotionKey = PortraitKeyNormalizer.DefaultEmotionCode;

            if (string.IsNullOrEmpty(characterKey))
            {
                reason = "초상 치수를 찾을 캐릭터 키가 없다 (cast 선행 필요)";
                return false;
            }

            EnsureIndex();
            if (_problem != null)
            {
                reason = _problem;
                return false;
            }
            AssetKey key;
            try { key = AssetKey.Parse(AssetKind.Portrait, $"{characterKey}/{variantKey}/{emotionKey}"); }
            catch (FormatException e) { reason = e.Message; return false; }
            if (!_index.TryGetValue(key, out var entry))
            {
                reason = $"초상 치수가 없다: 캐릭터='{characterKey}', 변형='{variantKey}', 표정='{emotionKey}'";
                return false;
            }

            if (!(entry.width > 0f) || !(entry.height > 0f))
            {
                reason = $"초상 치수가 유효하지 않다: {entry}";
                return false;
            }

            size = new Vec2(entry.width, entry.height);
            reason = null;
            return true;
        }

        private void EnsureIndex()
        {
            if (_index != null)
                return;

            _index = new Dictionary<AssetKey, PortraitDimensionDto>();

            if (entries == null)
                return;

            for (int i = 0; i < entries.Count; i++)
            {
                PortraitDimensionDto entry = entries[i];

                if (entry == null)
                    continue;

                AssetKey key;
                try { key = AssetKey.Parse(AssetKind.Portrait, $"{entry.character}/{entry.variant}/{entry.emotion}"); }
                catch (FormatException e) { _problem = e.Message; return; }
                if (_index.TryGetValue(key, out var previous))
                {
                    _problem = $"중복 초상 치수: {previous}, {entry}";
                    return;
                }
                _index.Add(key, entry);
            }
        }
    }

    [Serializable]
    public sealed class PortraitDimensionDto
    {
        public string character;
        public string variant;
        public string emotion;

        // 스프라이트 rect의 픽셀 크기 = 그림 노드의 크기(캔버스 기준 px, 역할 앵커 배율 전).
        // 임포터 상한에 걸려 줄어든 그림은 익스포터가 경고한다(원본과 rect가 다르면 화면 크기가 틀린다).
        public float width;
        public float height;

        public override string ToString() => $"{character}|{variant}|{emotion} = {width}x{height}";
    }

    public static class PortraitKeyNormalizer
    {
        public const string DefaultVariantKey = "a";
        public const string DefaultEmotionCode = "01";

        public static string CharacterKey(string key) => Part(key, true);
        public static string VariantKey(string key) => Part(key, false);
        public static string EmotionCode(string input) => AssetKey.NormalizeFace(input ?? "") ?? "";

        private static string Part(string value, bool character)
        {
            if (string.IsNullOrEmpty(value)) return "";
            string path = character ? $"{value}/a/01" : $"actor/{value}/01";
            try { return AssetKey.Parse(AssetKind.Portrait, path).Value.Split('/')[character ? 0 : 1]; }
            catch (FormatException) { return ""; }
        }
    }
}
