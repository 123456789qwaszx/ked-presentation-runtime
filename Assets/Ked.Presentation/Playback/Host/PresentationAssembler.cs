using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 씬에 준비한 부품으로 한 게임의 연출을 조립한다. 화면 전환은 IPresentationView가,
/// 다음 재생 단위의 선택은 호출자가 Runtime.AttachHost로 등록할 호스트가 담당한다.
/// </summary>
public static class PresentationAssembler
{
    public static AssembledPresentation Assemble(
        PresentationBindings bindings,
        StageEquivalenceHarness harness = null,
        string dialogueFolder = null)
    {
        if (bindings == null)
            throw new ArgumentNullException(nameof(bindings));
        bindings.Validate();

        PortraitFramePresetDBSO fallback = null;
        LinePresentationHost lineHost = null;
        try
        {
            if (bindings.PortraitFrame == null)
            {
                Debug.LogWarning(
                    "[연출 조립] 초상 프리셋(PortraitFramePresetDBSO)이 연결되지 않았다. 코드 기본값으로 연다 — " +
                    "Create › Ked › Presentation › Portrait Frame Preset으로 에셋을 만들어 조립에 연결하면 재생 중에 고친 값이 남는다.");
                fallback = ScriptableObject.CreateInstance<PortraitFramePresetDBSO>();
            }

            return Build(bindings, harness, dialogueFolder, fallback, out lineHost);
        }
        catch
        {
            lineHost?.Dispose();
            if (fallback != null)
                UnityEngine.Object.Destroy(fallback);
            throw;
        }
    }

