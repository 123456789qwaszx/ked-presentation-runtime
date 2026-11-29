using System.Collections.Generic;
using Ked.Presentation.Core;
using Yarn.Unity;

/// <summary>
/// Yarn 어댑터 — Yarn이 내준 줄을 구운 줄(EpisodeLine)로 바꿔 줄을 보이는 자리(LinePresentationHost)에 넘긴다.
/// Yarn의 길에서만 줄을 받는다(docs/PLAN_runtime-owns-script.md — 4단계에서 Yarn의 실행기와 함께 걷는다).
/// 구운 표의 길에서는 에피소드 재생기(EpisodeScriptRunner)가 같은 자리에 줄을 넘긴다.
/// </summary>
public sealed class CustomLinePresenter : DialoguePresenterBase
{
    private LinePresentationHost _lines;
    private YarnPlaybackDriver _playbackDriver;

    public void Initialize(
        DialogueRunner dialogueRunner,
        LinePresentationHost lines,
        YarnPlaybackDriver playbackDriver)
    {
        RegisterPresenter(dialogueRunner);

        _lines = lines;
        _playbackDriver = playbackDriver;
    }

    public override async YarnTask RunLineAsync(
        LocalizedLine line,
        LineCancellationToken token)
    {
        EpisodeLine episodeLine = YarnLineReader.Read(line, _playbackDriver);

        await _lines.RunLineAsync(
            episodeLine,
            new LineAdvanceTokens(token.NextContentToken, token.HurryUpToken));
    }

    public override YarnTask OnDialogueStartedAsync()
    {
        return YarnTask.CompletedTask;
    }

    // DialogueRunner는 Stop()을 끝내기 전에 이 태스크를 기다린 뒤, Task를 닫는다.
    // 순서: 먼저 취소해서 대기를 풀고, 그 다음 줄이 빠져나오길 기다림.
    public override async YarnTask OnDialogueCompleteAsync()
    {
        bool hadLine = _lines.HasLineInFlight;

        await _lines.EndAsync();

        if (hadLine)
        {
            // 스택 탈출용(Yarn의 길에만 있는 일이다).
            // 줄의 빠져나옴은 RunLineAsync의 finally에서 닫혀 그 메서드의 SetResult()보다 앞섬.
            // (1) Stop() 반환과 StartDialogue()가 이 스택 안에서 실행,
            // (2) 새 dialogueCancellationSource가 먼저 설치,
            // (3) 뒤늦게 전파된 OnLineReceivedAsync가 그 소스를 보고 Continue() 발사,
            // (4) 새 대화의 라인 하나가 소비됨.
            // 양보하면 그 Continue()는 취소/null 소스를 보고 무시된다.
            await YarnTask.Yield();
        }
    }

    private void RegisterPresenter(DialogueRunner dialogueRunner)
    {
        var presenters =
            new List<DialoguePresenterBase>(dialogueRunner.DialoguePresenters);

        presenters.Remove(this);

        int idx = presenters.FindIndex(x => x is LinePresenter);
        if (idx < 0)
            idx = presenters.Count;

        presenters.Insert(idx, this);
        dialogueRunner.DialoguePresenters = presenters;
    }
}
