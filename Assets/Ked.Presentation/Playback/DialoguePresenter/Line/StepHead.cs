using Ked.Presentation.Core;

public sealed class StepHead
{
    private readonly CommandPlaybackDriver _playbackDriver; // 명령 실행 단위 관리
    private readonly PlaybackRuntimeState _playbackState;   // 재생 상태 관리
    private readonly LineVoiceController _lineVoice;        // 대사 보이스 관리
    private readonly SceneBgmController _sceneBgm;          // 장면 BGM 관리

    public StepHead(
        CommandPlaybackDriver playbackDriver,
        PlaybackRuntimeState playbackState,
        LineVoiceController lineVoice,
        SceneBgmController sceneBgm)
    {
        _playbackDriver = playbackDriver;
        _playbackState = playbackState;
        _lineVoice = lineVoice;
        _sceneBgm = sceneBgm;
    }

    public string FindVoiceKey(EpisodeLine line) => LineVoiceController.FindLineVoiceKey(line.Anchors);

    public void Enter()
    {
        _playbackState.EndStepHurry(); // 이전 줄의 서두르기 종료.
        _lineVoice.EndPreviousLine();  // 이전 줄의 보이스 종료.
        _playbackDriver.BeginUnit();   // 새로운 실행 단위 시작.
    }

    public void Settle(bool seekPassThrough)
    {
        // 장면 BGM 상태 동기화
        if (!seekPassThrough)
            _sceneBgm.SettleAfterLineHead();
    }
}
