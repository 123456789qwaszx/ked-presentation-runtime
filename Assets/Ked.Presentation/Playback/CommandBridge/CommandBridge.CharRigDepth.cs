using Ked.Presentation.Core;
using UnityEngine;

public sealed partial class StageCommandBridge
{
    private const string DefaultDepthDurationToken = "13fr";
    
    #region CharDepth
    // size(slot, depth, [keep_y], dur, ease) — 그 사람의 크기. 깊이 레벨의 Y와 배율을 그대로 놓는다. 무대를 재지 않는다.
    //   레벨 · 라벨   level 커브의 Y와 배율. keep_y면 배율만(Y는 지금 값 그대로)
    //   x배율         배율을 직접(절대값). 레벨이 없어 Y의 근거가 없으므로 Y는 건드리지 않는다
    // 토큰은 코어 SizeToken이 읽는다 — 폴드와 같은 함수다.
    private void EnqueueDepthAtPresetSpec(string roleKey, string depthArg, bool keepY, string durationToken, string easeToken)
    {
        var spec = new SetDepthCommandSpecCharR
        {
            roleKey = roleKey,
            keepY = keepY,
            duration = YarnDurationParser.Parse(durationToken),
        };

        if (SizeToken.TryParseScale(depthArg, out float scale))
        {
            spec.useScale = true;
            spec.scale = scale;
        }
        else if (CharacterDepthPresetParser.TryParseDepthLevel(depthArg, out float level))
        {
            spec.useLevel = true;
            spec.level = level;
        }
        else
        {
            spec.useLevel = false;

            if (!CharacterDepthPresetParser.TryParse(depthArg, out CharacterDepthKey preset))
            {
                Debug.LogWarning(
                    $"[StageCommandBridge] Unknown depth preset '{depthArg}'. " +
                    $"Fallback to '{CharacterDepthKey.Mid}'.");

                preset = CharacterDepthKey.Mid;
            }

            spec.preset = preset;
        }

        EaseKind ease = YarnEaseParser.Parse(easeToken);
        spec.ease = ease;

        Collect(spec);
    }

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

    private void EnqueueDepthResetSpec(string roleKey, float duration, string easeToken)
    {
        EaseKind ease = YarnEaseParser.Parse(easeToken);

        Collect(new SetDepthCommandSpecCharR
        {
            roleKey = roleKey,
            preset = CharacterDepthKey.Mid,
            useLevel = false,
            duration = duration,
            ease = ease
        });
    }
    #endregion
}
