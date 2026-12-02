using System;

public sealed class CharacterRigCommandFactory : INodeCommandFactory
{
    private readonly PresentationStage _stage;
    private readonly CharRigSlotResolver _rigSlotResolver;
    private readonly CharacterRigBuilder _rigBuilder;
    private readonly PortraitResolver _portraitResolver;

    private readonly RoleAnchorTuningDBSO _roleTuningDb;

    private readonly CharacterVisualFocusPresetDBSO _characterVisualFocusPresetDb;
    
    private readonly CharacterDepthTuningSO _characterDepthTuning;

    // 샷 시스템 — 리그가 새로 서거나 깊이가 바뀌면 그 리그의 카메라 반응을 다시 쓰게 한다.
    private readonly PresentationShotResponseSystem _shotResponse;

    // 슬롯의 깊이 — depth 커맨드가 숫자를 넘기고, 이 시스템이 화면(크기 · Y · 카메라 반응)을 푼다.
    private readonly SlotDepthSystem _slotDepth;

    // 그리는 차례 — 깊이 순. 리그가 설 때와 깊이가 바뀔 때 맞춘다.
    private readonly RigDrawOrder _drawOrder;

    /// <summary>슬롯의 깊이 시스템 — 편집기의 깊이 리그 도구가 조립을 거쳐 꺼낸다(IDepthRigSource).</summary>
    public SlotDepthSystem SlotDepth => _slotDepth;

    // 어둡게 — dim · stage_dim이 의도를 넘기고, 이 시스템이 리그마다 밝기를 쓴다.
    private readonly RigDimSystem _rigDim;

    public CharacterRigCommandFactory(
        PresentationStage stage,
        CharRigSlotResolver charRigSlotResolver,
        CharacterRigBuilder charRigBuilder,
        PortraitResolver portraitResolver,
        RoleAnchorTuningDBSO roleTuningDb,
        CharacterVisualFocusPresetDBSO characterVisualFocusPresetDb,
        CharacterDepthTuningSO characterDepthTuning,
        PresentationShotResponseSystem shotResponse,
        RigDimSystem rigDim)
    {
        _stage = stage ?? throw new ArgumentNullException(nameof(stage));
        _rigSlotResolver = charRigSlotResolver ?? throw new ArgumentNullException(nameof(charRigSlotResolver));
        _rigBuilder = charRigBuilder ?? throw new ArgumentNullException(nameof(charRigBuilder));
        _portraitResolver = portraitResolver ?? throw new ArgumentNullException(nameof(portraitResolver));
        _roleTuningDb = roleTuningDb ? roleTuningDb : throw new ArgumentNullException(nameof(roleTuningDb));
        _characterVisualFocusPresetDb = characterVisualFocusPresetDb ? characterVisualFocusPresetDb : throw new ArgumentNullException(nameof(characterVisualFocusPresetDb));
        _characterDepthTuning = characterDepthTuning ? characterDepthTuning : throw new ArgumentNullException(nameof(characterDepthTuning));
        _shotResponse = shotResponse ?? throw new ArgumentNullException(nameof(shotResponse));
        _drawOrder = new RigDrawOrder(_stage.characterRigs);
        _slotDepth = new SlotDepthSystem(_characterDepthTuning, _shotResponse, _drawOrder);
        _rigDim = rigDim ?? throw new ArgumentNullException(nameof(rigDim));
    }

    public bool TryCreate(CommandSpecBase spec, out ISequenceCommand command)
    {
        command = spec switch
        {
            null => null,

            // Setup / Casting
            SetupCharRigCommandSpec s => new SetupCharRigCommand(_stage, _rigSlotResolver, _rigBuilder, _shotResponse, _rigDim, _drawOrder, s),
            CastCharacterCommandSpec s => new CastCharacterCommand(_stage, s),
            SetPortraitPoseCommandSpecCharR s => new SetPortraitPoseCommandCharR(_stage, s),

            // Layout / Base State
            SetAnchorCommandSpecCharR s => new SetAnchorCommandCharR(_stage, s, _roleTuningDb),
            ApplyTrackOffsetCommandSpecCharR s => new ApplyTrackOffsetCommandCharR(_stage, s),
            MirrorCharacterCommandSpecCharR s => new MirrorCharacterCommandCharR(_stage, s),

            SetDepthCommandSpecCharR s => new SetDepthCommandCharR(_stage, s, _characterDepthTuning),
            DepthCommandSpecCharR s => new DepthCommandCharR(_stage, s, _slotDepth),

            // Visibility / Root Layers
            FadeCommandSpecCharR s => new FadeCommandCharR(_stage, s),

            // Basic Transform
            MoveByCommandSpecCharR s => new MoveByCommandCharR(_stage, s),
            ScaleToCommandSpecCharR s => new ScaleToCommandCharR(_stage, s),
            RotateToCommandSpecCharR s => new RotateToCommandCharR(_stage, s),
            MotionCommandSpecCharR s => new MotionCommandCharR(_stage, s),
            SetPortraitSpriteCommandSpecCharR s => new SetPortraitSpriteCommandCharR(_stage, s, _portraitResolver),
            SetEmotionPortraitWipeCommandSpecCharR s => new SetEmotionPortraitWipeCommandCharR(_stage, s, _portraitResolver),

            // Visual State
            SetSpriteCommandSpecCharR s => new SetSpriteCommandCharR(_stage, s),
            
            CharVisualFocusCommandSpecCharR s => new CharVisualFocusCommandCharR(_stage, s, _characterVisualFocusPresetDb),

            // 어둡게 — 슬롯 하나(dim) · 무대의 리그 전부(stage_dim all)
            SlotDimCommandSpecCharR s => new SlotDimCommandCharR(_stage, s, _rigDim),
            StageDimCommandSpec s => new StageDimCommand(s, _rigDim),

            _ => null
        };

        return command != null;
    }
}