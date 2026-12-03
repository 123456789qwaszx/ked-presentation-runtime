using System;
using System.Collections;
using UnityEngine;

/// <summary>bigcard_open — 네 변이 기운 큰 카드를 흰빛으로 연다(docs/PLAN_cutin.md §5.2).</summary>
[Serializable]
public sealed class CutInBigCardOpenCommandSpec : CommandSpecBase
{
    [Header("Target")]
    [Tooltip("덮는 화면의 이름.")]
    public string stage = "stage01";

    [Header("Card")]
    [Tooltip("바탕 그림 — Resources/Backgrounds의 키. 카드를 빈틈없이 덮는 크기로 선다(마스크 안, 인물 뒤).")]
    public string patternKey;

    [Tooltip("서는 쪽. 자리 · 모양은 프리셋(CutInPresetDBSO)의 큰 카드 네 점이고, 오른쪽은 왼쪽의 거울이다.")]
    public CutInBigCardSide side = CutInBigCardSide.Left;

    [Tooltip("정해진 자리에서 옮기는 만큼(px, y 위). 보통 0이다.")]
    public Vector2 offset;

    [Tooltip("정해진 크기에 곱한다(카드의 가운데가 중심). 보통 1이다.")]
    public float scale = 1f;
}

// 큰 카드는 컷인과 같은 창(StageCutInSlot)에 서는 다른 모양이다 — 네 점 · 바탕을 세우고 흰빛을 걸기만 한다.
// 닫는 것은 bigcard_close(= 흐려져 닫힘, CutInCloseCommand)다 — 닫으면 화면과 안의 것이 함께 사라진다.
public sealed class CutInBigCardOpenCommand : CommandBase
{
    private readonly CutInBigCardOpenCommandSpec _spec;
    private readonly CutInPresetDBSO _preset;
    private readonly StageFrameRegistry _frames;

    private StageCutInSlot _slot;

    public override bool WaitForCompletion => _spec.wait;

    public CutInBigCardOpenCommand(
        CutInBigCardOpenCommandSpec spec,
        CutInPresetDBSO preset,
        StageFrameRegistry frames)
    {
        _spec = spec;
        _preset = preset;
        _frames = frames;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        Prepare(out Vector2 bl, out Vector2 tl, out Vector2 tr, out Vector2 br);

        _slot.PlayBigCardOpen(_preset, bl, tl, tr, br, _spec.scale);

        if (!_spec.wait)
            yield break;

        while (_slot.IsPlayingMotion)
            yield return null;
    }

    protected override void OnSkip()
    {
        Prepare(out Vector2 bl, out Vector2 tl, out Vector2 tr, out Vector2 br);

        _slot.SnapBigCardOpen(_preset, bl, tl, tr, br);
    }

    // 네 점을 풀고 바탕 그림을 세운다. 그림이 없으면 리졸버가 경고하고, 카드는 바탕 없이 열린다.
    private void Prepare(out Vector2 bl, out Vector2 tl, out Vector2 tr, out Vector2 br)
    {
        _slot ??= _frames.CutIn(_spec.stage);

        _preset.GetBigCardCorners(_spec.side, _spec.offset, _spec.scale, out bl, out tl, out tr, out br);

        Sprite pattern = ResourcesSpriteResolver.Resolve(ResourcesSpriteResolver.BackgroundsRoot, _spec.patternKey);

        _slot.SetBigCardPattern(pattern, bl, tl, tr, br);
    }
}
