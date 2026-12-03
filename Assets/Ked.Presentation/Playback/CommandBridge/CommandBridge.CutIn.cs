using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 컷인 — 덮는 무대 하나를 판 모양으로 띄운다(docs/PLAN_cutin.md).
///
///   cutin_open  {무대=stage01} {판} {x=0u} {y=0u} {배율=1} {모션=cutin_pop_in}  →  CutInOpenCommandSpec(판 그림 · 창 피벗 · 마스크 → 등장)
///   cutin_close {무대=stage01} {모션=cutin_pop_out}                               →  CutInCloseCommandSpec (퇴장 → 마스크 숨김)
///   bigcard_open  {무대=stage01} {바탕} {left|right} {x=0u} {y=0u} {배율=1}        →  CutInBigCardOpenCommandSpec (큰 카드 — 네 변으로 자르고 흰빛으로 연다)
///   bigcard_close {무대=stage01}                                                  →  CutInCloseCommandSpec (흐려져 닫힘)
///   cutin_panel {무대=stage01} {판}                                              →  CutInPanelCommandSpec (열린 채 판 그림만 — 창 · 마스크 · 자리 · 배율은 그대로)
///
/// 모션은 여닫는 모양이다 — 열림 cutin_pop_in(튀어나옴) · cutin_flash_in(흰빛), 닫힘 cutin_pop_out(튀어 닫힘) · cutin_fade_out(흐려짐).
/// 모르는 이름은 경고하고 기본값으로 간다. 폴드(끝 상태)는 모션을 모른다.
///
/// x y는 판 중심 — 무대 중심 기준 u(bg_move와 같은 단위, 1u = 40px). 판은 Resources/CutInPanels의 키.
/// 본 무대(stage00)에는 쓰지 않는다 — 경고하고 건너뛴다(폴드는 Unhandled).
/// 창 안의 인물은 일반 슬롯이다: slot c1 stage01 mid → cast · fade_in → cutin_open.
///
/// 판 그림은 덮는 화면의 부품이다 — 마스크 안, 인물 뒤에 서고(StageCutInSlot.SetPanel) 마스크가 판과 인물을 함께 자른다.
/// 리그가 아니라서 슬롯 키가 없다. 닫으면 화면과 함께 사라진다(docs/PLAN_overlay-screens.md). 코어는 컷인 표(CutIns)로 안다.
/// </summary>
public sealed partial class StageCommandBridge
{
    public const string CutInPopInMotion = "cutin_pop_in";
    public const string CutInFlashInMotion = "cutin_flash_in";
    public const string CutInPopOutMotion = "cutin_pop_out";
    public const string CutInFadeOutMotion = "cutin_fade_out";

    private void EnqueueCutInOpenSpec(string stage, string panelKey, string xToken, string yToken, float scale, string motion = null)
    {
        string stageKey = StageKeyParser.ParseStage(stage);

        if (StageRoles.Of(stageKey) == StageRole.Main)
        {
            Debug.LogWarning($"[StageCommandBridge] <<cutin_open>> 본 무대({stageKey})에는 컷인을 열 수 없다 — 덮는 무대(stage01 · stage02)에 쓴다. 건너뛴다.");
            return;
        }

        if (string.IsNullOrWhiteSpace(panelKey))
        {
            Debug.LogWarning("[StageCommandBridge] <<cutin_open>>에 판 키가 없다. 건너뛴다.");
            return;
        }

        if (!(scale > 0f))
        {
            Debug.LogWarning($"[StageCommandBridge] <<cutin_open>> 배율은 0보다 커야 한다 ({scale}). 1로 간다.");
            scale = 1f;
        }

        Vector2 center = new(ParseSignedUnit(xToken), ParseSignedUnit(yToken));

        Collect(new CutInOpenCommandSpec
        {
            stage = stageKey,
            panelKey = panelKey.Trim(),
            center = center,
            scale = scale,
            motion = ParseCutInOpenMotion(motion),
        });
    }

    private static CutInOpenMotion ParseCutInOpenMotion(string token)
    {
        switch ((token ?? "").Trim().ToLowerInvariant())
        {
            case "":
            case CutInPopInMotion:
                return CutInOpenMotion.PopIn;

            case CutInFlashInMotion:
                return CutInOpenMotion.FlashIn;

            default:
                Debug.LogWarning($"[StageCommandBridge] <<cutin_open>> 모르는 모션 '{token}' — {CutInPopInMotion} · {CutInFlashInMotion} 중 하나다. {CutInPopInMotion}으로 간다.");
                return CutInOpenMotion.PopIn;
        }
    }

