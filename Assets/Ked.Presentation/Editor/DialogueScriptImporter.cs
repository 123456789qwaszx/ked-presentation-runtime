using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor.AssetImporters;

/// <summary>
/// 대본 파일(.yarn)을 들인다 — 파일 하나가 대본 에셋(DialogueScriptAsset) 하나(docs/PLAN_runtime-owns-script.md 4단계).
/// 에셋에는 원문과 그 파일의 에피소드 이름 · 줄 ID 목록을 둔다. 들일 때 한 번 구워 보고,
/// 굽지 못한 에피소드 · 파일의 문제 · 원문 경고 · 태그 없는 줄의 수를 그 파일의 것으로 알린다(콘솔 · 인스펙터).
/// 에셋을 짓는 일은 DialogueScriptAsset.FromSource다 — 프로젝트 폴더를 읽는 길(디스크의 .yarn)과 함께 쓴다.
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

        List<string> unbaked = new();
        List<string> notes = new();
        DialogueScriptAsset asset;

        try
        {
            asset = DialogueScriptAsset.FromSource(file, source, unbaked, notes);
        }
        catch (Exception ex)
        {
            // 굽다 예외가 나도 에셋은 둔다(원문만 든 채) — 파일을 고치면 다시 들인다.
            ctx.LogImportError($"{Tag} {file} — 굽다 예외: {ex}");
            asset = DialogueScriptAsset.Create(file, source, null, null);
        }

        foreach (string problem in unbaked)
            ctx.LogImportWarning($"{Tag} {problem}");

        foreach (string note in notes)
            ctx.LogImportWarning($"{Tag} {note}");

        asset.name = Path.GetFileNameWithoutExtension(ctx.assetPath);

        ctx.AddObjectToAsset("script", asset);
        ctx.SetMainObject(asset);
    }
}
