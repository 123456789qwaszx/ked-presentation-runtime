using System;
using System.Collections.Generic;
using System.IO;
using Ked.AssetKeys;
using UnityEngine;

public static class ProjectSounds
{
    public const string AudioFolder = "audio";

    public const string SoundExtension = ".wav";
    private static readonly ProjectAssetStore<AudioClip> Store = new(true, ReadSound, DestroyObject);
    public static IEnumerable<string> Files => Store.Files;
    public static void UseFolder(string assetsFolder) => Store.UseFolder(assetsFolder);
    public static void Close() => Store.Close();
    public static void ReleaseAll() => Store.ReleaseAll();
    public static bool Rescan() => Store.Rescan();

    public static string FindPath(string key) => Store.Find(AssetKind.Audio, key);

    public static AudioClip Resolve(string key) =>
        Store.Resolve(AssetKind.Audio, key, AudioFolder + "/" + key + SoundExtension);

    private static AudioClip ReadSound(string path, string name)
    {
        byte[] bytes;

        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception error)
        {
            Store.ReportOnce($"소리를 읽지 못했다 — {ProjectPictures.AssetsFolderName}/{name} ({error.Message})");
            return null;
        }

        if (!WavReader.TryRead(bytes, out WavReader.Wav wav, out string problem))
        {
            Store.ReportOnce($"WAV로 읽을 수 없다 — {ProjectPictures.AssetsFolderName}/{name} ({problem})");
            return null;
        }

        AudioClip clip = AudioClip.Create(name, wav.Frames, wav.Channels, wav.SampleRate, stream: false);
        clip.SetData(wav.Samples, 0);
        return clip;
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
