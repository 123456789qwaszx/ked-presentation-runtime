using Ked.Presentation.Core;
public sealed partial class StageCommandBridge
{
    private void EnqueuePlayBgmSpec(string clipKey, string fadeDurationToken)
        => Collect(new PlayBgmCommandSpec
        {
            clipKey = clipKey,
            fadeDuration = YarnDurationParser.Parse(fadeDurationToken)
        });

    private void EnqueueStopBgmSpec(string fadeDurationToken)
        => Collect(new StopBgmCommandSpec
        {
            fadeDuration = YarnDurationParser.Parse(fadeDurationToken)
        });

    private void EnqueuePlaySfxSpec(string clipKey)
        => Collect(new PlaySfxCommandSpec { clipKey = clipKey });

    private void EnqueueStopAllSfxSpec()
        => Collect(new StopAllSfxCommandSpec());

    private void EnqueuePlayVoiceSpec(string clipKey)
        => Collect(new PlayVoiceCommandSpec { clipKey = clipKey });

    private void EnqueueStopVoiceSpec()
        => Collect(new StopVoiceCommandSpec());
}