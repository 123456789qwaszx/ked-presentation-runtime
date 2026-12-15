using System;
using UnityEngine;
using UnityEngine.UI;

// 시각 미리 보기가 같은 줄을 다시 그릴 때 되돌릴 값. 스펙이 쓰는 대상만 기억한다.
// 슬롯이나 배역처럼 무대 구성을 바꾸는 명령은 복원하지 않는다. null이면 다음 요청에서 장면을 다시 연다.
public sealed class PreviewStageCapture
{
    private readonly PresentationStage _stage;
    private readonly PresentationShotResponseSystem _shot;
    private readonly RigDimSystem _dim;
    private readonly ScreenEffectRig _screen;

    public PreviewStageCapture(PresentationStage stage, PresentationShotResponseSystem shot,
        RigDimSystem dim, ScreenEffectRig screen)
    {
        _stage = stage;
        _shot = shot;
        _dim = dim;
        _screen = screen;
    }

    public Action Capture(CommandSpecBase spec)
    {
        switch (spec)
        {
            case MoveByCommandSpecCharR move:
                RectTransform track = Rig(move).GetRect(move.node);
                Vector2 position = track.anchoredPosition;
                return () => track.anchoredPosition = position;

            case ScaleToCommandSpecCharR scale:
                RectTransform size = Rig(scale).GetRect(scale.node);
                Vector3 from = size.localScale;
                return () => size.localScale = from;

            case RotateToCommandSpecCharR rotate:
                RectTransform pivot = Rig(rotate).GetRect(rotate.node);
                Quaternion rotation = pivot.localRotation;
                return () => pivot.localRotation = rotation;

            case FadeCommandSpecCharR fade:
                return CaptureGroup(Rig(fade).GetRect(fade.node).GetComponent<CanvasGroup>());

            case SlotDimCommandSpecCharR slot:
                var effect = Rig(slot).VisualEffect;
                float amount = effect.SlotDim;
                return () => effect.SnapSlotDim(amount);

            case StageDimCommandSpec stage when !stage.resetAll:
                float level = _dim.StageAmount(stage.stage);
                return () => _dim.SnapStage(stage.stage, level);

            case ShotIntentCommandSpecBase _:
                // 앞 줄은 압축된 상태다. 의도를 되돌리면 카메라와 깊이별 반응도 함께 돌아간다.
                var shot = _shot.Intent;
                return () => _shot.Snap(shot);

            case ScreenCoverCommandSpec _:
                var cover = _screen.Cover;
                var state = cover.Presented;
                return () => cover.Snap(state);

            case SetPortraitSpriteCommandSpecCharR face:
                return CaptureImage(Rig(face).GetImage(face.node));

            case SetSpriteCommandSpecCharR background:
                return CaptureImage(Rig(background).GetImage(background.node));

            case SetEmotionPortraitWipeCommandSpecCharR wipe:
                CharacterRigRefs rig = Rig(wipe);
                Action portrait = CaptureImage(rig.CharacterPortraitSprite_Image);
                Action overlay = CaptureImage(rig.CharacterPortraitSpriteOverlay_Image);
                Action coverage = CaptureGroup(rig.CharacterPortraitSpriteOverlay_Root.GetComponent<CanvasGroup>());
                return () =>
                {
                    portrait();
                    overlay();
                    coverage();
                };

            default:
                return null;
        }
    }

    private CharacterRigRefs Rig(CharacterRigCommandSpecBase spec) =>
        CharacterRigResolver.ResolveRig(_stage, spec.roleKey);

    private static Action CaptureGroup(CanvasGroup group)
    {
        float alpha = group.alpha;
        bool interactable = group.interactable;
        bool blocksRaycasts = group.blocksRaycasts;
        return () =>
        {
            group.alpha = alpha;
            group.interactable = interactable;
            group.blocksRaycasts = blocksRaycasts;
        };
    }

    private static Action CaptureImage(Image image)
    {
        Sprite sprite = image.sprite;
        Vector2 size = image.rectTransform.sizeDelta;
        bool enabled = image.enabled;
        bool raycast = image.raycastTarget;
        bool preserve = image.preserveAspect;
        return () =>
        {
            image.sprite = sprite;
            image.rectTransform.sizeDelta = size;
            image.enabled = enabled;
            image.raycastTarget = raycast;
            image.preserveAspect = preserve;
        };
    }
}
