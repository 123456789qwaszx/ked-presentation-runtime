using System;
using System.Collections.Generic;
using Ked.Presentation.Core;

public sealed partial class StageCommandBridge
{
    private delegate void Handler(StageCommand c);

    // ── 커맨드 표 — 대본의 커맨드 이름 → 부를 함수. 인자 자리와 생략값이 전부 여기 있다 ──────
    // 커맨드 하나를 더하려면 여기에 한 줄, CommandBridge.<영역>.cs에 함수 하나를 적는다.
    //   c.Arg(0)            대본에 쓴 첫째 인자(글자 그대로). 꼭 적어야 하는 칸
    //   c.Arg(2, "0.4s")    셋째 인자 — 적지 않으면 "0.4s"
    //   Float(c, 1, 1f)     둘째 인자를 숫자로 — 적지 않으면 1
    // 대본의 <<at 앵커 명령 …>>이 이 표를 지난다(CommandBridge.cs의 TryParseInline).
    //
    // 정본만 둔다. 같은 일을 인자 하나만 고정해 다시 부르는 이름(slotNN · bg_slotNN ·
    // place_* · size_<라벨> · stage_mask_<프리셋>)은 두지 않는다 —
    // 대본은 저작 툴(ked-story-compositor)이 내고, 툴은 정본만 낸다. 변형은 이름이 아니라 인자로 받는다.
    // 예외: char_visual_<효과> 일곱 — 캐릭터 비주얼은 커맨드 이름에서 어떤 효과인지 드러나야 한다(일반형 char_visual도 남김).
    private Dictionary<string, Handler> BuildTable() => new(StringComparer.Ordinal)
    {
        ["pause"] = c => EnqueueWaitSpec(c.Arg(0)),
        ["actor"] = c => EnqueuePresentationActorAliasSpec(c.Arg(0), c.Arg(1)),
        ["slot"] = c => EnqueueSetupCharRigSpec(c.Arg(0), c.Arg(1, "stage00"), c.Arg(2, "mid")),
        ["cast"] = c => EnqueueCastCharacterSpec(c.Arg(0), c.Arg(1), c.Arg(2, "a"), c.Arg(3, "1")),
        ["pose"] = c => EnqueueSetPortraitPoseSpec(c.Arg(0), c.Arg(1)),
        ["face"] = c => EnqueueSetPortraitFaceSpec(c.Arg(0), c.Arg(1)),
        ["face_swap"] = c => EnqueueSetEmotionPortraitWipeSpec(c.Arg(0), c.Arg(1), c.Arg(2, "13fr")),
        ["mirror"] = c => EnqueueMirrorSetSpec(c.Arg(0), c.Arg(1, "")),
        ["rotate_by"] = c => EnqueueRotateBySpec(c.Arg(0), Float(c, 1, 0f), c.Arg(2, "0.4s"), c.Arg(3, "")),
        ["move_reset"] = c => EnqueueMoveResetSpec(c.Arg(0), c.Arg(1, "0.4s")),
        ["rotate_reset"] = c => EnqueueRotateResetSpec(c.Arg(0), c.Arg(1, "0.4s"), c.Arg(2, "")),
        // motion 슬롯 이름 [relative|absolute] [flip] [길이 배율] [세기 배율] — 낱말은 적었을 때만 자리를 차지한다(MotionPlayToken).
        ["motion"] = c => EnqueueMotionSpec(c),
        ["emoji"] = c => EnqueueSetEmojiSpec(c.Arg(0), c.Arg(1), c.Arg(2, "")),
        ["emoji_off"] = c => EnqueueClearEmojiSpec(c.Arg(0), c.Arg(1, "")),
        // shot — 값 인자(zoom · x · y · n · 도)에는 생략값이 없다. 빠지면 그 줄은 실행하지 않는다(CommandBridge.ShotResponse).
        ["shot_zoom"] = c => EnqueueShotZoomSpec(c, c.Arg(0), c.Arg(1, "0.45s"), c.Arg(2, "")),
        ["shot_pan"] = c => EnqueueShotPanSpec(c, c.Arg(0), c.Arg(1), c.Arg(2, "0.45s"), c.Arg(3, "")),
        ["shot_focus"] = c => EnqueueShotFocusSpec(c, c.Arg(0), c.Arg(1), c.Arg(2, "0.45s"), c.Arg(3, "")),
        ["shot_track"] = c => EnqueueShotTrackSpec(c, c.Arg(0), c.Arg(1), c.Arg(2, "0.45s"), c.Arg(3, "")),
        ["shot_dolly"] = c => EnqueueShotDollySpec(c, c.Arg(0), c.Arg(1, "0.45s"), c.Arg(2, "")),
        ["shot_roll"] = c => EnqueueShotRollSpec(c, c.Arg(0), c.Arg(1, "0.45s"), c.Arg(2, "")),
        ["shot_reset"] = c => EnqueueShotResetSpec(all: false, c.Arg(0, "0.3s"), c.Arg(1, "")),
        ["shot_reset_all"] = c => EnqueueShotResetSpec(all: true, c.Arg(0, "0.3s"), c.Arg(1, "")),
        ["shot_shake"] = c => EnqueueShotShakeSpec(c.Arg(0), Float(c, 1, 1f)),
        // 리그의 세 덩어리(docs/PLAN_rig-layers.md §4) — 전부 절대값이다. 거리 · 각도 · 배율의 생략값은 0 · 1.
        // move_by · slide_in · slide_out은 걷었다(docs/PLAN_move-axes.md M4 · M9) — 별칭을 두지 않는다. 모르는 명령이다.
        ["place"] = c => EnqueuePlaceSpec(c.Arg(0), c.Arg(1, "0u"), c.Arg(2, "0u"), c.Arg(3, "0.4s"), c.Arg(4, "")),
        // 슬롯의 움직임 — 본래 자리 위에서 상대값으로 쌓는다(docs/PLAN_move-axes.md §4). 거리에는 생략값이 없다.
        ["left"] = c => EnqueueSlotMoveSpec(c, c.Arg(0), c.Arg(1), c.Arg(2, "0.4s"), c.Arg(3, "")),
        ["right"] = c => EnqueueSlotMoveSpec(c, c.Arg(0), c.Arg(1), c.Arg(2, "0.4s"), c.Arg(3, "")),
        ["up"] = c => EnqueueSlotMoveSpec(c, c.Arg(0), c.Arg(1), c.Arg(2, "0.4s"), c.Arg(3, "")),
        ["down"] = c => EnqueueSlotMoveSpec(c, c.Arg(0), c.Arg(1), c.Arg(2, "0.4s"), c.Arg(3, "")),
        ["focus_move"] = c => EnqueueFocusMoveSpec(c.Arg(0), c.Arg(1, "0u"), c.Arg(2, "0u"), c.Arg(3, "0.4s"), c.Arg(4, "")),
        ["focus_rotate"] = c => EnqueueFocusRotateSpec(c.Arg(0), Float(c, 1, 0f), c.Arg(2, "0.4s"), c.Arg(3, "")),
        ["focus_scale"] = c => EnqueueFocusScaleSpec(c.Arg(0), Float(c, 1, 1f), c.Arg(2, "0.4s"), c.Arg(3, "")),
        ["focus_reset"] = c => EnqueueFocusResetSpec(c.Arg(0), c.Arg(1, "0.4s"), c.Arg(2, "")),
        // size 슬롯 <레벨·라벨·x배율> [keep_y] [길이] [이징] — 셋째 칸이 keep_y가 아니면 길이다(SizeToken).
        ["size"] = c =>
        {
            bool keepY = SizeToken.IsKeepY(c.Arg(2));
            int tail = keepY ? 3 : 2;
            EnqueueDepthAtPresetSpec(c.Arg(0), c.Arg(1), keepY, c.Arg(tail, DefaultDepthDurationToken), c.Arg(tail + 1, ""));
        },
        ["size_reset"] = c => EnqueueDepthResetSpec(c.Arg(0), Float(c, 1, 0f), c.Arg(2, "")),
        // depth 슬롯 <레벨·라벨> [길이] [이징] — 슬롯의 깊이 숫자를 바꾼다. 크기 · Y는 깊이 시스템이 푼다(docs/PLAN_slot-depth.md).
        ["depth"] = c => EnqueueSlotDepthSpec(c.Arg(0), c.Arg(1), c.Arg(2, DefaultDepthDurationToken), c.Arg(3, "")),
        ["fade_in"] = c => EnqueueFadeInSpec(c.Arg(0), c.Arg(1, "18fr")),
        ["fade_out"] = c => EnqueueFadeOutSpec(c.Arg(0), c.Arg(1, "18fr")),
        ["fade"] = c => EnqueueFadeToSpec(c.Arg(0), Float(c, 1, 1f), c.Arg(2, "18fr")),
        ["char_move_to"] = c => EnqueueMoveByUnitCharSpec(c.Arg(0), c.Arg(1), c.Arg(2), c.Arg(3, "13fr")),
        ["char_scale_to"] = c => EnqueueScaleSpec(c.Arg(0), Float(c, 1, 0f), c.Arg(2, "13fr"), c.Arg(3, "")),
        ["char_rotate_to"] = c => EnqueuePortraitRotateToSpec(c.Arg(0), Float(c, 1, 0f), c.Arg(2, "13fr"), c.Arg(3, "")),
        ["char_visual"] = c => EnqueueCharVisualPresetSpec(c.Arg(0), c.Arg(1), Float(c, 2, 1f), c.Arg(3, "8fr")),
        ["char_visual_focus"] = c => EnqueueCharFocusSpec(c.Arg(0), Float(c, 1, 1f), c.Arg(2, "13fr")),
        ["char_visual_defocus"] = c => EnqueueCharDefocusSpec(c.Arg(0), Float(c, 1, 1f), c.Arg(2, "21fr")),
        ["char_visual_dim"] = c => EnqueueCharDimSpec(c.Arg(0), Float(c, 1, 1f), c.Arg(2, "8fr")),
        ["char_visual_silhouette"] = c => EnqueueCharSilhouetteSpec(c.Arg(0), Float(c, 1, 1f), c.Arg(2, "8fr")),
        ["char_visual_inner_rim"] = c => EnqueueCharInnerRimSpec(c.Arg(0), Float(c, 1, 1f), c.Arg(2, "8fr")),
        ["char_visual_outer_rim"] = c => EnqueueCharOuterRimSpec(c.Arg(0), Float(c, 1, 1f), c.Arg(2, "8fr")),
        ["char_visual_clear"] = c => EnqueueCharRigVisualClearSpec(c.Arg(0), c.Arg(1, "8fr")),
        // 배경 = 캐스팅하지 않은 캐릭터 슬롯(CommandBridge.Background). bg_place·bg_size·bg_slotNN은 지운 어휘다.
        ["bg_spawn"] = c => EnqueueSpawnBackgroundSpec(c.Arg(0), c.Arg(1), c.Arg(2, "stage00"), c.Arg(3, "far")),
        ["bg_sprite"] = c => EnqueueSetBackgroundSpriteSpec(c.Arg(0), c.Arg(1, "")),
        ["bg_fade_in"] = c => EnqueueFadeInBackgroundDslSpec(c.Arg(0), c.Arg(1, "13fr")),
        ["bg_fade_out"] = c => EnqueueFadeOutBackgroundDslSpec(c.Arg(0), c.Arg(1, "13fr")),
        ["bg_move"] = c => EnqueueMoveBackgroundDslSpec(c.Arg(0), c.Arg(1), c.Arg(2), c.Arg(3, "13fr")),
        ["bg_scale"] = c => EnqueueScaleBackgroundDslSpec(c.Arg(0), Float(c, 1, 0f), c.Arg(2, "13fr")),
        ["stage_mask"] = c => EnqueueStageMaskMotionPresetSpec(c.Arg(0), c.Arg(1, "stage01"), c.Arg(2, "")),
        ["stage_mask_reset"] = c => EnqueueStageMaskClearSpec(),
        // 인서트 — 판 없는 덮는 화면을 마스크 전환으로 여닫는다. 닫으면 그 화면과 안의 슬롯이 사라진다(docs/PLAN_overlay-screens.md)
        ["insert_open"] = c => EnqueueInsertSpec("insert_open", c.Arg(0), c.Arg(1), c.Arg(2, ""), closes: false),
        ["insert_close"] = c => EnqueueInsertSpec("insert_close", c.Arg(0), c.Arg(1), c.Arg(2, ""), closes: true),
        // 컷인 — 덮는 무대의 창 · 판 · 마스크(CommandBridge.CutIn, docs/PLAN_cutin.md)
        ["cutin_open"] = c => EnqueueCutInOpenSpec(c.Arg(0, "stage01"), c.Arg(1), c.Arg(2, "0u"), c.Arg(3, "0u"), Float(c, 4, 1f), c.Arg(5)),
        ["cutin_close"] = c => EnqueueCutInCloseSpec(c.Arg(0, "stage01"), c.Arg(1)),
        // cutin_panel 무대 판 — 열린 컷인의 판 그림만 바꾼다
        ["cutin_panel"] = c => EnqueueCutInPanelSpec(c.Arg(0, "stage01"), c.Arg(1)),
        // 큰 카드 — 네 변이 기운 카드가 흰빛으로 열리고 흐려져 닫힌다. 자리 · 모양은 프리셋(docs/PLAN_cutin.md §5.2)
        ["bigcard_open"] = c => EnqueueBigCardOpenSpec(c.Arg(0, "stage01"), c.Arg(1), c.Arg(2), c.Arg(3, "0u"), c.Arg(4, "0u"), Float(c, 5, 1f)),
        ["bigcard_close"] = c => EnqueueCutInCloseSpec(c.Arg(0, "stage01"), CutInFadeOutMotion),
        // 그림 팝업 — 화면 위의 그림. 뒤를 어둡게까지(CommandBridge.Popup, docs/PLAN_overlay-screens.md D7)
        ["popup"] = c => EnqueuePopupOpenSpec(c.Arg(0, "stage01"), c.Arg(1), c.Arg(2, "0u"), c.Arg(3, "0u"), Float(c, 4, 1f), c.Arg(5, "")),
        ["popup_close"] = c => EnqueuePopupCloseSpec(c.Arg(0, "stage01")),
        ["bgm"] = c => EnqueuePlayBgmSpec(c.Arg(0), c.Arg(1, "1s")),
        ["stop_bgm"] = c => EnqueueStopBgmSpec(c.Arg(0, "1s")),
        ["sfx"] = c => EnqueuePlaySfxSpec(c.Arg(0)),
        ["stop_all_sfx"] = c => EnqueueStopAllSfxSpec(),
        ["voice"] = c => EnqueuePlayVoiceSpec(c.Arg(0)),
        ["stop_voice"] = c => EnqueueStopVoiceSpec(),
        ["screen_cover"] = c => EnqueueScreenCoverSpec(c.Arg(0, ScreenCoverPresetDBSO.DefaultPresetKey), c.Arg(1, "0.5s"), c.Arg(2, "")),
        ["screen_cover_clear"] = c => EnqueueScreenCoverClearSpec(c.Arg(0, "0.5s"), c.Arg(1, "")),
        // 띠 — 화면 위아래의 검은 띠. 높이는 화면 높이에 대한 비(위 · 아래). 세우면 걷을 때까지 남는다(docs/PLAN_screen-cover.md §8)
        ["screen_bars"] = c => EnqueueScreenBarsSpec(c.Arg(0, "0s"), Float(c, 1, ScreenBarsEffectController.DefaultHeight), Float(c, 2, ScreenBarsEffectController.DefaultHeight), c.Arg(3, "")),
        ["screen_bars_clear"] = c => EnqueueScreenBarsClearSpec(c.Arg(0, "0s"), c.Arg(1, "")),
        // 대사창 초상 — 촬영소에 초상 인물을 세운다(CommandBridge.Portrait). 표정 · 몸짓은 슬롯 키 portrait에 보통 명령으로.
        ["portrait"] = c => EnqueuePortraitOpenSpec(c.Arg(0), c.Arg(1, "a"), c.Arg(2, "1")),
        ["portrait_close"] = c => EnqueuePortraitCloseSpec(),
        ["screen_flash"] = c => EnqueueScreenFlashPresetSpec(c.Arg(0), Float(c, 1, 1f)),
        ["screen_flash_clear"] = c => EnqueueScreenFlashClearSpec(),
        ["screen_vignette"] = c => EnqueueScreenVignettePresetSpec(c.Arg(0), Float(c, 1, 1f), c.Arg(2, "0.35s")),
        ["screen_vignette_clear"] = c => EnqueueScreenVignetteClearSpec(c.Arg(0, "0.35s")),
        ["screen_noise"] = c => EnqueueScreenNoisePresetSpec(c.Arg(0, ScreenNoisePresetDBSO.DefaultPresetKey), Float(c, 1, 1f), c.Arg(2, "0.35s")),
        ["screen_noise_clear"] = c => EnqueueScreenNoiseClearSpec(c.Arg(0, "0.35s")),
        // 어둡게 — 리그마다 검정을 곱한다. stage_dim all은 그 무대의 리그 전부, dim은 리그 하나. 세기는 적어야 한다.
        // 무대는 맨 뒤다: 길이는 거의 늘 적고 무대는 드물다(무대가 길이 앞이면 <<stage_dim all 0.2 0fr>>의 0fr가 무대로 읽힌다).
        ["stage_dim"] = c => EnqueueStageDimSpec(c, c.Arg(4, "stage00"), c.Arg(0, "all"), c.Arg(1), c.Arg(2, "0.3s"), c.Arg(3, "")),
        ["stage_dim_reset"] = c => EnqueueStageDimResetSpec(c.Arg(0, "0.3s"), c.Arg(1, "")),
        ["dim"] = c => EnqueueSlotDimSpec(c, c.Arg(0), c.Arg(1), c.Arg(2, "0.3s"), c.Arg(3, "")),
    };
}
