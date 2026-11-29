using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Ked.Presentation.Core;
using UnityEngine;
using Yarn.Unity;

/// <summary>
/// 대본 견주기 — 구운 대본(ScriptBook)이 Yarn이 내주는 줄과 같은지 줄마다 견준다(docs/PLAN_runtime-owns-script.md 1단계).
/// 판정 전용이다 — 재생에 영향이 없다. 4단계에서 Yarn의 실행기와 함께 걷는다.
///
/// 자리: DialogueRunner의 대사 표현자 하나로 선다 — 줄의 표현자(CustomLinePresenter) 뒤에.
/// Yarn은 표현자를 차례로 부르고, 줄의 표현자는 줄에 들어서며(첫 기다림 전에) 앵커를 짓는다.
/// 그래서 여기서는 재생이 실제로 쓸 앵커(InlineCommandTrack.CurrentAnchors)를 그대로 견준다.
///
/// 견주는 것: 줄 ID(원문에 #line:이 있는 줄만 — 없는 줄은 ID를 지어내므로 견주지 않고 센다) · 화자 · 글 · 꼬리표 · 앵커(자리 · 간격 · 명령).
/// 견주지 않는 것: 바로 실행하는 명령 · 들름 — Yarn이 스스로 한다.
/// 노드가 끝날 때(또는 멈출 때) 한 줄로 적는다.
/// </summary>
public sealed class ScriptBookComparer : DialoguePresenterBase
{
    private const string Tag = "[대본 견주기]";

    // 노드 하나에서 다른 줄을 낱낱이 적는 수 — 그 뒤로는 세기만 한다.
    private const int MaxReportsPerNode = 20;

    private sealed class NodeRun
    {
        public string Name;
        public EpisodeScript Episode;
        public int Cursor;
        public int Same;
        public int Different;
        public int UncheckedIds;
        public int Reported;
    }

    private ScriptBook _book;
    private InlineCommandTrack _inlineCommands;

    // 들어선 노드 — 들름이면 위에 쌓인다.
    private readonly List<NodeRun> _runs = new();

    private readonly List<string> _diffs = new();

    public void Initialize(DialogueRunner runner, ScriptBook book, InlineCommandTrack inlineCommands)
    {
        _book = book;
        _inlineCommands = inlineCommands;

        // 줄의 표현자 뒤에 선다 — 앵커가 지어진 뒤에 줄을 받는다.
        List<DialoguePresenterBase> presenters = new(runner.DialoguePresenters);
        presenters.Remove(this);
        presenters.Add(this);
        runner.DialoguePresenters = presenters;
    }

    public override YarnTask OnDialogueStartedAsync()
    {
        _runs.Clear();
        return YarnTask.CompletedTask;
    }

    // 정지(되감기 · 끝내기)면 노드가 끝나지 않은 채 온다 — 남은 노드를 "멈춤까지"로 적는다.
    public override YarnTask OnDialogueCompleteAsync()
    {
        for (int i = _runs.Count - 1; i >= 0; i--)
            Summarize(_runs[i], ended: false);

        _runs.Clear();
        return YarnTask.CompletedTask;
    }

    public override void OnNodeEnter(string nodeName)
    {
        NodeRun run = new() { Name = nodeName };
        _runs.Add(run);

        if (_book == null || !_book.TryGetEpisode(nodeName, out run.Episode))
        {
            Debug.LogWarning($"{Tag} '{nodeName}' — 구운 대본에 없다. 이 노드는 견주지 않는다.");
            return;
        }

        if (!run.Episode.IsBaked)
        {
            Debug.LogWarning(
                $"{Tag} '{nodeName}' — 굽지 못한 에피소드라 견주지 않는다({run.Episode.Refusals.Count}건 — 재생 시작의 [대본 굽기]에 적었다).");
        }
    }

    public override void OnNodeExit(string nodeName)
    {
        for (int i = _runs.Count - 1; i >= 0; i--)
        {
            if (!string.Equals(_runs[i].Name, nodeName, StringComparison.Ordinal))
                continue;

            Summarize(_runs[i], ended: true);
            _runs.RemoveAt(i);
            return;
        }
    }

    public override YarnTask RunLineAsync(LocalizedLine line, LineCancellationToken token)
    {
        // 판정이 재생을 막으면 안 된다.
        try
        {
            Compare(line);
        }
        catch (Exception ex)
        {
            Debug.LogError($"{Tag} 견주다 예외: {ex}");
        }

        return YarnTask.CompletedTask;
    }

