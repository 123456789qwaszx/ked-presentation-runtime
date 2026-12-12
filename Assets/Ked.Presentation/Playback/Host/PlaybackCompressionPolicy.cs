using System;

/// <summary>
/// VN 재생 상태를 실행기의 압축 정책으로 변환한다.
/// 빨리 넘기기, 시크, 서두른 스텝은 실행 압축으로 처리한다.
/// 재생 속도 증가는 타자기 출력 속도에만 적용되므로 관여하지 않는다.
/// </summary>
[Serializable]
public sealed class PlaybackCompressionPolicy : ICommandCompressionPolicy
{
    private readonly PlaybackRuntimeState _playback;
    private readonly ISeekStateQuery _seek;

    public PlaybackCompressionPolicy(PlaybackRuntimeState playback, ISeekStateQuery seek)
    {
        _playback = playback;
        _seek = seek;
    }

    public bool ShouldCompress =>
        (_playback != null && (_playback.IsRapidSkipMode || _playback.IsStepHurried)) ||
        (_seek != null && _seek.IsSeekingActive);
}