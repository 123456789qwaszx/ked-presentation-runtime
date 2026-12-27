using Ked.Presentation.Core;
using UnityEngine;

public sealed class PortraitResolver
{
    public const string DefaultVariant = PortraitKeyNormalizer.DefaultVariantKey;
    public const string DefaultEmotion = PortraitKeyNormalizer.DefaultEmotionCode;

    public Sprite Resolve(PresentationStage stage, string roleKey, PortraitIdentity portrait, string debugName)
    {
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

        return ProjectPictures.Resolve(ProjectPictures.PortraitsFolder, $"{character}/{variant}/{emotion}");
    }

    public static string NormalizeEmotionCode(string input) => PortraitKeyNormalizer.EmotionCode(input);
}
