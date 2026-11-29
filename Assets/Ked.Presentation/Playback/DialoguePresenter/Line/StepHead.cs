using Ked.Presentation.Core;

// 줄의 머리 — 줄에 들어서고, 앵커의 명령 묶음을 실행한 뒤를 맞춘다.
//   Enter → (앵커마다 InlineCommandTrack이 명령을 실행 → Settle)
public sealed class StepHead
{
    private readonly CommandPlaybackDriver _playbackDriver;
    private readonly PlaybackRuntimeState _playbackState;
    private readonly LineVoiceController _lineVoice;
    private readonly SceneBgmController _sceneBgm;
    private readonly RigBlurIntentSystem _rigBlur;

    public StepHead(
        CommandPlaybackDriver playbackDriver,
        PlaybackRuntimeState playbackState,
        LineVoiceController lineVoice,
        SceneBgmController sceneBgm,
        RigBlurIntentSystem rigBlur)
    {
        _playbackDriver = playbackDriver;
        _playbackState = playbackState;
        _lineVoice = lineVoice;
        _sceneBgm = sceneBgm;
        _rigBlur = rigBlur;
    }

    // 이 줄이 낼 보이스의 키 — start 앵커의 명령에서 읽는다.
    public string FindVoiceKey(EpisodeLine line) => LineVoiceController.FindLineVoiceKey(line.Anchors);

    // 줄에 들어선다 — 앞 줄의 서두르기와 보이스가 여기서 끝난다.
    // 이 줄이 처음 실행하는 묶음이 실행기의 스텝을 연다 — 앞 단위의 남은 전환을 마무리하는 경계는 여기 하나다(A13).
    public void Enter()
    {
        // 앞 스텝의 서두르기는 여기서 끝난다 — 이 단위의 명령은 제 속도로 돈다.
        _playbackState.EndStepHurry();

        // 앞 줄의 보이스는 여기서 끝난다. 이 줄의 보이스는 start의 명령이 낸다.
        _lineVoice.EndPreviousLine();

        _playbackDriver.BeginUnit();
    }

    // 묶음 하나를 실행한 뒤 — 줄의 앞 앵커 · start가 열린 뒤.
    public void Settle(bool snap, bool seekPassThrough)
    {
        // 블러 의도는 명령이 다 돈 뒤 살아 있는 리그에 다시 맞춘다 — 그 사이 등장한 리그, size로 바뀐 깊이, cast가 따라간다.
        // 커맨드가 끝값으로 놓인 스텝은 블러도 Snap한다. 시크 통과도 건너뛰지 않는다 —
        // 도착 줄에서 밀린 변화가 한꺼번에 트윈으로 보이지 않게.
        _rigBlur.Reconcile(snap);

        // 장면 BGM은 압축이 아닌 스텝의 명령이 다 돈 뒤에 맞춘다.
        if (!seekPassThrough)
            _sceneBgm.SettleAfterLineHead();
    }
}
