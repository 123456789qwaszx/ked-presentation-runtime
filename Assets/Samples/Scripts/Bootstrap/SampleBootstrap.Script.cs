using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using UnityEngine;

// 구운 대본 — 대본 폴더의 원문(.yarn)을 읽어 런타임이 쥘 표로 굽는다(docs/PLAN_runtime-owns-script.md).
// 1단계: 에디터 재생을 시작할 때 굽고(Q1), 재생하며 Yarn이 내주는 줄과 견준다(ScriptBookComparer). 재생은 아직 Yarn이 한다.
// 켜는 칸은 인스펙터의 "구운 대본 견주기"다. 빌드에서는 아무 일도 하지 않는다.
public partial class SampleBootstrap
{
    private const string BakeTag = "[대본 굽기]";

    private void BootstrapScriptComparer()
    {
        if (!compareBakedScript)
            return;

#if UNITY_EDITOR
        ScriptBook book = BakeScriptFolder(DialogueFolder);

        GameObject comparerGo = new("ScriptBookComparer");
        comparerGo.transform.SetParent(transform, false);

        ScriptBookComparer comparer = comparerGo.AddComponent<ScriptBookComparer>();
        comparer.Initialize(dialogueRunner, book, _inlineCommands);
#endif
    }

#if UNITY_EDITOR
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
