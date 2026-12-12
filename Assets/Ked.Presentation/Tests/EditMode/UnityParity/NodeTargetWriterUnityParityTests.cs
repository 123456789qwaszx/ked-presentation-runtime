using System;
using System.Collections.Generic;
using NUnit.Framework;
using Ked.Presentation.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ked.Presentation.Tests.UnityParity
{
    /// <summary>
    /// 확정 쓰기와 정착 예측의 등가성 — Write가 쓴 노드를 다시 읽으면 NodeTarget.ApplyTo의 결과와 같다.
    /// 커맨드의 손 쓰기를 Write로 바꿔도 끝값이 장부의 예측에서 벗어나지 않음을 여기서 고정한다.
    /// </summary>
    public sealed class NodeTargetWriterUnityParityTests
    {
        private const float Eps = 0.0001f;

        private readonly List<GameObject> _spawned = new();

        private RectTransform _rect;

        [SetUp]
        public void SetUp()
        {
            GameObject go = new("__NodeTargetWriterNode", typeof(RectTransform));
            _spawned.Add(go);

            _rect = (RectTransform)go.transform;
            _rect.anchorMin = new Vector2(0.2f, 0.1f);
            _rect.anchorMax = new Vector2(0.6f, 0.9f);
            _rect.pivot = new Vector2(0.3f, 0.7f);
            _rect.sizeDelta = new Vector2(100f, 50f);
            _rect.anchoredPosition = new Vector2(3f, 4f);
            // z가 1이 아니어야 "z는 라이브 유지" 규약이 보인다.
            _rect.localScale = new Vector3(1.5f, 2f, 7f);
            _rect.localEulerAngles = new Vector3(0f, 0f, 30f);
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
        public void Capture_ReadsEveryAxis()
        {
            RectNodeState state = NodeTargetWriter.Capture(_rect);

            AssertVec2(new Vec2(3f, 4f), state.AnchoredPosition);
            AssertVec2(new Vec2(0.2f, 0.1f), state.AnchorMin);
            AssertVec2(new Vec2(0.6f, 0.9f), state.AnchorMax);
            AssertVec2(new Vec2(0.3f, 0.7f), state.Pivot);
            AssertVec2(new Vec2(100f, 50f), state.SizeDelta);
            AssertVec3(new Vec3(1.5f, 2f, 7f), state.LocalScale);
            AssertVec3(new Vec3(0f, 0f, 30f), state.LocalEulerAngles);
        }

        [Test]
        public void AnchoredPosition_WrittenEqualsApplyTo()
            => AssertWriteMatchesApplyTo(NodeTarget.AnchoredPosition(_rect.name, new Vec2(-12f, 40f)));

        [Test]
        public void LocalScaleXY_WrittenEqualsApplyTo()
            => AssertWriteMatchesApplyTo(NodeTarget.LocalScaleXY(_rect.name, new Vec2(-1f, 0.5f)));

        [Test]
        public void LocalScaleXY_KeepsLiveZ()
        {
            NodeTargetWriter.Write(_rect, NodeTarget.LocalScaleXY(_rect.name, new Vec2(-1f, 0.5f)));

            Assert.That(_rect.localScale.z, Is.EqualTo(7f).Within(Eps));
        }

        [Test]
        public void LocalEuler_WrittenEqualsApplyTo()
            => AssertWriteMatchesApplyTo(NodeTarget.LocalEuler(_rect.name, new Vec3(0f, 0f, 45f)));

        [TestCase(NodeTargetKind.SizeDelta)]
        [TestCase(NodeTargetKind.CanvasAlpha)]
        public void NotLedgerKind_IsRejectedAndWritesNothing(NodeTargetKind kind)
        {
            RectNodeState before = NodeTargetWriter.Capture(_rect);

            NodeTarget target = kind == NodeTargetKind.SizeDelta
                ? NodeTarget.SizeDelta(_rect.name, new Vec2(1f, 1f))
                : NodeTarget.CanvasAlpha(_rect.name, 0f);

            Assert.Throws<ArgumentException>(() => NodeTargetWriter.Write(_rect, target));
            AssertState(before, NodeTargetWriter.Capture(_rect));
        }

        // 쓴 뒤 다시 읽은 상태 전체가 ApplyTo(쓰기 전 상태)와 같다 — 그 축은 타깃대로, 나머지 축은 그대로.
        private void AssertWriteMatchesApplyTo(in NodeTarget target)
        {
            RectNodeState expected = target.ApplyTo(NodeTargetWriter.Capture(_rect));

            NodeTargetWriter.Write(_rect, target);

            AssertState(expected, NodeTargetWriter.Capture(_rect));
        }

        private static void AssertState(in RectNodeState expected, in RectNodeState actual)
        {
            AssertVec2(expected.AnchoredPosition, actual.AnchoredPosition);
            AssertVec2(expected.AnchorMin, actual.AnchorMin);
            AssertVec2(expected.AnchorMax, actual.AnchorMax);
            AssertVec2(expected.Pivot, actual.Pivot);
            AssertVec2(expected.SizeDelta, actual.SizeDelta);
            AssertVec3(expected.LocalScale, actual.LocalScale);
            AssertVec3(expected.LocalEulerAngles, actual.LocalEulerAngles);
        }

        private static void AssertVec2(Vec2 expected, Vec2 actual)
        {
            Assert.That(actual.X, Is.EqualTo(expected.X).Within(Eps));
            Assert.That(actual.Y, Is.EqualTo(expected.Y).Within(Eps));
        }

        private static void AssertVec3(Vec3 expected, Vec3 actual)
        {
            Assert.That(actual.X, Is.EqualTo(expected.X).Within(Eps));
            Assert.That(actual.Y, Is.EqualTo(expected.Y).Within(Eps));
            Assert.That(actual.Z, Is.EqualTo(expected.Z).Within(Eps));
        }
    }
}
