using System;
using NUnit.Framework;
using UnityEngine;

namespace Ked.Presentation.Tests
{
    public sealed class PresentationAssemblerTests
    {
        [Test]
        public void 입력이_없으면_조립을_시작하지_않는다()
        {
            var error = Assert.Throws<ArgumentNullException>(() => PresentationAssembler.Assemble(null));
            Assert.AreEqual("bindings", error.ParamName);
        }

        [Test]
        public void 화면_효과_자리가_빠지면_무대를_만들기_전에_알린다()
        {
            var root = new GameObject("Stage", typeof(RectTransform));
            try
            {
                bool ready = false;
                var bindings = new PresentationBindings
                {
                    StageMount = (RectTransform)root.transform,
                    StageReady = _ => ready = true
                };

                var error = Assert.Throws<ArgumentException>(() => PresentationAssembler.Assemble(bindings));
                Assert.AreEqual(nameof(bindings.ScreenEffectMount), error.ParamName);
                Assert.AreEqual(0, root.transform.childCount);
                Assert.IsFalse(ready);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void 파괴된_씬_참조도_누락으로_처리한다()
        {
            var root = new GameObject("Stage", typeof(RectTransform));
            var bindings = new PresentationBindings { StageMount = (RectTransform)root.transform };
            UnityEngine.Object.DestroyImmediate(root);

            var error = Assert.Throws<ArgumentException>(() => PresentationAssembler.Assemble(bindings));
            Assert.AreEqual(nameof(bindings.StageMount), error.ParamName);
        }
    }
}
