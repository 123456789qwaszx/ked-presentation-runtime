using System;
using System.Collections.Generic;
using System.IO;
using Ked.Presentation.Core;
using UnityEditor.AssetImporters;

/// <summary>
/// 대본 파일(.yarn)을 들인다 — 파일 하나가 대본 에셋(DialogueScriptAsset) 하나(docs/PLAN_runtime-owns-script.md 4단계).
/// 에셋에는 원문과 그 파일의 에피소드 이름 · 줄 ID 목록을 둔다. 들일 때 한 번 구워 보고,
/// 굽지 못한 에피소드 · 파일의 문제 · 원문 경고 · 태그 없는 줄의 수를 그 파일의 것으로 알린다(콘솔 · 인스펙터).
/// 다른 파일로 들르는 것은 여기서 보지 않는다 — 대본 목록(ScriptCatalog)이 본다.
/// 읽는 규칙(EpisodeScriptReader)이 바뀌면 버전을 올린다 — 유니티가 모든 대본을 다시 들인다.
/// </summary>
[ScriptedImporter(1, "yarn")]
public sealed class DialogueScriptImporter : ScriptedImporter
{
    private const string Tag = "[대본 굽기]";

    public override void OnImportAsset(AssetImportContext ctx)
    {
        string file = DialogueScriptAsset.FileOf(ctx.assetPath);
        string source = File.ReadAllText(ctx.assetPath);

        List<string> names = new();
        List<string> lineIds = new();

        try
        {
            List<string> warnings = new();
            List<EpisodeScript> episodes = EpisodeScriptReader.Read(source, file, warnings);

            ScriptBook book = new();
            book.Add(episodes);

            int untagged = 0;

            foreach (EpisodeScript episode in book.Episodes)
            {
                names.Add(episode.Name);
                untagged += episode.UntaggedLineCount;

                foreach (EpisodeLine line in episode.Lines)
                    lineIds.Add(line.Id);

                if (!episode.IsBaked)
                    ctx.LogImportWarning($"{Tag} 굽지 못한 에피소드 '{episode.Name}' ({file}):\n  " + string.Join("\n  ", episode.Refusals));
            }

            foreach (string problem in book.Problems)
                ctx.LogImportWarning($"{Tag} {problem}");

            foreach (string warning in warnings)
                ctx.LogImportWarning($"{Tag} 원문 경고 — {warning}");

            if (untagged > 0)
                ctx.LogImportWarning($"{Tag} {file} — 태그 없는 줄 {untagged}개. 줄을 끼우거나 빼면 저장의 재개 지점이 밀린다.");
        }
        catch (Exception ex)
        {
            ctx.LogImportError($"{Tag} {file} — 굽다 예외: {ex}");
        }

        DialogueScriptAsset asset = DialogueScriptAsset.Create(file, source, names.ToArray(), lineIds.ToArray());
        asset.name = Path.GetFileNameWithoutExtension(ctx.assetPath);

        ctx.AddObjectToAsset("script", asset);
        ctx.SetMainObject(asset);
    }
}
