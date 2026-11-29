using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using UnityEngine;

// 구운 대본 — 대본 폴더의 원문(.yarn)을 읽어 런타임이 쥘 표로 굽는다(docs/PLAN_runtime-owns-script.md).
// 줄과 명령은 에피소드 재생기(EpisodeScriptRunner)가 이 표로 낸다 — Yarn의 실행기는 걷었다(4단계).
// 굽는 때는 에디터 재생을 시작할 때다(Q1). 빌드가 읽을 대본 목록은 아직 없다 — 4단계의 다음 걸음(대본 에셋 · 목록)이 짓는다.
public partial class SampleBootstrap
{
    private const string BakeTag = "[대본 굽기]";

    // 이번 재생에서 구운 것 — 한 번만 굽는다.
    private ScriptBook _bakedScript;

    // 에피소드 재생기 — 재생 단위가 부르는 자리 · 넘김의 계약 · 에피소드의 소식 · 줄 찾기를 함께 든다.
    // 진행을 세운 뒤 조건이 읽을 스탯을 꽂는다(InstallProgression).
    private EpisodeScriptRunner _episodeScriptRunner;

    /// <summary>에피소드 재생기를 세운다 — 재생 단위가 부르는 것(IEpisodeNodeRunner)과 넘김의 계약(ILineAdvance)이 이것이다.</summary>
    private IEpisodeNodeRunner CreateEpisodeNodeRunner()
    {
        EpisodeScriptRunner runner = new(BakedScript(), _lineHost, _commandBridge);
        _episodeScriptRunner = runner;
        _lineAdvance = runner;
        return runner;
    }

#if UNITY_EDITOR
    private ScriptBook BakedScript() => _bakedScript ??= BakeScriptFolder(DialogueFolder);
#else
    private ScriptBook BakedScript()
    {
        if (_bakedScript != null)
            return _bakedScript;

        Debug.LogError($"{BakeTag} 빌드가 읽을 대본 목록이 아직 없다 — 돌 에피소드가 없다(4단계의 다음 걸음이 짓는다).");
        return _bakedScript = new ScriptBook();
    }
#endif

#if UNITY_EDITOR
    /// <summary>
    /// 폴더(하위 폴더까지)의 .yarn을 모두 읽어 굽는다 — Assets/Dialogue의 **/*.yarn, '~'로 끝나는 폴더는 뺀다.
    /// 굽지 못한 에피소드 · 책의 문제 · 태그 없는 줄의 수를 콘솔에 적는다.
    /// </summary>
    private static ScriptBook BakeScriptFolder(string folder)
    {
        ScriptBook book = new();

        if (!Directory.Exists(folder))
        {
            Debug.LogWarning($"{BakeTag} 대본 폴더 '{folder}'가 없다 — 구운 것이 없다.");
            return book;
        }

        int fileCount = 0;
        int lineCount = 0;
        List<string> warnings = new();

        foreach (string path in Directory.GetFiles(folder, "*.yarn", SearchOption.AllDirectories))
        {
            string relative = RelativeTo(folder, path);

            if (IsExcludedFolder(relative))
                continue;

            List<EpisodeScript> episodes = EpisodeScriptReader.Read(File.ReadAllText(path), relative, warnings);
            fileCount++;

            int untagged = 0;

            foreach (EpisodeScript episode in episodes)
            {
                untagged += episode.UntaggedLineCount;
                lineCount += episode.Lines.Count;
            }

            if (untagged > 0)
                Debug.Log($"{BakeTag} {relative} — 태그 없는 줄 {untagged}개. 줄을 끼우거나 빼면 저장의 재개 지점이 밀린다.");

            book.Add(episodes);
        }

        book.CheckDetours();

        foreach (string warning in warnings)
            Debug.LogWarning($"{BakeTag} 원문 경고 — {warning}");

        foreach (string problem in book.Problems)
            Debug.LogWarning($"{BakeTag} {problem}");

        int refused = 0;

        foreach (EpisodeScript episode in book.Episodes)
        {
            if (episode.IsBaked)
                continue;

            refused++;
            Debug.LogWarning(
                $"{BakeTag} 굽지 못한 에피소드 '{episode.Name}' ({episode.File}):\n  " +
                string.Join("\n  ", episode.Refusals));
        }

        Debug.Log(
            $"{BakeTag} '{folder}' — 파일 {fileCount}개 · 에피소드 {book.Episodes.Count}개 · 줄 {lineCount}개" +
            (refused > 0 ? $" · 굽지 못한 에피소드 {refused}개." : " — 모두 구웠다."));

        return book;
    }

    // 폴더 아래의 자리 — '/'로 잇는다(콘솔과 파일:행에 쓴다).
    private static string RelativeTo(string folder, string path)
    {
        string relative = path.StartsWith(folder, StringComparison.OrdinalIgnoreCase) ? path.Substring(folder.Length) : path;
        return relative.Replace('\\', '/').TrimStart('/');
    }

    // 이름이 '~'로 끝나는 폴더 아래는 뺀다 — Unity가 들이지 않는 자리(옛 Yarn 프로젝트의 excludeFiles "**/*~/*"와 같다).
    private static bool IsExcludedFolder(string relativePath)
    {
        string[] parts = relativePath.Split('/');

        for (int i = 0; i < parts.Length - 1; i++)
        {
            if (parts[i].EndsWith("~", StringComparison.Ordinal))
                return true;
        }

        return false;
    }
#endif
}
