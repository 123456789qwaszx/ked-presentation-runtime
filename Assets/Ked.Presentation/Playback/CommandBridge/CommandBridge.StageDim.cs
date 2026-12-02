using Ked.Presentation.Core;
using UnityEngine;

public sealed partial class StageCommandBridge
{
    // 어둡게 — 리그마다 검정을 곱한다(docs/PLAN_slot-depth.md D14). 이징을 적지 않으면 Linear.
    //   <<stage_dim all 세기 [길이] [이징] [무대]>>   그 무대에 선 리그 전부
    //   <<dim 슬롯 세기 [길이] [이징]>>               리그 하나 — 배경만 어둡게는 배경 슬롯에 적는다
    // 층을 골라 어둡게 하던 것(stage_dim far …)은 층과 함께 걷었다.
    private void EnqueueStageDimSpec(
        StageCommand c,
        string stageKey,
        string scopeKey,
        string amountToken,
        string durationToken,
        string easeToken)
    {
        if (!string.Equals((scopeKey ?? "").Trim(), "all", System.StringComparison.OrdinalIgnoreCase))
        {
            Debug.LogWarning($"[StageCommandBridge] <<{c.Name} {scopeKey}>> 층을 골라 어둡게 하는 것은 걷었다. 건너뛴다 — 무대 전부는 all, 리그 하나는 <<dim 슬롯 세기>>.");
            return;
        }

        if (!TryParseDimAmount(c, amountToken, out float amount))
            return;

        Collect(new StageDimCommandSpec
        {
            stage = StageKeyParser.ParseStage(stageKey),
            amount = amount,
            duration = YarnDurationParser.Parse(durationToken),
            ease = YarnEaseParser.Parse(easeToken, EaseKind.Linear),
        });
    }

    private void EnqueueSlotDimSpec(
        StageCommand c,
        string roleKey,
        string amountToken,
        string durationToken,
        string easeToken)
    {
        if (!TryParseDimAmount(c, amountToken, out float amount))
            return;

        Collect(new SlotDimCommandSpecCharR
        {
            roleKey = roleKey,
            amount = amount,
            duration = YarnDurationParser.Parse(durationToken),
            ease = YarnEaseParser.Parse(easeToken, EaseKind.Linear),
        });
    }

    private static bool TryParseDimAmount(StageCommand c, string amountToken, out float amount)
    {
        if (amountToken != null && YarnNumberParser.TryParseFloat(amountToken, out amount))
        {
            amount = Mathf.Clamp01(amount);
            return true;
        }

        amount = 0f;
        Debug.LogWarning($"[StageCommandBridge] <<{c.Name}>> 세기가 없거나 숫자가 아니다 ('{amountToken}'). 건너뛴다 — 걷으려면 0을 적는다.");
        return false;
    }

    private void EnqueueStageDimResetSpec(string durationToken, string easeToken)
    {
        Collect(new StageDimCommandSpec
        {
            resetAll = true,
            amount = 0f,
            duration = YarnDurationParser.Parse(durationToken),
            ease = YarnEaseParser.Parse(easeToken, EaseKind.Linear),
        });
    }
}