    private static CutInCloseMotion ParseCutInCloseMotion(string token)
    {
        switch ((token ?? "").Trim().ToLowerInvariant())
        {
            case "":
            case CutInPopOutMotion:
                return CutInCloseMotion.PopOut;

            case CutInFadeOutMotion:
                return CutInCloseMotion.FadeOut;

            default:
                Debug.LogWarning($"[StageCommandBridge] <<cutin_close>> 모르는 모션 '{token}' — {CutInPopOutMotion} · {CutInFadeOutMotion} 중 하나다. {CutInPopOutMotion}으로 간다.");
                return CutInCloseMotion.PopOut;
        }
    }

    private void EnqueueCutInCloseSpec(string stage, string motion = null)
    {
        string stageKey = StageKeyParser.ParseStage(stage);

        if (StageRoles.Of(stageKey) == StageRole.Main)
        {
            Debug.LogWarning($"[StageCommandBridge] <<cutin_close>> 본 무대({stageKey})에는 컷인이 없다. 건너뛴다.");
            return;
        }

        Collect(new CutInCloseCommandSpec { stage = stageKey, motion = ParseCutInCloseMotion(motion) });
    }

    // bigcard_open — 큰 카드. 자리 · 모양은 프리셋이 들고, 대본은 쪽만 고른다. x y는 그 자리에서 옮기는 만큼, 배율은 그 크기에 곱한다.
    private void EnqueueBigCardOpenSpec(string stage, string patternKey, string sideToken, string xToken, string yToken, float scale)
    {
        string stageKey = StageKeyParser.ParseStage(stage);

        if (StageRoles.Of(stageKey) == StageRole.Main)
        {
            Debug.LogWarning($"[StageCommandBridge] <<bigcard_open>> 본 무대({stageKey})에는 큰 카드를 열 수 없다 — 덮는 화면에 쓴다. 건너뛴다.");
            return;
        }

        if (string.IsNullOrWhiteSpace(patternKey))
        {
            Debug.LogWarning("[StageCommandBridge] <<bigcard_open>>에 바탕 그림 키가 없다. 건너뛴다.");
            return;
        }

        CutInBigCardSide side;

        switch ((sideToken ?? "").Trim().ToLowerInvariant())
        {
            case "left":
                side = CutInBigCardSide.Left;
                break;

            case "right":
                side = CutInBigCardSide.Right;
                break;

            default:
                Debug.LogWarning($"[StageCommandBridge] <<bigcard_open>> 쪽은 left · right 중 하나다 ('{sideToken}'). 건너뛴다.");
                return;
        }

        if (!(scale > 0f))
        {
            Debug.LogWarning($"[StageCommandBridge] <<bigcard_open>> 배율은 0보다 커야 한다 ({scale}). 1로 간다.");
            scale = 1f;
        }

        Collect(new CutInBigCardOpenCommandSpec
        {
            stage = stageKey,
            patternKey = patternKey.Trim(),
            side = side,
            offset = new Vector2(ParseSignedUnit(xToken), ParseSignedUnit(yToken)),
            scale = scale,
        });
    }

    private void EnqueueCutInPanelSpec(string stage, string panelKey)
    {
        string stageKey = StageKeyParser.ParseStage(stage);

        if (StageRoles.Of(stageKey) == StageRole.Main)
        {
            Debug.LogWarning($"[StageCommandBridge] <<cutin_panel>> 본 무대({stageKey})에는 컷인이 없다. 건너뛴다.");
            return;
        }

        if (string.IsNullOrWhiteSpace(panelKey))
        {
            Debug.LogWarning("[StageCommandBridge] <<cutin_panel>>에 판 키가 없다. 건너뛴다.");
            return;
        }

        // 판은 덮는 화면의 부품이다(cutin_open이 세운다) — 열린 채 그 그림만 바꾼다. 바로 바뀐다(길이가 없다).
        // 열지 않은 화면에 쓰면 런타임은 경고하고 건너뛴다 — 폴드도 그때 Unhandled다(StageReducer.ApplyCutInPanel).
        Collect(new CutInPanelCommandSpec
        {
            stage = stageKey,
            panelKey = panelKey.Trim(),
        });
    }
}
