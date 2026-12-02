using UnityEngine;

/// <summary>리그가 설 무대 — 리그는 그 무대의 RigMount(카메라 리그의 가장 안쪽) 아래에 서고 무대를 기억한다(CharacterRigRefs.Stage).</summary>
public sealed class CharRigSlotResolver
{
    private readonly StageRigRegistry _stages;

    public CharRigSlotResolver(StageRigRegistry stages)
    {
        _stages = stages;
    }

    public StageRigRefs Resolve(string stageKey) => _stages.Get(stageKey);
}
