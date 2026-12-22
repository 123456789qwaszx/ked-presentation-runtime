using System;
using UnityEngine;

/// <summary>
/// 씬과 프로젝트에서 준비해 주는 연출 입력. 필드의 직렬화와 에셋 수명은 각 템플릿이 관리한다.
/// </summary>
public sealed class PresentationBindings
{
    // 씬
    public RectTransform StageMount;
    public RectTransform ScreenEffectMount;
    public AudioSystem Audio;
    public CommandExecutor Executor;
    public EllipsisBreathTypewriter Typewriter;
    public AutoAdvanceScheduler AutoAdvance;
    public AdvanceInputPoller Input;

    // 화면. Stack · Messenger는 전용 화면이 없으면 대사창을 사용한다.
    public IPresentationView View;
    public IPresentationDialogueBoxView DialogueBox;
    public IPresentationStackView Stack;
    public IPresentationMessengerView Messenger;
    public DialogueSurfaceLayoutPresetDBSO Layouts;
    public DialogueSpeakerPresentationPolicyDBSO Speakers;

    // 프로젝트. 다시 읽을 때 대본과 인물 표는 같은 인스턴스의 내용을 갱신한다.
    public ScriptCatalog Scripts;
    public RoleAnchorTuningDBSO Roles;
    public EmojiLocatorTuningDBSO EmojiLocators;
    public MotionLibrary Motions = MotionLibrary.Empty;
    public EmojiLibrary Emojis = EmojiLibrary.Empty;

    // 리그 및 프리셋
    public RectTransform RigPrefab;
    public CharacterFocusTuningDBSO FocusTuning;
    public CharacterVisualFocusPresetDBSO VisualFocus;
    public CharacterDepthTuningSO DepthTuning;
    public float DepthResponseStrength = 1f;
    public Vector2 EmojiDefaultRootSpace = new(0f, 800f);
    public PortraitFramePresetDBSO PortraitFrame;
    public PopupPresetDBSO Popup;
    public CutInPresetDBSO CutIn;
    public StageMaskMotionPresetDBSO StageMask;
    public ScreenFlashPresetDBSO Flash;
    public ScreenNoisePresetDBSO Noise;
    public ScreenVignettePresetDBSO Vignette;
    public ScreenCoverPresetDBSO Cover;

    // 무대를 만든 직후 격자 등 템플릿의 보조 뷰를 연결할 수 있다.
    public Action<StageRigRegistry> StageReady;

    internal void Validate()
    {
        Require(StageMount, nameof(StageMount));
        Require(ScreenEffectMount, nameof(ScreenEffectMount));
        Require(Audio, nameof(Audio));
        Require(Executor, nameof(Executor));
        Require(Typewriter, nameof(Typewriter));
        Require(AutoAdvance, nameof(AutoAdvance));
        Require(Input, nameof(Input));
        Require(View, nameof(View));
        Require(DialogueBox, nameof(DialogueBox));
        Require(Layouts, nameof(Layouts));
        Require(Scripts, nameof(Scripts));
        Require(FocusTuning, nameof(FocusTuning));
        Require(Roles, nameof(Roles));
        Require(VisualFocus, nameof(VisualFocus));
        Require(DepthTuning, nameof(DepthTuning));
    }

    private static void Require(object value, string name)
    {
        if (value == null || (value is UnityEngine.Object obj && obj == null))
            throw new ArgumentException($"[연출 조립] {name} 연결이 필요하다.", name);
    }
}
