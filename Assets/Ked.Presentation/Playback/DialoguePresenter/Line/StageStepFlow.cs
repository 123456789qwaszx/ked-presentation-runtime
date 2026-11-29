using UnityEngine;

// 줄의 앞 앵커 — 대사창이 열리기 전, 글 없이 명령만 도는 구간(docs/PLAN_line-anchor.md A5).
// 줄이 도착한 뒤 그 줄의 것으로 돈다 — 첫 글자 앞의 표지([beat] + <<at>>). 대사창을 닫고, 앵커마다 그 명령이 다 시작될 때까지
// (전경 — pause가 끝날 때까지) 기다린다.
public sealed class StageStepFlow
{
    private readonly StepHead _stepHead;
    private readonly InlineCommandTrack _inlineCommands;
    private readonly LineDisplayState _lineDisplayState;
    private readonly DialogueBoxPresentationController _boxPresentation;
    private readonly PlaybackRuntimeState _playbackState;
    private readonly ICommandRunScopeProvider _scopeProvider;

    public StageStepFlow(
        StepHead stepHead,
        InlineCommandTrack inlineCommands,
        LineDisplayState lineDisplayState,
        DialogueBoxPresentationController boxPresentation,
        PlaybackRuntimeState playbackState,
        ICommandRunScopeProvider scopeProvider)
    {
        _stepHead = stepHead;
        _inlineCommands = inlineCommands;
        _lineDisplayState = lineDisplayState;
        _boxPresentation = boxPresentation;
        _playbackState = playbackState;
        _scopeProvider = scopeProvider;
    }

    // ── 줄의 앞 앵커 ─────────────────────────────────────────────────────────

    // 이 줄에 앞 앵커가 있나. 줄에 들어선 뒤(StepHead.Enter · InlineCommandTrack.Begin)에 묻는다.
    public bool HasLinePrelude => _inlineCommands.HasPreAnchors;

    // 앞 앵커를 기다리지 않고 끝값으로 놓는다 — 시크가 지나가는 줄과 시크로 닿은 줄(A11).
    // 시크가 살아 있는 동안 부른다(명령이 압축된다). 장면 BGM은 의도만 쌓는다 — start가 맞춘다.
    public void PlayLinePreludeSnapped()
    {
        while (TryPlayNextPreAnchor(snap: true, seekPassThrough: true))
        {
        }
    }

    // 앞 앵커를 차례로 열고, 앵커마다 그 명령이 다 시작되고(AR3 ①) 간격이 찰 때까지(②) 기다린다. 대사창은 닫는다. 넘김 입력은 필요 없다.
    // 입력은 남은 앞 앵커를 서두른다(A12) — 끝값으로 놓이고, 그 줄의 도는 전환도 함께 마무리된다(A13). start부터는 제 속도다.
    // run이 무효가 되면(정지 · 되감기 · 대화 끝) 기다림을 놓는다 — 남은 것은 실행하지 않는다(정지가 버린다).
    public async Awaitable RunLinePreludeAsync(LinePresentationRun run)
    {
        _lineDisplayState.MarkLinePreludeEntered();

        try
        {
            CommandRunScope scope = _scopeProvider.CurrentScope;

            while (run.IsValid)
            {
                bool rapidSkip = _playbackState.IsRapidSkipMode;

                if (!TryPlayNextPreAnchor(snap: rapidSkip || _playbackState.IsStepHurried, seekPassThrough: false))
                    break;

                await _boxPresentation.HideForStageStepAsync(
                    run,
                    immediate: rapidSkip || _playbackState.IsSpeedUpMode);

                while (run.IsValid && IsForegroundPlaying(scope))
                    await Awaitable.NextFrameAsync();

                // AR3 ② — 표지로 연 앞 앵커의 간격(<<gap>>). 서두르거나 빨리 넘기면 없다.
                while (run.IsValid && _inlineCommands.IsGapPending)
                    await Awaitable.NextFrameAsync();
            }

            if (run.IsValid && _playbackState.IsStepHurried)
            {
                // 지금까지는 다음 스텝의 경계가 남은 전환을 마무리했다 — 줄 안에는 그 경계가 없으므로 여기서 한다.
                scope?.CleanupStep(CleanupPolicy.Finish);
                _playbackState.EndStepHurry();
            }
        }
        finally
        {
            _lineDisplayState.MarkLinePreludeExited();
        }
    }

    // 다음 앞 앵커 — 첫 글자 앞의 표지(글의 표지 순서). 접힘과 같은 차례다(LineBeatSchedule.BuildAnchors).
    private bool TryPlayNextPreAnchor(bool snap, bool seekPassThrough)
    {
        if (!_inlineCommands.TryPlayNextPreAnchor())
            return false;

        _stepHead.Settle(snap, seekPassThrough);
        return true;
    }

    // 이 구간을 연 세션이 살아 있고 그 전경이 아직 도는가. 세션이 끝났거나 바뀌었으면 기다릴 것이 없다.
    private bool IsForegroundPlaying(CommandRunScope scope)
    {
        return scope != null
               && ReferenceEquals(scope, _scopeProvider.CurrentScope)
               && !scope.IsCancelled
               && scope.CommandIsPlaying;
    }
}
