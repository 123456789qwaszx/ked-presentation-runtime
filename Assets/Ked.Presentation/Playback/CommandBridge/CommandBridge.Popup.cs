using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 그림 팝업 — 화면 위에 그림 하나를 띄운다(docs/PLAN_overlay-screens.md D7 · docs/PLAN_popup.md).
///
///   popup       {이름=stage01} {그림} {x=0u} {y=0u} {배율=1} {어둡게=프리셋}  →  PopupOpenCommandSpec (그림 페이드 인 + 뒤를 어둡게)
///   popup_close {이름=stage01}                                              →  PopupCloseCommandSpec (페이드 아웃 + 어둡게 걷기)
///
/// x y는 그림 중심 — 화면 중심 기준 u(1u = 40px). 그림은 Resources/Popups의 키. 배율은 프리셋 배율(원본 실측 0.91)에 곱한다.
/// 팝업은 무대가 아니다 — 카메라 · 마스크를 타지 않고 모든 무대(본 무대 · 덮는 화면) 위에 그려진다.
/// 뒤를 어둡게 하는 것까지 팝업이 한다: 세기는 끝 인자(0 ~ 1), 생략하면 프리셋(PopupPresetDBSO.dimAmount), 0이면 어둡게 하지 않는다.
/// 이름은 대본이 짓는다(옛 대본의 stage03도 이름으로 읽힌다). 본 무대의 키(stage00)는 이름으로 쓰지 않는다 — 폴드가 팝업 표의 키로 쓴다.
/// 열린 팝업에 다시 popup을 쓰면 그림을 갈고 다시 페이드 인한다.
/// </summary>
public sealed partial class StageCommandBridge
{
    private float PopupPictureScale => _popupPreset != null ? _popupPreset.pictureScale : PopupPresetDBSO.DefaultPictureScale;
    private float PopupOpenSeconds => _popupPreset != null ? _popupPreset.openSeconds : PopupPresetDBSO.DefaultOpenSeconds;
    private float PopupCloseSeconds => _popupPreset != null ? _popupPreset.closeSeconds : PopupPresetDBSO.DefaultCloseSeconds;
    private float PopupDimAmount => _popupPreset != null ? _popupPreset.dimAmount : PopupPresetDBSO.DefaultDimAmount;

    private void EnqueuePopupOpenSpec(string name, string pictureKey, string xToken, string yToken, float scale, string dimToken)
    {
        string popupKey = StageKeyParser.ParseStage(name);

        if (StageRoles.Of(popupKey) == StageRole.Main)
        {
            Debug.LogWarning($"[StageCommandBridge] <<popup>> 본 무대({popupKey})는 팝업의 이름으로 쓰지 않는다. 건너뛴다.");
            return;
        }

        if (string.IsNullOrWhiteSpace(pictureKey))
        {
            Debug.LogWarning("[StageCommandBridge] <<popup>>에 그림 키가 없다. 건너뛴다.");
            return;
        }

        if (!(scale > 0f))
        {
            Debug.LogWarning($"[StageCommandBridge] <<popup>> 배율은 0보다 커야 한다 ({scale}). 1로 간다.");
            scale = 1f;
        }

        float dim = PopupDimAmount;

        if (!string.IsNullOrWhiteSpace(dimToken) && !NumberToken.TryParseFloat(dimToken, out dim))
        {
            Debug.LogWarning($"[StageCommandBridge] <<popup>> 어둡게의 세기 '{dimToken}'을 읽을 수 없다 — 프리셋 값으로 간다.");
            dim = PopupDimAmount;
        }

        Collect(new PopupOpenCommandSpec
        {
            popup = popupKey,
            pictureKey = pictureKey.Trim(),
            center = new Vector2(ParseSignedUnit(xToken), ParseSignedUnit(yToken)),
            pictureScale = PopupPictureScale * scale,
            dim = Mathf.Clamp01(dim),
            seconds = PopupOpenSeconds,
        });
    }

    private void EnqueuePopupCloseSpec(string name)
    {
        string popupKey = StageKeyParser.ParseStage(name);

        if (StageRoles.Of(popupKey) == StageRole.Main)
        {
            Debug.LogWarning($"[StageCommandBridge] <<popup_close>> 본 무대({popupKey})는 팝업의 이름이 아니다. 건너뛴다.");
            return;
        }

        Collect(new PopupCloseCommandSpec { popup = popupKey, seconds = PopupCloseSeconds });
    }
}
