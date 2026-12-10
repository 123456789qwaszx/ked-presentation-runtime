using System.Collections.Generic;
using NUnit.Framework;
using Ked.Presentation.Core;

namespace Ked.Presentation.Tests
{
    /// <summary>
    /// 원문에서 대본 에셋 짓기(DialogueScriptAsset.FromSource) — docs/PLAN_player.md §7.1의 2번.
    /// 임포터(Assets 안의 .yarn)와 프로젝트 폴더를 읽는 길(디스크의 .yarn)이 함께 쓰는 함수다.
    /// 대본 목록(ScriptCatalog)은 여기서 모은 이름 · 줄 ID로 "어느 파일을 구울지"를 안다.
    /// </summary>
    public sealed class DialogueScriptAssetTests
    {
        [Test]
        public void FromSource는_그_파일의_에피소드_이름과_줄_ID를_모은다()
        {
            string yarn =
                "title: ep01\n---\n가: 하나 #line:a01\n가: 둘 #line:a02\n===\n" +
                "title: ep02\n---\n가: 셋 #line:b01\n===\n";

            DialogueScriptAsset asset = DialogueScriptAsset.FromSource("story/test.yarn", yarn, new List<string>(), new List<string>());

            try
            {
                Assert.That(asset.File, Is.EqualTo("story/test.yarn"));
                Assert.That(asset.Source, Is.EqualTo(yarn));
                Assert.That(asset.EpisodeNames, Is.EqualTo(new[] { "ep01", "ep02" }));
                Assert.That(asset.LineIds, Is.EqualTo(new[] { "line:a01", "line:a02", "line:b01" }));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void FromSource는_태그_없는_줄의_수를_알릴_것에_적는다()
        {
            string yarn = "title: ep01\n---\n가: 하나\n===\n";

            List<string> unbaked = new();
            List<string> notes = new();
            DialogueScriptAsset asset = DialogueScriptAsset.FromSource("story/test.yarn", yarn, unbaked, notes);

            try
            {
                Assert.That(asset.LineIds, Is.EqualTo(new[] { EpisodeScriptReader.GeneratedLineId("ep01", 0) }));
                Assert.That(unbaked, Is.Empty, string.Join("\n", unbaked));
                Assert.That(notes.Exists(note => note.Contains("태그 없는 줄 1개")), Is.True, string.Join("\n", notes));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }

        [Test]
        public void FromSource는_굽지_못한_에피소드를_따로_적는다()
        {
            // 붙을 줄이 없는 <<at>>은 받지 않는다(EpisodeScriptReaderTests) — 그 에피소드는 굽지 못한다.
            string yarn = "title: ep01\n---\n가: 하나 #line:a01\n<<at start fade_out s1>>\n===\n";

            List<string> unbaked = new();
            DialogueScriptAsset asset = DialogueScriptAsset.FromSource("story/test.yarn", yarn, unbaked, new List<string>());

            try
            {
                Assert.That(asset.EpisodeNames, Is.EqualTo(new[] { "ep01" }));
                Assert.That(unbaked, Has.Count.EqualTo(1));
                Assert.That(unbaked[0], Does.Contain("굽지 못한 에피소드 'ep01'"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(asset);
            }
        }
    }
}
