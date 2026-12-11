using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 초상을 찾는다 — (인물 · 옷 · 표정)으로 프로젝트의 그림 하나를 고른다(docs/PLAN_player.md §5 · P4).
///
///   자리   assets/portraits/&lt;인물&gt;/&lt;옷&gt;/&lt;표정&gt;.png — 파일의 이름이 표정 번호다(01.png · 1.png).
///          한 PNG에 표정 여럿을 담은 시트는 읽지 않는다. 규칙 밖의 파일은 player.log에 한 줄 남기고 넘어간다.
///   표     폴더의 이름(ProjectPictures.Files)으로 짓는다 — 그림은 아직 읽지 않는다. 파일이 생기거나 지워지면
///          (ProjectPictures.Revision이 오르면) 다음에 찾을 때 다시 짓는다.
///   규칙   옷이 비면 기본 옷(a), 표정이 비면 기본 표정(01). 찾는 표정이 없으면 그 인물의 a/01로 간다 — 그것도 없으면 그림을 끈다.
/// </summary>
public sealed class PortraitResolver
{
    public const string DefaultVariant = "a";
    public const string DefaultEmotion = "01";
    public const string FallbackEmotion = "01";

    // (인물, 옷, 표정) → assets/ 아래의 상대 경로.
    private readonly Dictionary<(string characterId, string variantKey, string emotionKey), string> _map = new();

    // 표를 지은 때의 판 — ProjectPictures.Revision과 다르면 다시 짓는다.
    private int _builtRevision = -1;

    // 규칙 밖이라 이미 알린 파일 — 표를 다시 지을 때마다 다시 알리지 않는다.
    private readonly HashSet<string> _reportedOutside = new(StringComparer.Ordinal);

    // 표를 짓는다 — portraits/<인물>/<옷>/<표정>.png 만 받는다.
    private void BuildPortraitMap()
    {
        _map.Clear();
        _builtRevision = ProjectPictures.Revision;

        string prefix = ProjectPictures.PortraitsFolder + "/";

        foreach (string relative in ProjectPictures.Files)
        {
            if (!relative.StartsWith(prefix, StringComparison.Ordinal))
                continue;

            string[] parts = relative.Substring(prefix.Length).Split('/');
            string emotion = parts.Length == 3
                ? NormalizeEmotionCode(parts[2].Substring(0, parts[2].Length - ProjectPictures.PictureExtension.Length))
                : "";

            if (emotion.Length == 0)
            {
                if (_reportedOutside.Add(relative))
                    Debug.LogWarning(
                        $"[PortraitResolver] 초상의 규칙 밖이라 넘어간다 — assets/{relative}. " +
                        "초상은 portraits/<인물>/<옷>/<표정 번호>.png 이다(01.png).");

                continue;
            }

            _map[MakeKey(parts[0], parts[1], emotion)] = relative;
        }
    }

    public Sprite Resolve(PresentationStage stage, string roleKey, PortraitIdentity portrait, string debugName)
    {
        if (_builtRevision != ProjectPictures.Revision)
            BuildPortraitMap();

        string slotKey = CharacterRigResolver.ResolveSlotKey(stage, roleKey);

        string character = portrait.character;
        string variant = portrait.variant;
        string emotion = portrait.emotion;

        if (string.IsNullOrEmpty(character))
        {
            if (stage.castRegistry.TryGetCharacter(slotKey, out string characterKey))
                character = characterKey;
        }

        if (string.IsNullOrEmpty(variant))
        {
            if (stage.castRegistry.TryGetVariant(slotKey, out string variantKey))
                variant = variantKey;
        }

        if (string.IsNullOrEmpty(variant))
            variant = DefaultVariant;

        if (string.IsNullOrEmpty(emotion))
            emotion = DefaultEmotion;

        character = PresentationKeyNormalizer.NormalizeCharacterKey(character);
        variant = PresentationKeyNormalizer.NormalizeVariantKey(variant);

        var key = MakeKey(character, variant, emotion);

        if (_map.TryGetValue(key, out string relative))
            return ProjectPictures.ResolveFile(relative);

        Debug.LogWarning(
            $"[{debugName}] Failed to resolve portrait. " +
            $"roleKey='{roleKey}', slotKey='{slotKey}', " +
            $"character='{character}', variant='{variant}', " +
            $"emotion='{emotion}'.");

        if (_map.TryGetValue(MakeKey(character, DefaultVariant, FallbackEmotion), out relative))
            return ProjectPictures.ResolveFile(relative);

        // 그 인물의 기본 그림도 없다 — 그림을 끈다. 화면과 player.log에 알린다(ProjectPictures — 키마다 한 번).
        return ProjectPictures.ResolveFile(
            $"{ProjectPictures.PortraitsFolder}/{character}/{variant}/{NormalizeEmotionCode(emotion)}{ProjectPictures.PictureExtension}");
    }

    // 조회 키의 규약. 코어 PortraitKeyNormalizer가 같은 규칙을 들고 있으니 함께 바꿀 것 —
    // 두 곳이 갈라지면 폴드가 재생과 다른 스프라이트를 고른다.
    private static (string characterId, string variantKey, string emotionKey) MakeKey(
        string characterId,
        string variantKey,
        string emotionKey)
    {
        characterId = PresentationKeyNormalizer.NormalizeCharacterKey(characterId);
        variantKey = PresentationKeyNormalizer.NormalizeVariantKey(variantKey);
        emotionKey = NormalizeEmotionCode(emotionKey);

        return (characterId, variantKey, emotionKey);
    }

    // Normalizes the input into a 2-digit code in the form "02".
    // - "2"  -> "02"
    // - "02" -> "02"
    // - otherwise -> "" (unsupported)
    public static string NormalizeEmotionCode(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return "";

        input = input.Trim();

        if (input.Length == 2 && IsAsciiDigit(input[0]) && IsAsciiDigit(input[1]))
            return input;

        if (input.Length == 1 && IsAsciiDigit(input[0]))
            return "0" + input;

        return "";
    }

    private static bool IsAsciiDigit(char c) => c >= '0' && c <= '9';
}
