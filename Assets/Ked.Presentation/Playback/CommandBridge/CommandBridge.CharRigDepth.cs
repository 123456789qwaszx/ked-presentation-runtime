using Ked.Presentation.Core;
using UnityEngine;

public sealed partial class StageCommandBridge
{
    private const string DefaultDepthDurationToken = "13fr";
    
    #region CharDepth
    // depth(slot, 레벨·라벨, dur, ease) — 슬롯의 깊이 숫자를 바꾼다. x배율 · keep_y는 받지 않는다(깊이가 아니다).
    // 토큰은 코어 DepthLevelLabels.TryParseLevel이 읽는다 — 폴드(StageReducer.ApplyDepth)와 같은 함수다.
    private void EnqueueSlotDepthSpec(string roleKey, string depthArg, string durationToken, string easeToken)
    {
        if (!DepthLevelLabels.TryParseLevel(depthArg, out float level))
        {
            Debug.LogWarning(
                $"[StageCommandBridge] <<depth>> 깊이 '{depthArg}'을 모른다 — 숫자 레벨이거나 라벨(far · back · mid · front · close)이다. 건너뛴다.");
            return;
        }

        Collect(new DepthCommandSpecCharR
        {
            roleKey = roleKey,
            level = level,
            duration = YarnDurationParser.Parse(durationToken),
            ease = YarnEaseParser.Parse(easeToken),
        });
    }

    #endregion
}
