using NUnit.Framework;
using UnityEngine;

namespace Ked.Presentation.Tests
{
    /// <summary>무대의 기준 화면 — 배율과 띠의 셈(StageAspectFit).</summary>
    public sealed class StageAspectFitTests
    {
        private static readonly Vector2 Reference = new(2340f, 1080f);

        [Test]
        public void 기준과_같은_비면_그대로다()
        {
            Assert.That(StageAspectFit.Scale(new Vector2(2340f, 1080f), Reference), Is.EqualTo(1f));
            Assert.That(StageAspectFit.Margin(new Vector2(2340f, 1080f), Reference), Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void 더_좁은_화면은_폭에_맞춰_줄이고_위아래에_띠가_선다()
        {
            // 캔버스는 높이 1080에 맞춘다 — 16:9 화면의 캔버스는 1920 × 1080이다.
            Vector2 screen = new(1920f, 1080f);

            float scale = StageAspectFit.Scale(screen, Reference);
            Vector2 margin = StageAspectFit.Margin(screen, Reference);

            Assert.That(scale, Is.EqualTo(1920f / 2340f).Within(1e-6f));
            Assert.That(margin.x, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(margin.y, Is.EqualTo((1080f - 1080f * scale) * 0.5f).Within(1e-3f));
        }

        [Test]
        public void 더_넓은_화면은_키우지_않고_양옆에_띠가_선다()
        {
            Vector2 screen = new(2560f, 1080f);

            Assert.That(StageAspectFit.Scale(screen, Reference), Is.EqualTo(1f));
            Assert.That(StageAspectFit.Margin(screen, Reference), Is.EqualTo(new Vector2(110f, 0f)));
        }

        [Test]
        public void 기준이_없으면_아무것도_하지_않는다()
        {
            Assert.That(StageAspectFit.IsValid(Vector2.zero), Is.False);
            Assert.That(StageAspectFit.Scale(new Vector2(1920f, 1080f), Vector2.zero), Is.EqualTo(1f));
        }
    }
}
