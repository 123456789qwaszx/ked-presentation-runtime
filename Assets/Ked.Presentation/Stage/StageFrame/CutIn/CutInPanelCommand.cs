using System;
using System.Collections;
using UnityEngine;

/// <summary>cutin_panel — 열린 컷인의 판 그림만 바꾼다. 자리 · 배율 · 창 · 마스크는 그대로다.</summary>
[Serializable]
public sealed class CutInPanelCommandSpec : CommandSpecBase
{
    [Tooltip("덮는 화면의 이름.")]
    public string stage = "stage01";

    [Tooltip("판 그림 — Resources/CutInPanels의 키.")]
    public string panelKey;
}

// 판은 덮는 화면의 부품이다(StageCutInSlot) — 선 판의 그림만 갈아 끼운다. 길이가 없다.
public sealed class CutInPanelCommand : CommandBase
{
    private readonly CutInPanelCommandSpec _spec;
    private readonly StageFrameRegistry _frames;

    public CutInPanelCommand(CutInPanelCommandSpec spec, StageFrameRegistry frames)
    {
        _spec = spec;
        _frames = frames;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        Apply();
        yield break;
    }

    protected override void OnSkip() => Apply();

    private void Apply()
    {
        Sprite sprite = ResourcesSpriteResolver.Resolve(CutInPresetDBSO.PanelResourcesRoot, _spec.panelKey);

        if (!_frames.CutIn(_spec.stage).SetPanelSprite(sprite))
            Debug.LogWarning($"[CutInPanelCommand] {_spec.stage}에 선 판이 없거나 판 그림 '{_spec.panelKey}'이 없다 — 건너뛴다.");
    }
}
