using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class PlaybackFeatureController
{
    private readonly PlaybackRuntimeState _playbackState;
    private readonly PlaybackClock _clock;

    private readonly EllipsisBreathTypewriter _typewriter;
    private readonly LineDisplayState _lineDisplayState;
    private readonly SeekState _seekState;

    private readonly BacklogRecorder _backlogRecorder;
    private readonly AutoAdvanceScheduler _autoAdvanceScheduler;
    private readonly RapidSkipController _rapidSkipController;
    private readonly RollbackHistory _rollbackController;
    private readonly EpisodeSkipController _episodeSkipController;
    private readonly LineVoiceController _lineVoice;

    private bool _speedUpToggled;
    private bool _speedUpHeld;
    private bool _rapidSkipHeld;

    private bool IsAuto => _playbackState.IsAutoMode;

    private bool LineFullyShown => _lineDisplayState.IsLineFullyShown;

    public IReadOnlyList<DialogueLogEntry> Backlogs => _backlogRecorder.Entries;

    public PlaybackFeatureController(
        PlaybackRuntimeState playbackState,
        PlaybackClock clock,
        LineDisplayState lineDisplayState,
        SeekState seekState,
        EllipsisBreathTypewriter ellipsisBreathTypewriter,
        BacklogRecorder backlogRecorder,
        AutoAdvanceScheduler autoAdvanceScheduler,
        RapidSkipController rapidSkipController,
        EpisodeSkipController episodeSkipController,
        RollbackHistory rollbackController,
        LineVoiceController lineVoice)
    {
        _playbackState = playbackState;
        _clock = clock;
        _lineDisplayState = lineDisplayState;
        _seekState = seekState;
        _typewriter = ellipsisBreathTypewriter;

        _backlogRecorder = backlogRecorder;
        _autoAdvanceScheduler = autoAdvanceScheduler;
        _rapidSkipController = rapidSkipController;
        _episodeSkipController = episodeSkipController;

        _rollbackController = rollbackController;
        _lineVoice = lineVoice;

        ApplySpeedUpModeState();
        ApplyRapidSkipState();
    }

    public bool IsTimePreview => _playbackState.IsTimePreview;

    public void SetTimePreview(bool enabled)
    {
        DisablePlaybackModifiers();
        _episodeSkipController.Reset();
        _playbackState.IsTimePreview = enabled;
    }

    public Func<bool> AllowRapidSkip { get; set; }
    public Action<string> BeforeReplayVoice { get; set; }
    public bool SkippingEpisode => _episodeSkipController.IsActive;

    public void Tick()
    {
        if (IsTimePreview)
            return;

        // #auto 줄은 자동 진행보다 먼저 — 켜져 있지 않아도, 대기 없이 넘긴다. 막히면(연출 명령 · 시크) 다음 프레임에 다시.
        // #auto=길이면 줄이 들어온 때부터 그 머무름이 지나야 넘긴다. 머무는 동안의 클릭 · 빨리 넘기기는 제 길로 넘긴다.
        if (LineFullyShown && _lineDisplayState.IsLineAutoAdvancePending)
        {
            if (_lineDisplayState.IsLineAutoHoldElapsed && _autoAdvanceScheduler.TryDispatchLineAutoAdvance())
                _lineDisplayState.ConsumeLineAutoAdvance();
        }
        else if (IsAuto && LineFullyShown)
        {
            _autoAdvanceScheduler.Tick();
        }

        // 배속은 타자기 속도만 바꾼다. 자동 진행의 마감 시각을 매 프레임 미루지 않는다.
        if (_rapidSkipHeld && AllowRapidSkip?.Invoke() == false)
            EndRapidSkip();

        _rapidSkipController.Tick();
        _episodeSkipController.Tick();
    }

    public void ToggleAuto()
    {
        if (IsTimePreview)
            return;

        bool next = !IsAuto;

        _playbackState.SetAutoModeEnabled(next);

        if (next && LineFullyShown)
            _autoAdvanceScheduler.ResetAutoAdvanceTimer();
    }

    public void ToggleSpeedUpMode()
    {
        if (IsTimePreview)
            return;

        _speedUpToggled = !_speedUpToggled;
        ApplySpeedUpModeState();
    }

    public void BeginSpeedUpMode()
    {
        if (IsTimePreview)
            return;

        _speedUpHeld = true;
        ApplySpeedUpModeState();
    }

    public void EndSpeedUpMode()
    {
        _speedUpHeld = false;
        ApplySpeedUpModeState();
    }

    // 빠르게 재생 배속을 바꾼다. 켜져 있으면 바로 적용된다(범위는 ApplySpeedUpModeState가 맞춘다).
    public void SetSpeedUpMultiplier(float multiplier)
    {
        _playbackState.PlaybackSettings.speedupModeMultiplier = multiplier;
        ApplySpeedUpModeState();
    }

    // 느린 배속 — 재생의 시계를 늦춰 연출 · 글 · 줄의 간격 · 이모지를 같은 비율로 늘여 본다(docs/PLAN_playback-clock.md).
    // 빠르게 재생과는 다른 장치다: 그쪽은 글을 빨리 내고 연출을 바로 넘긴다. 둘은 함께 켜지지 않는다 — 한쪽을 켜면 다른 쪽이 꺼진다.
    // 되감기 · 지금 줄 다시 재생은 배율을 지킨다 — 느리게 켜 둔 채 같은 줄을 거듭 본다.
    public float PlaybackRate => _clock.Rate;

    // 누를 때마다 보통 → 보기의 차례대로(PlaybackSettings.slowRateChoices) → 보통.
    public void CycleSlowRate()
    {
        if (IsTimePreview)
            return;

        float[] choices = _playbackState.PlaybackSettings.slowRateChoices;
        float next = PlaybackClock.NormalRate;

        if (choices != null)
        {
            // 지금 배율보다 느린 첫 보기. 없으면(가장 느린 보기였다) 보통으로 돌아간다.
            for (int i = 0; i < choices.Length; i++)
            {
                if (choices[i] < _clock.Rate - 0.001f)
                {
                    next = choices[i];
                    break;
                }
            }
        }

        SetPlaybackRate(next);
    }

    public void SetPlaybackRate(float rate)
    {
        _clock.SetRate(rate);

        if (_clock.IsSlowed)
        {
            _speedUpToggled = false;
            _speedUpHeld = false;
            ApplySpeedUpModeState();
        }

        Debug.Log(_clock.IsSlowed
            ? $"[재생] 느린 배속 {_clock.Rate:0.##}"
            : "[재생] 보통 배속");
    }

    public void BeginRapidSkip()
    {
        if (IsTimePreview)
            return;

        if (AllowRapidSkip?.Invoke() == false) return;
        _rapidSkipHeld = true;
        ApplyRapidSkipState();
    }

    public void EndRapidSkip()
    {
        _rapidSkipHeld = false;
        ApplyRapidSkipState();
    }

    public bool RequestRollbackOneStep()
    {
        if (IsTimePreview || _seekState.IsSeeking)
            return false;

        if (!_rollbackController.GetRollbackPoint(out RollbackPoint target))
            return false;

        return RequestRollbackTo(target);
    }

    // 지금 줄 다시 재생 — 되감기와 같은 길이고 표적만 지금 줄이다.
    // 무대가 이 줄 직전의 상태로 서고, 이 줄이 처음부터(대사창이 열리기 전의 연출부터) 다시 돈다.
    // 고친 연출을 그 자리에서 다시 볼 때 쓴다(docs/PLAN_author-asset-reload.md 3단계).
    public bool RequestReplayCurrentLine()
    {
        if (IsTimePreview || _seekState.IsSeeking)
            return false;

        if (!_rollbackController.GetCurrentPoint(out RollbackPoint target))
            return false;

        // 되감기와 다른 점은 하나 — 닿은 줄의 앞 앵커를 끝값으로 놓지 않고 제 속도로 다시 돌린다(A11의 "도구의 기능").
        return RequestRollbackTo(target, playsTargetPrelude: true);
    }

    // 백로그 다시 듣기 — 장면을 가리지 않는다. 시크 중에는 막는다(시크가 끝나며 보이스를 다시 정한다).
    public bool CanReplayVoice(in DialogueLogEntry entry) =>
        !IsTimePreview && !_seekState.IsSeeking && !string.IsNullOrWhiteSpace(entry.voiceKey);

    public bool ReplayVoice(in DialogueLogEntry entry)
    {
        if (!CanReplayVoice(entry)) return false;
        BeforeReplayVoice?.Invoke(entry.lineId);
        return _lineVoice.Replay(entry.voiceKey);
    }

    public bool IsVoiceReplaying => _lineVoice.IsReplaying;

    public void StopVoiceReplay() => _lineVoice.StopReplay();

    // 백점프
    // 현재 장면 항목만.
    // 이전 장면 항목은 그 장면의 루트에서만 시작할 수 있는데,
    // 그것은 되감기가 아니라 확정된(Committed) 장면을 다시 여는 일이라 여기 기전이 아님. (false 반환 및 다른 곳에서 처리.)
    public bool CanJumpTo(in DialogueLogEntry entry) =>
        !IsTimePreview && !_seekState.IsSeeking && TryResolveJumpTarget(entry, out _);

    // 현재 줄이나 시크 중인 줄을 과거 장면으로 오인하지 않도록 경계를 직접 검사한다.
    // 확정된 장면을 복원할 수 있는지는 템플릿의 진행 시스템이 판단한다.
    public bool CanRequestPastSceneJump(in DialogueLogEntry entry) =>
        !IsTimePreview && !_seekState.IsSeeking && !_backlogRecorder.IsInCurrentScene(entry);

    public bool RequestBacklogJump(in DialogueLogEntry entry)
    {
        if (IsTimePreview || _seekState.IsSeeking)
            return false;

        if (!TryResolveJumpTarget(entry, out RollbackPoint target))
        {
            Debug.Log(
                _backlogRecorder.IsInCurrentScene(entry)
                    ? "[백로그] 지금 라인으로는 되돌아갈 것이 없다."
                    : "[백로그] 이전 장면의 라인 — 장면 루트 점프는 아직 없다.");
            return false;
        }

        return RequestRollbackTo(target);
    }

    // 항목 → 롤백 포인트. 순번 - 장면 시작 = historyIndex. 마지막 포인트(지금 라인)는 표적이 아니다.
    private bool TryResolveJumpTarget(in DialogueLogEntry entry, out RollbackPoint target)
    {
        target = default;

        int historyIndex = _backlogRecorder.GetCurrentSceneHistoryIndex(entry);

        if (historyIndex < 0 || historyIndex >= _rollbackController.LastHistoryIndex)
            return false;

        if (!_rollbackController.TryGetRollbackPoint(historyIndex, out target))
            return false;

        // 두 좌표계가 어긋났다면(있어서는 안 된다) 엉뚱한 라인으로 가느니 거부한다.
        return string.Equals(target.lineId, entry.lineId, StringComparison.Ordinal);
    }

    // 되감기의 본체. 표적을 정한 뒤의 순서는 한 걸음 롤백과 백점프가 같다.
    private bool RequestRollbackTo(in RollbackPoint target, bool playsTargetPrelude = false)
    {
        // 리플레이를 여는 쪽(장면 루프)이 표적 뒤의 진행 선택 기록을 정리하는 데 사용.
        _rollbackController.MarkRollbackTarget(target);

        // 백로그는 세션 연속 - 지우고 다시 쌓는 게 아니라 표적 뒤 꼬리만 걷는다.
        // 리플레이 패스스루는 백로그를 다시 적지 않으므로(LineRecordPolicy) 표적까지의 기록이 그대로 남는다.
        _backlogRecorder.TruncateFromEnd(_rollbackController.CountPointsAfter(target));

        _rollbackController.ClearRollbackPoints();
        _seekState.Begin(new SeekTarget(SeekKind.Rollback, target.lineId, target.occurrence, playsTargetPrelude));

        DisablePlaybackModifiers();

        _autoAdvanceScheduler.ResetAutoAdvanceTimer();

        return true;
    }

    private void DisablePlaybackModifiers()
    {
        _playbackState.SetAutoModeEnabled(false);

        _speedUpToggled = false;
        _speedUpHeld = false;
        _rapidSkipHeld = false;

        _rapidSkipController.SetHeld(false);

        ApplySpeedUpModeState();
        ApplyRapidSkipState();

        _autoAdvanceScheduler.ResetAutoAdvanceTimer();
    }

    private void ApplySpeedUpModeState()
    {
        bool speedUp = _speedUpToggled || _speedUpHeld;

        float multiplier = 1f;

        if (speedUp)
        {
            multiplier = Mathf.Clamp(
                _playbackState.PlaybackSettings.speedupModeMultiplier,
                _playbackState.PlaybackSettings.speedupModeMinMultiplier,
                _playbackState.PlaybackSettings.speedupModeMaxMultiplier);
        }

        // 빠르게 재생을 켜면 느린 배속은 꺼진다. 끄는 쪽(되감기 · 건너뛰기)은 배율을 건드리지 않는다.
        if (speedUp && _clock.IsSlowed)
            SetPlaybackRate(PlaybackClock.NormalRate);

        _playbackState.SetSpeedUpModeEnabled(speedUp);

        _typewriter.SetSpeedMultiplier(multiplier);
    }

    private void ApplyRapidSkipState()
    {
        _playbackState.SetRapidSkipModeEnabled(_rapidSkipHeld);
        _rapidSkipController.SetHeld(_rapidSkipHeld);
    }
    
    public bool RequestSkipCurrentEpisode()
    {
        if (IsTimePreview || _seekState.IsSeeking)
            return false;

        if (!_episodeSkipController.Request())
            return false;

        DisablePlaybackModifiers();

        // 건너뛰기는 남은 에피소드를 지나가는 일이다 — 느리게 볼 것이 없다.
        if (_clock.IsSlowed)
            SetPlaybackRate(PlaybackClock.NormalRate);

        return true;
    }
}