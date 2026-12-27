using System;
using System.Collections.Generic;
using System.IO;
using Ked.AssetKeys;
using UnityEngine;

public static class ProjectPictures
{
    public const string BackgroundsFolder = "backgrounds";
    public const string PortraitsFolder = "portraits";
    public const string EmojisFolder = "emojis";
    public const string CutInPanelsFolder = "cutin-panels";
    public const string PopupsFolder = "popups";

    public const string AssetsFolderName = "assets";
    public const string PictureExtension = ".png";

    private const float PixelsPerUnit = 100f;
    private sealed class Loaded
    {
        public Sprite Sprite;
        public Texture2D Texture;
    }

    private static readonly ProjectAssetStore<Loaded> Store = new(false, ReadPicture, DestroyPicture);
    public static int Revision => Store.Revision;
    public static IEnumerable<string> Files => Store.Files;
    public static void UseFolder(string assetsFolder) => Store.UseFolder(assetsFolder);
    public static void Close() => Store.Close();
    public static void ReleaseAll() => Store.ReleaseAll();
    public static bool Rescan() => Store.Rescan();

    // Project-relative spelling for archive and packaging callers. No texture allocation.
    public static string FindPath(AssetKind kind, string key) => Store.Find(kind, key);

    public static Sprite Resolve(string folder, string key)
    {
        if (folder == null || !ProjectAssetStore<Loaded>.Kinds.TryGetValue(folder, out var kind) || kind == AssetKind.Audio)
        {
            Store.ReportOnce("알 수 없는 그림 종류: " + folder);
            return null;
        }
        return Store.Resolve(kind, key, folder + "/" + key + PictureExtension)?.Sprite;
    }

    public static Sprite ResolveFile(string relativePath)
    {
        int slash = relativePath?.IndexOf('/') ?? -1;
        if (slash <= 0 || !relativePath.EndsWith(PictureExtension, StringComparison.OrdinalIgnoreCase) ||
            relativePath.Length <= slash + 1 + PictureExtension.Length) return null;
        string folder = relativePath.Substring(0, slash);
        if (!ProjectAssetStore<Loaded>.Kinds.ContainsKey(folder))
            return Store.LoadExact(relativePath)?.Sprite;
        return Resolve(folder, relativePath.Substring(slash + 1,
            relativePath.Length - slash - 1 - PictureExtension.Length));
    }

    private static Loaded ReadPicture(string path, string relative)
    {
        byte[] bytes;

        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception error)
        {
            Store.ReportOnce($"그림을 읽지 못했다 — {AssetsFolderName}/{relative} ({error.Message})");
            return null;
        }

        // 종류마다 설정은 하나다 — 유니티가 들이던 것과 같게.
        //   초상 · 배경: 줄인 판(밉맵)을 만들고 부드럽게 거른다(화면보다 크게 그려 줄여 보이는 그림이다).
        //   이모지 · 컷인 판 · 팝업: 줄인 판 없이 그대로 거른다.
        bool smooth = relative.StartsWith(PortraitsFolder + "/", StringComparison.Ordinal)
            || relative.StartsWith(BackgroundsFolder + "/", StringComparison.Ordinal);

        Texture2D texture = new(2, 2, TextureFormat.RGBA32, mipChain: smooth)
        {
            name = relative,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = smooth ? FilterMode.Trilinear : FilterMode.Bilinear,
        };

        // 읽은 뒤 CPU 쪽의 사본은 버린다(markNonReadable) — 그림은 그리기만 한다.
        if (!texture.LoadImage(bytes, markNonReadable: true))
        {
            DestroyObject(texture);
            Store.ReportOnce($"PNG로 읽을 수 없다 — {AssetsFolderName}/{relative}");
            return null;
        }

        Sprite sprite = Sprite.Create(
            texture,
            new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            PixelsPerUnit,
            0,
            SpriteMeshType.FullRect);

        sprite.name = texture.name;

        return new Loaded { Sprite = sprite, Texture = texture };
    }

    private static void DestroyPicture(Loaded loaded)
    {
        DestroyObject(loaded.Sprite);
        DestroyObject(loaded.Texture);
    }

    private static void DestroyObject(UnityEngine.Object target)
    {
        if (target == null)
            return;

        if (Application.isPlaying)
            UnityEngine.Object.Destroy(target);
        else
            UnityEngine.Object.DestroyImmediate(target);
    }
}
