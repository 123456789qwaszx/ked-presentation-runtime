using System;
using UnityEngine;

/// <summary>
/// 씬 하나에 조립한 연출과 그 수명. 게임은 Runtime에 호스트를 한 번 붙이고 프레임마다 Tick을 호출한다.
/// </summary>
public sealed class AssembledPresentation : IDisposable
{
    public PresentationRuntime Runtime { get; }
    public PlaybackRuntimeState State { get; }
    public PlaybackClock Clock { get; }
    public EpisodeScriptRunner Episodes { get; }
    public PresentationStage Stage { get; }
    public SlotDepthSystem SlotDepth { get; }
    public PlaybackToolServices Tools { get; }
    public int VisibleCharacters => _dialogueBox.LineTextTarget?.maxVisibleCharacters ?? -1;

    private readonly LinePresentationHost _lineHost;
    private readonly DialogueBoxPresentationController _dialogueBox;
    private readonly StageCommandBridge _bridge;
    private readonly EmojiRigCommandFactory _emojiFactory;
    private readonly EmojiPlaybackSystem _emojiPlayback;
    private readonly PortraitFramePresetDBSO _ownedPortraitFrame;
    private bool _disposed;

    internal AssembledPresentation(
        PresentationRuntime runtime, PlaybackRuntimeState state, PlaybackClock clock,
        EpisodeScriptRunner episodes, PresentationStage stage, SlotDepthSystem slotDepth,
        RollbackHistory history, LinePresentationHost lineHost,
        DialogueBoxPresentationController dialogueBox, StageCommandBridge bridge,
        EmojiRigCommandFactory emojiFactory, EmojiPlaybackSystem emojiPlayback,
        PortraitFramePresetDBSO ownedPortraitFrame)
    {
        Runtime = runtime;
        State = state;
        Clock = clock;
        Episodes = episodes;
        Stage = stage;
        SlotDepth = slotDepth;
        Tools = new PlaybackToolServices(episodes, episodes, runtime.AdvanceDispatcher, runtime.LineFlow, history);
        _lineHost = lineHost;
        _dialogueBox = dialogueBox;
        _bridge = bridge;
        _emojiFactory = emojiFactory;
        _emojiPlayback = emojiPlayback;
        _ownedPortraitFrame = ownedPortraitFrame;
    }

    // 실시간 시크 중에는 저작 도구가 시각을 정한다.
    public void Tick(float unscaledSeconds, float maximumSeconds)
    {
        if (_disposed || State.IsTimePreview)
            return;

        Clock.AdvanceFrame(unscaledSeconds, maximumSeconds);
        CommandTweens.Tick(Clock.DeltaTime);
        _emojiPlayback.Tick(Clock.DeltaTime);
    }

    public void UseMotions(MotionLibrary motions) => _bridge.UseMotions(motions);
    public void UseEmojis(EmojiLibrary emojis) => _emojiFactory.UseLibrary(emojis);

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        Clock.SetRate(PlaybackClock.NormalRate);
        if (Runtime.LineFlow.PreviewTimeUs != null)
            CommandTweens.StopAll();
        _lineHost.Dispose();
        if (_ownedPortraitFrame != null)
            UnityEngine.Object.Destroy(_ownedPortraitFrame);
    }
}
