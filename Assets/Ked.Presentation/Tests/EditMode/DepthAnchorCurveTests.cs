using System.Collections.Generic;
using Ked.Presentation.Core;
using NUnit.Framework;
using UnityEngine;

// 깊이의 앵커 곡선 — 앵커의 값만으로 모양이 정해진다(코어 AnchorCurve · docs/PLAN_slot-depth.md §4).
// 폴드(DepthLevelTuningDto)와 런타임(CharacterDepthTuningSO)이 같은 함수 · 같은 하한을 지난다 — 여기가 그 등가의 심판이다.
public class DepthAnchorCurveTests
{
    private static readonly float[] Depths = { 0f, 10f, 14f, 16f, 20f };
    private static readonly float[] Scales = { 0.86f, 1.38f, 1.708f, 1.872f, 2.2f };

    [Test]
    public void 앵커를_정확히_지난다()
    {
        for (int i = 0; i < Depths.Length; i++)
            Assert.AreEqual(Scales[i], AnchorCurve.Evaluate(Depths, Scales, Depths[i]), 1e-5f, $"깊이 {Depths[i]}");
    }

    [Test]
    public void 앵커_사이에서_값이_앵커를_넘어_튀지_않는다()
    {
        // 오르기만 하는 앵커 — 사이도 오르기만 한다(급히 꺾이는 곳에서도 지나치지 않는다).
        float[] xs = { 0f, 1f, 2f, 3f, 10f };
        float[] ys = { 0f, 0.1f, 5f, 5.1f, 5.2f };

        float previous = AnchorCurve.Evaluate(xs, ys, 0f);

        for (float x = 0.05f; x <= 10f; x += 0.05f)
        {
            float value = AnchorCurve.Evaluate(xs, ys, x);

            Assert.GreaterOrEqual(value, previous - 1e-5f, $"x={x}");
            Assert.LessOrEqual(value, 5.2f + 1e-5f, $"x={x}");
            previous = value;
        }
    }

    [Test]
    public void 꼭대기의_앵커는_평평하게_지난다()
    {
        // 올랐다 내리는 앵커 — 가운데 앵커가 가장 높다(그 위로 솟지 않는다).
        float[] xs = { 0f, 5f, 10f };
        float[] ys = { 0f, 10f, 0f };

        for (float x = 0f; x <= 10f; x += 0.25f)
            Assert.LessOrEqual(AnchorCurve.Evaluate(xs, ys, x), 10f + 1e-5f, $"x={x}");
    }

    [Test]
    public void 앵커가_둘이면_직선이고_하나면_상수다()
    {
        Assert.AreEqual(1.5f, AnchorCurve.Evaluate(new[] { 0f, 20f }, new[] { 1f, 2f }, 10f), 1e-5f);
        Assert.AreEqual(2.5f, AnchorCurve.Evaluate(new[] { 0f, 20f }, new[] { 1f, 2f }, 30f), 1e-5f, "밖은 같은 기울기로");
        Assert.AreEqual(0.5f, AnchorCurve.Evaluate(new[] { 0f, 20f }, new[] { 1f, 2f }, -10f), 1e-5f);

        Assert.AreEqual(7f, AnchorCurve.Evaluate(new[] { 14f }, new[] { 7f }, -3f), 0f);
        Assert.AreEqual(7f, AnchorCurve.Evaluate(new[] { 14f }, new[] { 7f }, 99f), 0f);
    }

    [Test]
    public void 구간_밖은_끝_앵커에서_꺾이지_않고_이어진다()
    {
        // 끝 앵커 바로 안과 바로 밖의 기울기가 같다 — 설계 구간 밖의 깊이도 거부하지 않는다.
        const float step = 0.01f;

        float inside = (AnchorCurve.Evaluate(Depths, Scales, 20f) - AnchorCurve.Evaluate(Depths, Scales, 20f - step)) / step;
        float outside = (AnchorCurve.Evaluate(Depths, Scales, 20f + step) - AnchorCurve.Evaluate(Depths, Scales, 20f)) / step;

        Assert.AreEqual(inside, outside, 1e-2f);
        Assert.Greater(AnchorCurve.Evaluate(Depths, Scales, 24f), 2.2f, "가까워질수록 계속 커진다");
        Assert.Less(AnchorCurve.Evaluate(Depths, Scales, -4f), 0.86f);
    }

