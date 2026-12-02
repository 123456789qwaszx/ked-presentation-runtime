using UnityEngine;

/// <summary>리그가 설 자리 — 대본이 적은 이름(무대 키)의 리그 공간. 리그는 그 Mount 아래에 서고 공간을 기억한다(CharacterRigRefs.Space).</summary>
public sealed class CharRigSlotResolver
{
    private readonly StageRigRegistry _stages;

    public CharRigSlotResolver(StageRigRegistry stages)
    {
        _stages = stages;
    }

    public RigSpaceRefs Resolve(string stageKey) => _stages.Get(stageKey).Space;
}
