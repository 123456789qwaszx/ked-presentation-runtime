using System;
using System.Collections.Generic;

/// <summary>
/// 무대 키 → 그 무대의 틀(컷인 창). 무대 리그가 선 무대마다 하나씩이다 — 이미 선 무대는 만들 때, 덮는 화면은 설 때 세우고 사라질 때 잊는다.
/// </summary>
public sealed class StageFrameRegistry
{
    private readonly Dictionary<string, StageCutInSlot> _frames = new(StringComparer.Ordinal);

    private readonly StageRigRegistry _stages;

    public StageFrameRegistry(StageRigRegistry stages)
    {
        _stages = stages;

        foreach (StageRigRefs stage in stages.All)
            _frames[stage.StageKey] = StageFrameBuilder.Build(stage);

        stages.OverlayBuilt += stage => _frames[stage.StageKey] = StageFrameBuilder.Build(stage);
        stages.OverlayDestroyed += stageKey =>
        {
            if (_frames.TryGetValue(stageKey, out StageCutInSlot slot))
                slot.Reset();

            _frames.Remove(stageKey);
        };
    }

    public StageCutInSlot CutIn(string stageKey)
    {
        // 아직 서지 않은 덮는 화면이면 여기서 선다(무대 장부가 세우고 위의 구독이 틀을 묶는다).
        _stages.Get(stageKey);

        return _frames.TryGetValue(stageKey, out StageCutInSlot slot)
            ? slot
            : throw new InvalidOperationException($"[StageFrameRegistry] 무대 '{stageKey}'의 틀이 없다.");
    }

    /// <summary>장면 경계 — 모든 무대의 틀을 중립으로.</summary>
    public void ResetAll()
    {
        foreach (StageCutInSlot slot in _frames.Values)
            slot.Reset();
    }
}