    [Test]
    public void 폴드와_런타임이_같은_값을_낸다()
    {
        CharacterDepthTuningSO runtime = ScriptableObject.CreateInstance<CharacterDepthTuningSO>();

        try
        {
            // 차례가 뒤섞인 앵커 — 둘 다 깊이 순으로 읽는다.
            runtime.anchors = new List<CharacterDepthAnchor>
            {
                new(16f, 1.872f, -776f),
                new(0f, 0.86f, 120f),
                new(20f, 2.2f, -1000f),
                new(10f, 1.38f, -440f),
            };
            runtime.Invalidate();

            DepthLevelTuningDto fold = new();

            foreach (CharacterDepthAnchor anchor in runtime.anchors)
                fold.anchors.Add(new DepthAnchorDto { depth = anchor.depth, scale = anchor.scale, y = anchor.y });

            foreach (float level in new[] { -5f, 0f, 2.5f, 10f, 12f, 14f, 16f, 18.5f, 20f, 26f })
            {
                CharacterDepthPresetValue expected = runtime.ResolveLevel(level);

                Assert.IsTrue(fold.TryResolve(level, out float y, out float scale), $"level={level}");
                Assert.AreEqual(expected.depthY.y, y, 1e-3f, $"level={level} Y");
                Assert.AreEqual(expected.depthScale, scale, 1e-5f, $"level={level} 배율");
            }
        }
        finally
        {
            Object.DestroyImmediate(runtime);
        }
    }

    [Test]
    public void 기본_앵커는_mid가_항등이고_옛_곡선의_비를_지킨다()
    {
        CharacterDepthTuningSO runtime = ScriptableObject.CreateInstance<CharacterDepthTuningSO>();

        try
        {
            // mid가 항등이다 — 깊이를 적지 않은 인물이 스키마 크기 그대로 선다(docs/PLAN_slot-depth.md C5).
            Assert.AreEqual(1f, runtime.ResolveLevel(DepthLevelLabels.Mid).depthScale, 1e-4f);
            Assert.AreEqual(0f, runtime.ResolveLevel(DepthLevelLabels.Mid).depthY.y, 1e-2f);

            // 옛 곡선(mid 1.708 · −664)을 1.708로 나누고 +664 옮겼다 — 깊이 사이의 배율 비와 Y의 차는 그대로다.
            Assert.AreEqual(0.86f / 1.708f, runtime.ResolveLevel(DepthLevelLabels.Far).depthScale, 1e-4f);
            Assert.AreEqual(1.38f / 1.708f, runtime.ResolveLevel(DepthLevelLabels.Back).depthScale, 1e-4f);
            Assert.AreEqual(1.872f / 1.708f, runtime.ResolveLevel(DepthLevelLabels.Front).depthScale, 1e-4f);
            Assert.AreEqual(2.2f / 1.708f, runtime.ResolveLevel(DepthLevelLabels.Close).depthScale, 1e-4f);
            Assert.AreEqual(120f + 664f, runtime.ResolveLevel(DepthLevelLabels.Far).depthY.y, 1e-2f);
            Assert.AreEqual(-1000f + 664f, runtime.ResolveLevel(DepthLevelLabels.Close).depthY.y, 1e-2f);
        }
        finally
        {
            Object.DestroyImmediate(runtime);
        }
    }

    [Test]
    public void 배율은_하한을_갖는다()
    {
        // 내려가기만 하는 앵커를 멀리 밖으로 — 0 이하로 내려가 그림이 뒤집히지 않는다.
        DepthLevelTuningDto level = new();
        level.anchors.Add(new DepthAnchorDto { depth = 0f, scale = 1f, y = 0f });
        level.anchors.Add(new DepthAnchorDto { depth = 10f, scale = 0f, y = 0f });

        Assert.IsTrue(level.TryResolve(50f, out _, out float scale));
        Assert.AreEqual(DepthAnchors.MinScale, scale, 0f);
    }

    [Test]
    public void 앵커가_없으면_거부한다()
    {
        Assert.IsFalse(new DepthLevelTuningDto().TryResolve(5f, out _, out _));
    }

    [Test]
    public void 같은_깊이의_앵커는_뒤의_것이_이긴다()
    {
        DepthLevelTuningDto level = new();
        level.anchors.Add(new DepthAnchorDto { depth = 0f, scale = 1f, y = 0f });
        level.anchors.Add(new DepthAnchorDto { depth = 10f, scale = 2f, y = 0f });
        level.anchors.Add(new DepthAnchorDto { depth = 10f, scale = 3f, y = 0f });

        Assert.IsTrue(level.TryResolve(10f, out _, out float scale));
        Assert.AreEqual(3f, scale, 1e-5f);
    }
}
