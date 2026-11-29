using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using UnityEngine;

// 구운 대본 — 대본 폴더의 원문(.yarn)을 읽어 런타임이 쥘 표로 굽는다(docs/PLAN_runtime-owns-script.md).
// 굽는 때는 에디터 재생을 시작할 때다(Q1). 칸 둘(인스펙터 "구운 대본"):
//   Compare Baked Script   1단계 — Yarn이 내주는 줄과 구운 줄을 줄마다 견준다(ScriptBookComparer). 재생은 Yarn이 한다.
//   Play From Baked Script 2단계 — Yarn 대신 구운 대본으로 줄을 낸다(EpisodeScriptRunner).
// 빌드에서는 굽지 않는다 — 언제나 Yarn의 길이다.
public partial class SampleBootstrap
{
    private const string BakeTag = "[대본 굽기]";

    // 이번 재생에서 구운 것 — 두 칸이 같이 쓴다(한 번만 굽는다).
    private ScriptBook _bakedScript;

    // 구운 표의 길을 고른 재생에서만 선다 — 진행을 세운 뒤 조건이 읽을 스탯을 꽂는다(InstallProgression).
    private EpisodeScriptRunner _episodeScriptRunner;

    /// <summary>
    /// 줄을 내는 길을 고른다 — 재생 단위가 부르는 것(IEpisodeNodeRunner)과 넘김의 계약(ILineAdvance)을 함께 정한다.
    /// </summary>
    private IEpisodeNodeRunner CreateEpisodeNodeRunner()
    {
#if UNITY_EDITOR
        if (playFromBakedScript)
        {
            EpisodeScriptRunner runner = new(BakedScript(), _lineHost, _commandBridge);
            _episodeScriptRunner = runner;
            _lineAdvance = runner;

            Debug.Log("[구운 대본] 이번 재생은 구운 대본으로 줄을 낸다(Play From Baked Script). 되감기는 아직 옛 길이다(2단계).");
            return runner;
        }
#endif
        if (playFromBakedScript)
            Debug.LogWarning("[구운 대본] Play From Baked Script는 에디터 재생에서만 돈다 — 빌드는 Yarn의 길이다.");

        _lineAdvance = new YarnLineAdvance(dialogueRunner);
        return new YarnEpisodeNodeRunner(dialogueRunner);
    }

    private void BootstrapScriptComparer()
    {
        if (!compareBakedScript)
            return;

#if UNITY_EDITOR
        if (playFromBakedScript)
        {
            // 견주는 짝(Yarn이 내는 줄)이 없다.
            Debug.LogWarning("[대본 견주기] 구운 대본으로 줄을 내는 재생이라 견줄 Yarn의 줄이 없다 — 견주지 않는다. 견주려면 Play From Baked Script를 끈다.");
            return;
        }

        ScriptBook book = BakedScript();

        GameObject comparerGo = new("ScriptBookComparer");
        comparerGo.transform.SetParent(transform, false);

        ScriptBookComparer comparer = comparerGo.AddComponent<ScriptBookComparer>();
        comparer.Initialize(dialogueRunner, book, _inlineCommands);
#endif
    }

#if UNITY_EDITOR
    private ScriptBook BakedScript() => _bakedScript ??= BakeScriptFolder(DialogueFolder);

    /// <summary>
    /// 폴더(하위 폴더까지)의 .yarn을 모두 읽어 굽는다 — Yarn 프로젝트가 읽는 자리와 같다(Assets/Dialogue의 **/*.yarn, '~'로 끝나는 폴더는 뺀다).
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

            if (IsExcludedFromYarnProject(relative))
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

    // Yarn 프로젝트의 excludeFiles("**/*~/*")와 같다 — 이름이 '~'로 끝나는 폴더 아래는 뺀다.
    private static bool IsExcludedFromYarnProject(string relativePath)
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
