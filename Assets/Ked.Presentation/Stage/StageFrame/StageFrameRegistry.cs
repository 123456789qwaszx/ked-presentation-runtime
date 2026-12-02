using System;
using System.Collections.Generic;

/// <summary>
/// 무대 키 → 그 무대의 틀(컷인 창). 무대 리그가 선 무대마다 하나씩이다 — 이미 선 무대는 만들 때, 덮는 화면은 설 때 세우고 사라질 때 잊는다.
/// </summary>
public sealed class StageFrameRegistry
{
    private readonly Dictionary<string, StageCutInSlot> _frames = new(StringComparer.Ordinal);

    private readonly StageRigRegistry _stages;

    /// <summary>그림 팝업 — 화면 위의 그림. 무대의 틀과 같은 수명(조립부터 끝까지)이라 여기 둔다.</summary>
    public PopupLayer Popups { get; }

    public StageFrameRegistry(StageRigRegistry stages)
    {
        _stages = stages;
        Popups = new PopupLayer(stages);

        foreach (StageRigRefs stage in stages.All)
            _frames[stage.StageKey] = StageFrameBuilder.Build(stage);

        stages.OverlayBuilt += stage =>
        {
            StageCutInSlot slot = StageFrameBuilder.Build(stage);
            string stageKey = stage.StageKey;

            // 컷인이 닫히면 그 화면이 사라진다 — 판 · 인물까지(docs/PLAN_overlay-screens.md D6).
            slot.Closed += () => stages.DestroyOverlay(stageKey);

            _frames[stageKey] = slot;
        };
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

    /// <summary>그 화면의 컷인을 닫기 시작한다고 알린다 — 닫는 모션 중에 같은 이름을 다시 부르면 바로 치우고 새로 선다.</summary>
    public void BeginClosing(string stageKey) => _stages.BeginClosing(stageKey);

    /// <summary>장면 경계 — 모든 무대의 틀을 중립으로.</summary>
    public void ResetAll()
    {
        foreach (StageCutInSlot slot in _frames.Values)
            slot.Reset();
    }
}
