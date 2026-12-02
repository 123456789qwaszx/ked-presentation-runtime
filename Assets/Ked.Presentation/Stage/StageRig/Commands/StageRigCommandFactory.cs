using System;

// 무대 리그의 커맨드 — 마스크(stage_mask · stage_mask_reset)(stage-rig.md). 어둡게(stage_dim)는 리그의 것이다 — CharacterRigCommandFactory.
// 틀(컷인 창)을 모른다 — 마스크만 움직인다. 컷인 판 · 팝업 그림은 무대 안의 리그라 마스크가 함께 자른다(stage-frame.md §4).
public sealed class StageRigCommandFactory : INodeCommandFactory
{
    private readonly StageMaskMotionPresetDBSO _stageMaskMotionPresetDb;
    private readonly StageRigRegistry _stages;

    public StageRigCommandFactory(
        StageMaskMotionPresetDBSO stageMaskMotionPresetDb,
        StageRigRegistry stages)
    {
        _stageMaskMotionPresetDb = stageMaskMotionPresetDb ? stageMaskMotionPresetDb : throw new ArgumentNullException(nameof(stageMaskMotionPresetDb));
        _stages = stages ?? throw new ArgumentNullException(nameof(stages));
    }

    public bool TryCreate(CommandSpecBase spec, out ISequenceCommand command)
    {
        command = spec switch
        {
            // 마스크 — 무대를 어디까지 보여 줄지(stage-rig.md §2.5)
            StageMaskMotionCommandSpec s => new StageMaskMotionCommand(s, _stageMaskMotionPresetDb, _stages),
            StageMaskClearCommandSpec s => new StageMaskClearCommand(s, _stages),

            _ => null
        };

        return command != null;
    }
}
