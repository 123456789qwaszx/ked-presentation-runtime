using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 대본의 무대 키 · 슬롯의 처음 깊이. 별칭 표는 2026-11-05에 걷었다
/// (옛 PresentationStageKeyParser · PresentationCommandKeyParser에 서로 다른 별칭 집합이 둘 있었다).
///
/// 무대 키는 문자열 그대로다. 있는 무대인지는 StageRigRegistry가 꺼낼 때 판정한다(없으면 예외).
/// 처음 깊이는 숫자(level 눈금)다 — 층과 자리 라벨은 걷었다(docs/PLAN_slot-depth.md).
/// 읽는 것은 코어 DepthLevelLabels.TryParseSlotDepth라 폴드와 같은 값을 낸다.
/// </summary>
public static class StageKeyParser
{
    // 무대를 생략하면 본 무대(StageRoles).
    public const string DefaultStage = StageRoles.MainStageKey;

    public static string ParseStage(string raw)
    {
        string s = (raw ?? string.Empty).Trim().ToLowerInvariant();

        return s.Length == 0 ? DefaultStage : s;
    }

    /// <summary>슬롯의 처음 깊이. 생략하면 fallback. 읽지 못하면 데이터 오류다 — 경고하고 fallback으로 간다.</summary>
    public static float ParseSlotDepth(string raw, float fallback)
    {
        if (DepthLevelLabels.TryParseSlotDepth(raw, fallback, out float level))
            return level;

        Debug.LogWarning($"[StageKeyParser] 처음 깊이 '{raw}'를 읽지 못한다 — 숫자(level 눈금 0 ~ 20)를 적는다. {fallback}으로 간다.");

        return level;
    }
}
