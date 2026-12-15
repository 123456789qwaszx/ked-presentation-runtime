using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

public sealed class PreviewStageCaptureTests
{
    private GameObject _root;
    private CharacterRigRefs _rig;
    private PreviewStageCapture _capture;

    [SetUp]
    public void SetUp()
    {
        _root = new GameObject("s1", typeof(RectTransform), typeof(CanvasGroup));
        var stage = new PresentationStage();
        _rig = new CharacterRigRefs((RectTransform)_root.transform)
        {
            CharSlot_Track = (RectTransform)_root.transform,
            CharacterPortraitSprite_Image = ImageUnderRoot("portrait"),
            CharacterPortraitSpriteOverlay_Image = ImageUnderRoot("overlay")
        };
        _rig.CharacterPortraitSpriteOverlay_Root = _rig.CharacterPortraitSpriteOverlay_Image.rectTransform;
        stage.characterRigs.Register("s1", _rig);
        _capture = new PreviewStageCapture(stage, null, null, null);
    }

    private Image ImageUnderRoot(string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup), typeof(Image));
        go.transform.SetParent(_root.transform, false);
        return go.GetComponent<Image>();
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(_root);

    [Test]
    public void 위치와_투명도뿐_아니라_페이드가_바꾼_입력_상태도_돌린다()
    {
        CanvasGroup group = _root.GetComponent<CanvasGroup>();
        group.alpha = 0.5f;
        group.interactable = false;
        group.blocksRaycasts = true;
        _rig.CharSlot_Track.anchoredPosition = new Vector2(20f, 10f);

        var move = _capture.Capture(new MoveByCommandSpecCharR { roleKey = "s1" });
        var fade = _capture.Capture(new FadeCommandSpecCharR { roleKey = "s1" });
        _rig.CharSlot_Track.anchoredPosition = Vector2.zero;
        group.alpha = 0f;
        group.interactable = true;
        group.blocksRaycasts = false;

        fade();
        move();
        Assert.That(_rig.CharSlot_Track.anchoredPosition, Is.EqualTo(new Vector2(20f, 10f)));
        Assert.That(group.alpha, Is.EqualTo(0.5f));
        Assert.False(group.interactable);
        Assert.True(group.blocksRaycasts);
    }

    [Test]
    public void 표정_교체의_두_그림과_덮인_정도를_함께_복원한다()
    {
        Image portrait = _rig.CharacterPortraitSprite_Image;
        Image overlay = _rig.CharacterPortraitSpriteOverlay_Image;
        var top = _rig.CharacterPortraitSpriteOverlay_Root.GetComponent<CanvasGroup>();
        portrait.rectTransform.sizeDelta = new Vector2(32f, 64f);
        portrait.preserveAspect = false;
        overlay.enabled = false;
        top.alpha = 0.2f;
        var restore = _capture.Capture(new SetEmotionPortraitWipeCommandSpecCharR { roleKey = "s1" });

        portrait.rectTransform.sizeDelta = Vector2.one;
        portrait.preserveAspect = true;
        overlay.enabled = true;
        top.alpha = 1f;
        restore();

        Assert.That(portrait.rectTransform.sizeDelta, Is.EqualTo(new Vector2(32f, 64f)));
        Assert.False(portrait.preserveAspect);
        Assert.False(overlay.enabled);
        Assert.That(top.alpha, Is.EqualTo(0.2f));
    }

    [Test]
    public void 배역과_전체_어둡기_초기화는_다음_요청에서_장면을_다시_연다()
    {
        Assert.IsNull(_capture.Capture(new CastCharacterCommandSpec()));
        Assert.IsNull(_capture.Capture(new StageDimCommandSpec { resetAll = true }));
    }
}
