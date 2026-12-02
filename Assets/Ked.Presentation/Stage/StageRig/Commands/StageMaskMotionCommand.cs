using System.Collections;
using Ked.Presentation.Core;
using UnityEngine;

[System.Serializable]
public sealed class StageMaskMotionCommandSpec : CommandSpecBase
{
    [Header("Target")]
    public string stage = "stage01";

    [Header("Preset")]
    [Tooltip("StageMaskMotionPresetDBSO entry key. ex) hstrip_open, hstrip_in, iris_in")]
    public string presetKey = StageMaskMotionPresetDBSO.DefaultPresetKey;

    [Header("Tween Override")]
    [Tooltip("음수이면 preset의 duration을 사용합니다. 0이면 즉시 커밋.")]
    public float durationOverride = -1f;

    [Header("Overlay")]
    [Tooltip("insert_close — 모션이 끝나면 그 덮는 화면을 부순다(안의 리그까지). 본 무대에는 뜻이 없다.")]
    public bool closesScreen;
}

// stage_mask — 프리셋을 골라 무대 슬롯에 모션을 걸기만 한다. 모션은 슬롯이 소유한다(StageMaskSlot.PlayMotion).
// 틀(컷인 창)을 모른다 — 컷인 판 · 팝업 그림은 무대 안의 리그라 마스크가 함께 자른다(stage-frame.md §4).
public sealed class StageMaskMotionCommand : CommandBase
{
    private readonly StageMaskMotionCommandSpec _spec;
    private readonly StageMaskMotionPresetDBSO _presetDb;
    private readonly StageRigRegistry _stages;

    private StageMaskMotionPresetDBSO.Entry _entry;
    private float _duration;
    private StageMaskSlot _slot;

    private bool _resolveAttempted;

    public override bool WaitForCompletion => _spec.wait;

    public StageMaskMotionCommand(
        StageMaskMotionCommandSpec spec,
        StageMaskMotionPresetDBSO presetDb,
        StageRigRegistry stages)
    {
        _spec = spec;
        _presetDb = presetDb;
        _stages = stages;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        if (!_resolveAttempted)
            ResolveRefs();

        if (_spec.closesScreen)
        {
            // 닫는 모션이 끝나면 화면이 사라진다 — 기다리지 않는 줄이어도(모션이 슬롯의 것이라) 끝에서 부순다.
            string stageKey = _spec.stage;
            StageRigRegistry stages = _stages;

            stages.BeginClosing(stageKey);
            _slot.PlayMotion(_entry, _duration, () => stages.DestroyOverlay(stageKey));
        }
        else
        {
            _slot.PlayMotion(_entry, _duration);
        }

        if (!_spec.wait)
            yield break;

        while (_slot.IsPlayingMotion)
            yield return null;
    }

    protected override void OnSkip()
    {
        if (!_resolveAttempted)
            ResolveRefs();

        _slot.SnapMotionEnd(_entry);

        if (_spec.closesScreen)
            _stages.DestroyOverlay(_spec.stage);
    }

    private void ResolveRefs()
    {
        _resolveAttempted = true;

        _entry = ResolvePresetEntry();
        _duration = _spec.durationOverride >= 0f
            ? _spec.durationOverride
            : _entry.duration;

        _slot = _stages.Get(_spec.stage).Mask;
    }

    private StageMaskMotionPresetDBSO.Entry ResolvePresetEntry()
    {
        if (_presetDb.TryGet(_spec.presetKey, out StageMaskMotionPresetDBSO.Entry entry))
        {
            return entry;
        }

        Debug.LogWarning(
            $"[StageMaskMotionCommand] Stage mask preset not found. " +
            $"presetKey='{_spec.presetKey}'. Using fallback.");

        if (_presetDb.TryGet(StageMaskMotionPresetDBSO.DefaultPresetKey, out entry))
        {
            return entry;
        }

        return BuildHardcodedFallbackEntry();
    }

    private static StageMaskMotionPresetDBSO.Entry BuildHardcodedFallbackEntry()
    {
        return new StageMaskMotionPresetDBSO.Entry
        {
            key = "fallback",
            kind = StageMaskKind.HorizontalStrip,
            fromOffset = Vector2.zero,
            toOffset = Vector2.zero,
            animateStripHeight = true,
            fromStripHeightPixels = 0f,
            stripHeightPixels = 360f,
            horizontalBleedPixels = 96f,
            showEdge = true,
            edgeMode = StageMaskEdgeMode.Both,
            edgeColor = new Color(1f, 1f, 1f, 0.82f),
            edgeThickness = 4f,
            hideEdgeOnComplete = false,
            duration = 0.45f,
            ease = EaseKind.OutCubic,
            rubberMode = StageMaskRubberMode.None,
            irisAspect = 1f,
            irisSegments = 64,
        };
    }
}
