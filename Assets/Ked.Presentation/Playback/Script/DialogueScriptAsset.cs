using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 대본 에셋 — 대본 파일(.yarn) 하나 = 장면 하나. 우리 임포터(DialogueScriptImporter)가 들인다(docs/PLAN_runtime-owns-script.md 4단계).
/// 원문을 든다 — 구운 표는 싣지 않는다(꼴이 바뀌어도 에셋을 다시 들일 일이 없다). 재생은 처음 필요할 때 원문을 굽는다(ScriptCatalog).
/// 그 파일의 에피소드 이름 · 줄 ID 목록도 든다 — 굽지 않고도 "이 에피소드 · 이 줄은 어느 파일의 것인가"를 안다.
/// 굽지 못한 것 · 원문 경고는 들일 때 그 파일의 것으로 알린다(콘솔 · 인스펙터).
/// 프로젝트 폴더를 읽는 길(docs/PLAN_player.md)은 임포터를 거치지 않는다 — 디스크의 글에서 같은 함수(FromSource)로 짓는다.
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

    /// <summary>
    /// 원문에서 대본 에셋을 짓는다 — 한 번 구워 보고 그 파일의 에피소드 이름 · 줄 ID를 모은다.
    /// 임포터(Assets 안의 .yarn)와 프로젝트 폴더를 읽는 길(디스크의 .yarn)이 함께 쓴다.
    /// 알릴 것은 둘로 갈라 적는다 — 어떻게 알릴지는 부른 쪽이 정한다:
    ///   unbaked — 굽지 못한 에피소드(그 에피소드는 재생되지 않는다)
    ///   notes   — 알아 둘 것(파일의 문제 · 원문 경고 · 태그 없는 줄의 수)
    /// 다른 파일로 들르는 것은 여기서 보지 않는다 — 대본 목록(ScriptCatalog)이 본다.
    /// 굽다 난 예외는 삼키지 않는다 — 부른 쪽이 그 파일의 오류로 알린다.
    /// </summary>
    public static DialogueScriptAsset FromSource(string file, string source, List<string> unbaked, List<string> notes)
    {
        List<string> warnings = new();

        ScriptBook book = new();
        book.Add(EpisodeScriptReader.Read(source, file, warnings));

        List<string> names = new();
        List<string> ids = new();
        int untagged = 0;

        foreach (EpisodeScript episode in book.Episodes)
        {
            names.Add(episode.Name);
            untagged += episode.UntaggedLineCount;

            foreach (EpisodeLine line in episode.Lines)
                ids.Add(line.Id);

            if (!episode.IsBaked)
                unbaked.Add($"굽지 못한 에피소드 '{episode.Name}' ({file}):\n  " + string.Join("\n  ", episode.Refusals));
        }

        notes.AddRange(book.Problems);

        foreach (string warning in warnings)
            notes.Add($"원문 경고 — {warning}");

        if (untagged > 0)
            notes.Add($"{file} — 태그 없는 줄 {untagged}개. 줄을 끼우거나 빼면 저장의 재개 지점이 밀린다.");

        return Create(file, source, names.ToArray(), ids.ToArray());
    }

    /// <summary>에셋 경로 → 파일의 자리(대본 폴더 아래, '/'로 잇는다).</summary>
    public static string FileOf(string assetPath)
    {
        string path = (assetPath ?? "").Replace('\\', '/');
        string prefix = DialogueFolder + "/";

        return path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) ? path.Substring(prefix.Length) : path;
    }
}
