using Ked.Presentation.Core;

public static class PresentationKeyNormalizer
{
    public static string NormalizeCharacterKey(string key) => PortraitKeyNormalizer.CharacterKey(key);
    public static string NormalizeVariantKey(string key) => PortraitKeyNormalizer.VariantKey(key);
}