    private void Compare(LocalizedLine line)
    {
        if (_runs.Count == 0)
            return;

        NodeRun run = _runs[^1];

        if (run.Episode == null || !run.Episode.IsBaked)
            return;

        int index = run.Cursor++;

        if (index >= run.Episode.Lines.Count)
        {
            run.Different++;
            Report(run, index, null, $"구운 대본에는 이 줄이 없다(구운 대본은 {run.Episode.Lines.Count}줄) — Yarn 「{line.TextID}」 {line.Text.Text}");
            return;
        }

        EpisodeLine baked = run.Episode.Lines[index];
        _diffs.Clear();

        if (baked.HasAuthoredId)
            Diff("줄 ID", baked.Id, line.TextID);
        else
            run.UncheckedIds++;

        Diff("화자", baked.Speaker, line.CharacterName ?? string.Empty);
        Diff("글", baked.Body, line.TextWithoutCharacterName.Text);
        Diff("꼬리표", string.Join(" ", baked.Tags), YarnTags(line.Metadata));
        Diff("앵커", Describe(baked.Anchors), Describe(_inlineCommands.CurrentAnchors));

        if (_diffs.Count == 0)
        {
            run.Same++;
            return;
        }

        run.Different++;
        Report(run, index, baked, string.Join("\n", _diffs));
    }

    private void Diff(string what, string baked, string yarn)
    {
        if (!string.Equals(baked, yarn, StringComparison.Ordinal))
            _diffs.Add($"  {what} — 구운 대본 「{baked}」 · Yarn 「{yarn}」");
    }

    private static void Report(NodeRun run, int index, EpisodeLine baked, string body)
    {
        if (run.Reported++ >= MaxReportsPerNode)
            return;

        string where = baked != null ? $" ({baked.Source})" : string.Empty;
        Debug.LogWarning($"{Tag} '{run.Name}' {index}번째 줄{where}이 다르다:\n{body}");
    }

    private static void Summarize(NodeRun run, bool ended)
    {
        if (run.Episode == null || !run.Episode.IsBaked)
            return;

        string untagged = run.UncheckedIds > 0 ? $" — ID는 견주지 않은 줄 {run.UncheckedIds}개(#line: 없음)" : string.Empty;
        string stopped = ended ? string.Empty : " (멈춤까지)";

        if (run.Different == 0)
            Debug.Log($"{Tag} '{run.Name}' — {run.Same}줄 모두 같다{stopped}{untagged}.");
        else
            Debug.LogWarning($"{Tag} '{run.Name}' — {run.Different}줄이 다르다 · {run.Same}줄 같다{stopped}{untagged}.");

        // 끝까지 간 노드는 줄 수도 같아야 한다. 조건 달린 에피소드는 조건이 막으면 줄이 오지 않으므로 보지 않는다.
        if (ended && run.Episode.Condition == null && run.Cursor < run.Episode.Lines.Count)
        {
            Debug.LogWarning(
                $"{Tag} '{run.Name}' — 구운 대본은 {run.Episode.Lines.Count}줄인데 Yarn은 {run.Cursor}줄을 냈다. " +
                $"다음 줄: {run.Episode.Lines[run.Cursor].Source}");
        }
    }

    // Yarn의 꼬리표 — #line:은 줄 ID라 뺀다(구운 대본의 Tags와 같은 규칙).
    private static string YarnTags(string[] metadata)
    {
        if (metadata == null || metadata.Length == 0)
            return string.Empty;

        List<string> tags = new(metadata.Length);

        foreach (string tag in metadata)
        {
            if (!tag.StartsWith("line:", StringComparison.Ordinal))
                tags.Add(tag);
        }

        return string.Join(" ", tags);
    }

    // 앵커를 한 줄 글로 — 갈래 · 이름 · 자리 · 간격 · 명령(이름과 인자).
    private static string Describe(IReadOnlyList<LineAnchor> anchors)
    {
        if (anchors == null)
            return "(없음)";

        StringBuilder text = new();

        foreach (LineAnchor anchor in anchors)
        {
            if (text.Length > 0)
                text.Append(" | ");

            text.Append(anchor.Kind).Append(' ').Append(anchor.Name).Append('@')
                .Append(anchor.Position == LineBeatSchedule.LineEnd ? "끝" : anchor.Position.ToString(CultureInfo.InvariantCulture));

            if (anchor.Gap > 0f)
                text.Append(" gap=").Append(anchor.Gap.ToString("R", CultureInfo.InvariantCulture));

            foreach (AtCommand at in anchor.Commands)
            {
                text.Append(" [").Append(at.Command.Name);

                foreach (string arg in at.Command.Args)
                    text.Append(' ').Append(arg);

                text.Append(']');
            }
        }

        return text.ToString();
    }
}
