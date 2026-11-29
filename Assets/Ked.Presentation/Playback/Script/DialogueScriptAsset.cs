using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 대본 에셋 — 대본 파일(.yarn) 하나 = 장면 하나. 우리 임포터(DialogueScriptImporter)가 들인다(docs/PLAN_runtime-owns-script.md 4단계).
/// 원문을 든다 — 구운 표는 싣지 않는다(꼴이 바뀌어도 에셋을 다시 들일 일이 없다). 재생은 처음 필요할 때 원문을 굽는다(ScriptCatalog).
/// 그 파일의 에피소드 이름 · 줄 ID 목록도 든다 — 굽지 않고도 "이 에피소드 · 이 줄은 어느 파일의 것인가"를 안다.
/// 굽지 못한 것 · 원문 경고는 들일 때 그 파일의 것으로 알린다(콘솔 · 인스펙터).
/// </summary>
public sealed class DialogueScriptAsset : ScriptableObject
{
    /// <summary>대본 폴더(Assets/Dialogue) 아래의 자리 — 콘솔과 줄의 파일:행에 쓴다. 폴더 밖이면 에셋 경로 그대로.</summary>
    [SerializeField] private string file;

    [SerializeField, TextArea] private string source;

    [SerializeField] private string[] episodeNames = Array.Empty<string>();

    [SerializeField] private string[] lineIds = Array.Empty<string>();

    public string File => file;
    public string Source => source;
    public IReadOnlyList<string> EpisodeNames => episodeNames;
    public IReadOnlyList<string> LineIds => lineIds;

    /// <summary>대본 폴더 — 원문을 두는 자리(저작 툴이 내는 자리). 파일의 자리는 이 아래로 적는다.</summary>
    public const string DialogueFolder = "Assets/Dialogue";

    public static DialogueScriptAsset Create(string file, string source, string[] episodeNames, string[] lineIds)
    {
        DialogueScriptAsset asset = CreateInstance<DialogueScriptAsset>();
        asset.file = file;
        asset.source = source;
        asset.episodeNames = episodeNames ?? Array.Empty<string>();
        asset.lineIds = lineIds ?? Array.Empty<string>();
        return asset;
    }

    /// <summary>에셋 경로 → 파일의 자리(대본 폴더 아래, '/'로 잇는다).</summary>
    public static string FileOf(string assetPath)
    {
        string path = (assetPath ?? "").Replace('\\', '/');
        string prefix = DialogueFolder + "/";

        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? path.Substring(prefix.Length) : path;
    }
}
