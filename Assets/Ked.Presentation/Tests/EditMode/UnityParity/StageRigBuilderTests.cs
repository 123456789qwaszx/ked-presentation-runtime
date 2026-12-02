using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Ked.Presentation.Core;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Ked.Presentation.Tests.UnityParity
{
    /// <summary>
    /// 무대 리그는 스키마가 소유한다 — 씬이 깨져도 빌더가 다시 세운다(캐릭터 리그 b470fc88과 같은 시험).
    /// </summary>
    public sealed class StageRigBuilderTests
    {
        private readonly List<GameObject> _spawned = new();
        private RectTransform _mount;
        private StageRigBuilder _builder;

        [SetUp]
        public void SetUp()
        {
            GameObject go = new("__Mount", typeof(RectTransform));
            _spawned.Add(go);
            _mount = (RectTransform)go.transform;
            _mount.sizeDelta = new Vector2(1920f, 1080f);
            _builder = new StageRigBuilder();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }

            _spawned.Clear();
        }

        [Test]
        public void 스키마대로_선다_카메라_리그는_마스크_아래_리그가_설_자리는_그_가장_안쪽()
        {
            StageRigRefs refs = _builder.Build(_mount, "stage00");

            Assert.That(refs.Root.parent, Is.EqualTo(_mount));
            Assert.That(refs.MaskRoot.parent, Is.EqualTo(refs.Root));
            Assert.That(refs.MaskEdgeRoot.parent, Is.EqualTo(refs.Root));
            Assert.That(refs.Camera.Root.parent, Is.EqualTo(refs.MaskRoot));
            Assert.That(refs.MaskRoot.childCount, Is.EqualTo(1), "마스크 아래는 카메라 리그 하나다");

            // 층은 없다 — 리그는 카메라 리그의 가장 안쪽(RigMount) 아래에 바로 선다. 처음에는 비어 있다.
            Assert.That(refs.RigMount, Is.SameAs(refs.Camera.Mount));
            Assert.That(refs.RigMount.childCount, Is.EqualTo(0));

            Assert.That(refs.Mask.HasMask, Is.True);
            Assert.That(refs.MaskRoot.GetComponent<Mask>().showMaskGraphic, Is.False);
            Assert.That(refs.MaskEdgeRoot.GetComponent<StageMaskEdgeGraphic>(), Is.Not.Null);
        }

        [Test]
        public void 카메라_리그는_스키마의_사슬대로_선다()
        {
            // 바깥 → 안: Root → Shake → Pan → Zoom → Roll → Dolly → Track. 카메라에서 부모인 몸이 가장 안쪽이다.
            CameraRigRefs camera = _builder.Build(_mount, "stage00").Camera;

            foreach (CameraRigSchema.NodeDef node in CameraRigSchema.Nodes)
            {
                RectTransform rect = camera.Get(node.Id);

                Assert.That(rect.name, Is.EqualTo($"stage00_{node.Id}"));

                if (node.Parent.HasValue)
                    Assert.That(rect.parent, Is.EqualTo(camera.Get(node.Parent.Value)), node.Id.ToString());
            }

            Assert.That(camera.Shake.parent, Is.EqualTo(camera.Root));
            Assert.That(camera.Pan.parent, Is.EqualTo(camera.Shake));
            Assert.That(camera.Zoom.parent, Is.EqualTo(camera.Pan));
            Assert.That(camera.Roll.parent, Is.EqualTo(camera.Zoom));
            Assert.That(camera.Dolly.parent, Is.EqualTo(camera.Roll));
            Assert.That(camera.Track.parent, Is.EqualTo(camera.Dolly));
            Assert.That(camera.Mount, Is.SameAs(camera.Track), "리그는 가장 안쪽 노드 아래에 선다");
        }

        [Test]
        public void 마스크는_그림을_찾은_채로_켜져_스텐실을_되돌린다()
        {
            // Mask.OnEnable이 그림을 찾아야 hasPopInstruction(아래를 다 그린 뒤 스텐실을 0으로 되돌리는 단계)이 선다.
            // 그림보다 Mask가 먼저 붙으면(RequireComponent) 이 단계가 빠져, 뒤에 그리는 무대의 인물이 마스크에 잘리지 않는다.
            StageRigRefs refs = _builder.Build(_mount, "stage01");

            StageMaskGraphic graphic = refs.MaskRoot.GetComponent<StageMaskGraphic>();
            Mask mask = refs.MaskRoot.GetComponent<Mask>();

            Assert.That(mask.isActiveAndEnabled, Is.True);
            Assert.That(graphic.canvasRenderer.hasPopInstruction, Is.True, "스텐실을 되돌리는 단계가 서 있어야 한다");

            // 있는 무대를 다시 묶어도 그대로다.
            StageRigRefs again = _builder.BindRefsFromRoot(refs.Root, "stage01");
            Assert.That(again.MaskRoot.GetComponent<StageMaskGraphic>().canvasRenderer.hasPopInstruction, Is.True);
        }

        [Test]
        public void 모든_노드는_항등이다()
        {
            StageRigRefs refs = _builder.Build(_mount, "stage00");

            foreach (RectTransform rect in refs.Root.GetComponentsInChildren<RectTransform>(true))
            {
                Assert.That(rect.anchoredPosition, Is.EqualTo(Vector2.zero), rect.name);
                Assert.That(rect.localScale, Is.EqualTo(Vector3.one), rect.name);
                Assert.That(rect.localEulerAngles, Is.EqualTo(Vector3.zero), rect.name);
                Assert.That(rect.pivot, Is.EqualTo(new Vector2(0.5f, 0.5f)), rect.name);
            }
        }

        [Test]
        public void 있는_계층은_그대로_묶고_깨진_계층은_다시_세운다()
        {
            StageRigRefs first = _builder.Build(_mount, "stage00");
            RectTransform pan = first.Camera.Pan;

            // 멀쩡한 계층 — 같은 노드를 묶는다.
            StageRigRefs again = _builder.BindRefsFromRoot(first.Root, "stage00");
            Assert.That(again.Camera.Pan, Is.SameAs(pan));

            // 리그가 설 자리에 옛 층 노드가 남아 있다 — 층을 걷기 전의 씬이 이 경우다. 계층이 스키마와 다르다.
            GameObject oldLayer = new("stage00_Layer_mid", typeof(RectTransform));
            oldLayer.transform.SetParent(first.RigMount, false);

            LogAssert.Expect(LogType.Warning, new Regex("무대 계층이 스키마와 다르다"));

            StageRigRefs rebuilt = _builder.BindRefsFromRoot(first.Root, "stage00");
            Assert.That(rebuilt.Camera.Pan, Is.Not.SameAs(pan), "부수고 새로 세웠다");
            Assert.That(rebuilt.RigMount.childCount, Is.EqualTo(0), "옛 층 노드는 남지 않는다");
            Assert.That(rebuilt.Mask.HasMask, Is.True);
        }

        [Test]
        public void 카메라_리그의_사슬이_어긋나면_무대를_다시_세운다()
        {
            // 카메라 리그 이전의 계층(마스크 아래에 팬 · 줌 둘)도 이 경우다 — 노드가 빠졌거나 순서가 다르다.
            StageRigRefs first = _builder.Build(_mount, "stage00");
            RectTransform shake = first.Camera.Shake;

            // 롤을 사슬에서 뺀다: 달리를 줌 바로 아래로 옮기고 롤을 부순다.
            first.Camera.Dolly.SetParent(first.Camera.Zoom, false);
            first.Camera.Roll.SetParent(null, false);
            Object.DestroyImmediate(first.Camera.Roll.gameObject);

            StageRigRefs rebuilt = _builder.BindRefsFromRoot(first.Root, "stage00");

            Assert.That(rebuilt.Camera.Shake, Is.Not.SameAs(shake), "부수고 새로 세웠다");
            Assert.That(rebuilt.Camera.Roll, Is.Not.Null);
            Assert.That(rebuilt.Camera.Dolly.parent, Is.EqualTo(rebuilt.Camera.Roll));
        }

        [Test]
        public void 샷_소유는_카메라_리그의_노드뿐이다()
        {
            StageRigRefs refs = _builder.Build(_mount, "stage00");

            foreach (CameraRigSchema.NodeDef node in CameraRigSchema.Nodes)
                Assert.That(refs.IsShotOwned(refs.Camera.Get(node.Id)), node.Id.ToString());

            Assert.That(refs.IsShotOwned(refs.Root), Is.False);
            Assert.That(refs.IsShotOwned(refs.MaskRoot), Is.False);
        }

        [Test]
        public void 마스크_숨김_자리는_무대_폭에서_센다_넓은_무대도_비치지_않고_숨은_채_폭이_바뀌어도_따라간다()
        {
            _mount.sizeDelta = new Vector2(2560f, 1080f);
            StageRigRefs refs = _builder.Build(_mount, "stage00");
            StageMaskGraphic graphic = refs.MaskRoot.GetComponent<StageMaskGraphic>();

            refs.Mask.SetMaskedHidden();
            AssertQuadLeftOfRect(graphic, "2560 무대 — 예전 고정 2200px로는 오른쪽 360px이 비쳤다");

            _mount.sizeDelta = new Vector2(3440f, 1440f);
            AssertQuadLeftOfRect(graphic, "숨은 채 무대가 넓어져도 숨김 자리를 새 폭으로 센다");
            Assert.That(graphic.ShapeOffsetPixels, Is.EqualTo(graphic.HiddenOffsetPixels));

            refs.Mask.SetMaskedVisible();
            Assert.That(graphic.ShapeOffsetPixels, Is.EqualTo(Vector2.zero), "오프셋을 새로 주면 숨김 자리를 놓는다");

            _mount.sizeDelta = new Vector2(1920f, 1080f);
            Assert.That(graphic.ShapeOffsetPixels, Is.EqualTo(Vector2.zero), "풀린 뒤에는 폭이 바뀌어도 그대로다");
        }

        private static void AssertQuadLeftOfRect(StageMaskGraphic graphic, string message)
        {
            Assert.That(graphic.TryGetQuadPoints(out Vector2 p0, out Vector2 p1, out Vector2 p2, out Vector2 p3), Is.True);

            float right = Mathf.Max(Mathf.Max(p0.x, p1.x), Mathf.Max(p2.x, p3.x));
            Assert.That(right, Is.LessThan(graphic.rectTransform.rect.xMin), message);
        }
    }
}
