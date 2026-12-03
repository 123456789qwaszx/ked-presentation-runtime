using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

// 화면의 띠(screen_bars · screen_bars_clear) — docs/PLAN_screen-cover.md §8.
// 리그의 자리(덮개 아래) · 컨트롤러의 상태를 고정한다.
public class ScreenBarsTests
{
    private readonly List<Object> _spawned = new();

    [TearDown]
    public void TearDown()
    {
        foreach (Object o in _spawned)
        {
            if (o != null)
                Object.DestroyImmediate(o is Component c ? c.gameObject : o);
        }

        _spawned.Clear();
    }

    private ScreenEffectRig NewRig()
    {
        RectTransform root = new ScreenEffectRigBuilder().BuildRigRoot();
        ScreenEffectRig rig = root.gameObject.AddComponent<ScreenEffectRig>();
        rig.Initialize();
        _spawned.Add(rig);
        return rig;
    }

    [Test]
    public void 띠는_덮개_아래에_선다()
    {
        ScreenEffectRig rig = NewRig();
        RectTransform overlay = rig.Refs.ScreenOverlay_Root;

        Assert.IsNotNull(rig.Bars, "띠 컨트롤러가 묶인다");
        Assert.Less(rig.Bars.transform.GetSiblingIndex(), rig.Cover.transform.GetSiblingIndex(), "덮으면 띠도 덮인다");
        Assert.AreSame(overlay, rig.Bars.transform.parent);
    }

    [Test]
    public void 처음에는_걷혀_있고_그리지_않는다()
    {
        ScreenEffectRig rig = NewRig();
        ScreenBarsGraphic graphic = rig.Bars.GetComponent<ScreenBarsGraphic>();

        Assert.AreEqual(0f, rig.Bars.Presented.Top);
        Assert.AreEqual(0f, rig.Bars.Presented.Bottom);
        Assert.IsFalse(graphic.enabled, "다 걷힌 띠는 그리지 않는다");
        Assert.IsFalse(graphic.raycastTarget, "클릭을 받지 않는다");
    }

    [Test]
    public void 세우면_높이가_서고_걷으면_0이_된다()
    {
        ScreenEffectRig rig = NewRig();
        ScreenBarsGraphic graphic = rig.Bars.GetComponent<ScreenBarsGraphic>();

        rig.Bars.Snap(new ScreenBarsEffectController.State(0.1f, 0.2f));

        Assert.AreEqual(0.1f, graphic.Top, 1e-5f);
        Assert.AreEqual(0.2f, graphic.Bottom, 1e-5f);
        Assert.IsTrue(graphic.enabled);

        rig.ClearAllImmediate();

        Assert.AreEqual(0f, graphic.Top);
        Assert.AreEqual(0f, graphic.Bottom);
        Assert.IsFalse(graphic.enabled, "장면 경계에서 띠는 걷힌다");
    }

    [Test]
    public void 높이는_0과_1_사이로_묶인다()
    {
        ScreenBarsEffectController.State state = new(-0.5f, 1.5f);

        Assert.AreEqual(0f, state.Top);
        Assert.AreEqual(1f, state.Bottom);
    }
}
