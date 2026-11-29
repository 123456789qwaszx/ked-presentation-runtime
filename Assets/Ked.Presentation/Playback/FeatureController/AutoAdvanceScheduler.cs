using System;
using System.Threading;
using TMPro;
using UnityEngine;
using Yarn.Unity;

// 자동 진행 — 글이 다 보이면 대기 시간을 재고 다음 줄로 넘긴다. 타자기가 글을 보이는 동안 부르는 쪽 하나다(ILineRevealHandler).
public sealed class AutoAdvanceScheduler : MonoBehaviour, ILineRevealHandler
{
    private PlaybackRuntimeState _playbackSettings;
    private DialogueAdvanceDispatcher _dialogueAdvanceDispatcher;
    private LineVoiceController _lineVoice;
    private Func<double> _getNow;

    private double _nextAutoAdvanceAt = double.PositiveInfinity;

    public void Initialize(
        PlaybackRuntimeState playbackState,
        DialogueAdvanceDispatcher dialogueAdvanceDispatcher,
        LineVoiceController lineVoice,
        Func<double> getNow)
    {
        _playbackSettings = playbackState;
        _dialogueAdvanceDispatcher = dialogueAdvanceDispatcher;
        _lineVoice = lineVoice;
        _getNow = getNow;
        Disarm();
    }

    public void OnPrepareForLine(string text, TMP_Text view) { }

    public void OnLineDisplayBegin(string text, TMP_Text view)
    {
        Disarm();
    }

    public YarnTask OnCharacterWillAppear(
        int currentCharacterIndex,
        string text,
        CancellationToken cancellationToken)
    {
        return YarnTask.CompletedTask;
    }

    public void OnLineDisplayComplete()
    {
        ArmAutoAdvance();
    }

    public void OnLineWillDismiss() { }

    public void Tick()
    {
        if (_dialogueAdvanceDispatcher == null || _getNow == null)
            return;

        // 줄의 보이스가 흐르는 동안은 미룬다 — 보이스가 끝난 뒤부터 같은 지연을 센다.
        if (_lineVoice != null && _lineVoice.IsPlaying)
        {
            ArmAutoAdvance();
            return;
        }

        if (_getNow() < _nextAutoAdvanceAt)
            return;

        // dispatch 실행 전 예약.
        // 하지만 dispatch가 no-op이면(표시 중인 라인 뷰가 없어 hurry-up이 무시되는 경우)
        // 사전에 예약된 것을 활용 해 Auto 복구.
        ArmAutoAdvance();
        _dialogueAdvanceDispatcher.DispatchAutoAdvance();
    }

    public void ResetAutoAdvanceTimer()
    {
        ArmAutoAdvance();
    }

    // #auto 줄 — 자동 진행의 켜짐 · 대기와 무관하게 바로 넘긴다. 막혔으면 false(Tick이 다음 프레임에 다시).
    public bool TryDispatchLineAutoAdvance()
    {
        return _dialogueAdvanceDispatcher != null &&
               _dialogueAdvanceDispatcher.TryDispatchLineAutoAdvance();
    }

    private void ArmAutoAdvance()
    {
        if (_playbackSettings == null || _getNow == null)
        {
            Disarm();
            return;
        }

        _nextAutoAdvanceAt = _getNow() + _playbackSettings.AutoAdvanceDelay;
    }

    private void Disarm()
    {
        _nextAutoAdvanceAt = double.PositiveInfinity;
    }
}