    private static AssembledPresentation Build(
        PresentationBindings b, StageEquivalenceHarness harness, string dialogueFolder,
        PortraitFramePresetDBSO fallback, out LinePresentationHost lineHost)
    {
        var state = new PlaybackRuntimeState();
        var clock = new PlaybackClock();
        var display = new LineDisplayState(clock);
        var history = new RollbackHistory();
        var backlog = new BacklogRecorder();
        var seek = new SeekState();
        var advance = new DialogueAdvanceDispatcher();
        var episodeSkip = new EpisodeSkipController();
        b.Typewriter.UseClock(clock);

        // 본 무대와 촬영소를 먼저 세운다. 덮는 화면은 대본이 호출할 때 생성한다.
        var stage = new PresentationStage();
        var rigs = new StageRigRegistry(new StageRigBuilder()) { OverlayMount = b.StageMount };
        rigs.Build(b.StageMount, StageRoles.MainStageKey);
        var frames = new StageFrameRegistry(rigs);
        var portrait = PortraitStudio.Build(rigs, stage, b.FocusTuning,
            b.StageMount.GetComponentInParent<Canvas>(), fallback != null ? fallback : b.PortraitFrame);
        var shot = new PresentationShotResponseSystem(rigs, stage.characterRigs,
            LayerProfileCurve.DefaultByLevel.WithStrength(b.DepthResponseStrength));
        var effects = EnsureScreenEffectRig(b.ScreenEffectMount);
        b.StageReady?.Invoke(rigs);
        b.Audio.Initialize(clock);

        // 명령을 만드는 쪽과 재생하는 쪽이 같은 리그와 압축 정책을 쓴다.
        var dim = new RigDimSystem(rigs, stage.characterRigs);
        var characters = new CharacterRigCommandFactory(stage, new CharRigSlotResolver(rigs),
            new CharacterRigBuilder(), new PortraitResolver(), b.Roles, b.VisualFocus,
            b.DepthTuning, shot, dim);
        var emojiBuilder = new EmojiRigBuilder();
        var locators = new EmojiLocatorSystem(stage, b.EmojiLocators, b.EmojiDefaultRootSpace);
        var emojiPlayback = new EmojiPlaybackSystem(emojiBuilder, locators);
        var emojis = new EmojiRigCommandFactory(stage, emojiBuilder, b.Emojis, emojiPlayback, locators);

        b.Executor.Initialize(new CompositeCommandFactory(
            characters,
            emojis,
            new ShotResponseCommandFactory(shot),
            new PresentationControlCommandFactory(stage),
            new AudioCommandFactory(b.Audio),
            new StageRigCommandFactory(b.StageMask, rigs),
            new StageFrameCommandFactory(frames, b.CutIn),
            new ScreenEffectCommandFactory(effects, b.Flash, b.Noise, b.Vignette, b.Cover)));

        var scope = new PresentationScopeSession(b.Executor, new PlaybackCompressionPolicy(state, seek));
        var playback = new CommandPlaybackDriver(b.Executor, scope);
        var surface = new DialogueSurfaceState();
        var box = CreateDialogueBox(b, surface, portrait);
        if (b.Popup == null)
            Debug.LogWarning(
                "[연출 조립] 그림 팝업 프리셋(PopupPresetDBSO)이 연결되지 않았다. 코드 기본값(배율 0.91 · 0.45초 · 0.3초)으로 연다 — " +
                "Create › Ked › Presentation › Popup Preset으로 에셋을 만들어 조립에 연결하면 런타임에서 편집할 수 있다.");
        var bridge = new StageCommandBridge(b.RigPrefab, b.Motions, b.Popup);
        bridge.Bind(stage, box);

        // 글 없는 앞 앵커와 타자기 글자 위치에서 여는 명령 모두 같은 트랙을 쓴다.
        var boundary = new LineBoundary(backlog, history);
        var hurry = new LineHurrySpeedController(b.Typewriter);
        var voice = new LineVoiceController(b.Audio.Voice);
        var bgm = new SceneBgmController(b.Audio.Bgm);
        var step = new StepHead(playback, state, voice, bgm);
        var inline = new InlineCommandTrack(bridge, playback, scope, state, clock);
        var prelude = new StageStepFlow(step, inline, display, box, state, scope);
        var lines = new LinePresentationFlow(boundary, display, seek, box, b.Typewriter, step, prelude, inline, hurry);
        lines.CapturePreviewState = new PreviewStageCapture(stage, shot, dim, effects).Capture;
        lineHost = new LinePresentationHost(lines, state);
        b.Typewriter.RevealHandlers = new List<ILineRevealHandler> { b.AutoAdvance, inline };

        // 에피소드를 재생한 인스턴스가 줄 넘김과 도구의 줄 찾기도 맡는다.
        var episodes = new EpisodeScriptRunner(b.Scripts, lineHost, bridge);
        var scene = new ScenePresentation(episodes, b.View, history, lineHost, shot, effects, rigs,
            dim, frames, b.Audio, bgm, stage, surface, box, scope, episodeSkip, seek);

        b.AutoAdvance.Initialize(state, advance, voice, () => Time.unscaledTimeAsDouble);
        var rapidSkip = new RapidSkipController(advance);
        episodeSkip.Initialize(advance);
        clock.SetRate(PlaybackClock.NormalRate);
        var features = new PlaybackFeatureController(state, clock, display, seek, b.Typewriter,
            backlog, b.AutoAdvance, rapidSkip, episodeSkip, history, voice);
        advance.Initialize(new AdvanceGate(state, seek, scope), episodes, display, state);

        if (harness != null)
            harness.Initialize(history, episodes, scope, stage, shot, rigs, advance,
                b.Motions, b.Emojis, dialogueFolder);

        var runtime = new PresentationRuntime(scene, features, advance, lines, history, backlog, b.Input);
        return new AssembledPresentation(runtime, state, clock, episodes, stage, characters.SlotDepth,
            history, lineHost, box, bridge, emojis, emojiPlayback, fallback);
    }

    private static DialogueBoxPresentationController CreateDialogueBox(
        PresentationBindings b, DialogueSurfaceState state, PortraitStudio portrait)
    {
        var surfaces = new LineSurfaceTable(new DialogueBoxSurface(b.DialogueBox, state, b.Layouts, portrait));
        if (b.Stack != null)
            surfaces.Register(DialogueBoxKind.Stack, new StackSurface(b.Stack));
        if (b.Messenger != null)
            surfaces.Register(DialogueBoxKind.Messenger, new MessengerSurface(b.Messenger));

        return new DialogueBoxPresentationController(new DialogueBoxCurrentState(), surfaces, state, b.Speakers);
    }

    private static ScreenEffectRig EnsureScreenEffectRig(RectTransform mount)
    {
        var effects = mount.GetComponentInChildren<ScreenEffectRig>(true);
        if (effects == null)
        {
            RectTransform root = new ScreenEffectRigBuilder().BuildRigRoot();
            root.SetParent(mount, false);
            if (!root.TryGetComponent(out effects))
                effects = root.gameObject.AddComponent<ScreenEffectRig>();
        }

        effects.Initialize();
        return effects;
    }
}
