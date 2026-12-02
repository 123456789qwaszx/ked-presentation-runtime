using Ked.Presentation.Core;
using UnityEngine;

public sealed partial class StageCommandBridge
{
    // <<stage_mask 프리셋 [무대=stage01] [시간]>> — 프리셋은 StageMaskMotionPresetDB의 키
    // (slant_in/out · hstrip_open/close/in/out · vstrip_open/close/in/out · band_in/out · iris_in/out ·
    // shutter_close/open · daze_close/open · strip_cover/clear).
    // 시간이 비면 override 없음 — 프리셋 자체 duration을 쓴다.
    //
    // stage_mask는 마스크만 움직인다 — 틀(컷인 창)을 모른다. 컷인 판 · 팝업 그림은 무대 안의 리그라 마스크가 함께 자른다
    // (docs/PLAN_stage-visibility.md §3.1). 열린 컷인 위의 stage_mask는 컷인을 연 채로 둔다 — 뒤의 cutin_close가 정리한다.
    private void EnqueueStageMaskMotionPresetSpec(
        string presetKey,
        string stage,
        string durationToken)
    {
        if (string.IsNullOrWhiteSpace(presetKey))
        {
            Debug.LogWarning("[StageCommandBridge] <<stage_mask>>에 프리셋이 없다. 건너뛴다.");
            return;
        }

        Collect(new StageMaskMotionCommandSpec
        {
            stage = StageKeyParser.ParseStage(stage),
            presetKey = StageMaskMotionPresetDBSO.NormalizeKey(presetKey),
            durationOverride = string.IsNullOrEmpty(durationToken)
                ? -1f
                : YarnDurationParser.Parse(durationToken)
        });
    }

    // <<insert_open 이름 전환프리셋 [시간]>> · <<insert_close 이름 전환프리셋 [시간]>> — 덮는 화면 하나를 마스크 전환으로 여닫는다.
    // stage_mask와 같은 모션이다. 다른 것은 뜻이다: 닫는 쪽은 모션 끝에 그 화면을 부순다(안에 선 슬롯까지).
    // 이름은 대본이 짓는다 — 본 무대(생략 포함)에는 쓰지 않는다.
    private void EnqueueInsertSpec(string command, string screen, string presetKey, string durationToken, bool closes)
    {
        string stageKey = StageKeyParser.ParseStage(screen);

        if (string.IsNullOrWhiteSpace(screen) || Ked.Presentation.Core.StageRoles.Of(stageKey) == Ked.Presentation.Core.StageRole.Main)
        {
            Debug.LogWarning($"[StageCommandBridge] <<{command}>>에는 덮는 화면의 이름을 적는다 — 본 무대에는 쓰지 않는다. 건너뛴다.");
            return;
        }

        if (string.IsNullOrWhiteSpace(presetKey))
        {
            Debug.LogWarning($"[StageCommandBridge] <<{command}>>에 전환 프리셋이 없다. 건너뛴다.");
            return;
        }

        Collect(new StageMaskMotionCommandSpec
        {
            stage = stageKey,
            presetKey = StageMaskMotionPresetDBSO.NormalizeKey(presetKey),
            durationOverride = string.IsNullOrEmpty(durationToken)
                ? -1f
                : YarnDurationParser.Parse(durationToken),
            closesScreen = closes,
        });
    }

    private void EnqueueStageMaskClearSpec()
    {
        // 무대 전부 — 무대 집합은 조립이 정하므로 파서가 열거하지 않는다.
        Collect(new StageMaskClearCommandSpec
        {
            allStages = true,
            mode = StageMaskClearMode.UnmaskedFullVisible,
            hideEdge = true
        });
    }
}