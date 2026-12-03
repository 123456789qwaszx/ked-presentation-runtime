using NUnit.Framework;
using UnityEngine;

// 자막(#caption) · 판 없는 대사(#bare) — 줄 태그가 종류를 고르고, 기본 배치가 그 모양(틀 · 이름을 글 앞에)을 든다.
public class DialogueBoxFrameTests
{
    [TestCase("caption", DialogueBoxKind.Caption)]
    [TestCase("bare", DialogueBoxKind.Bare)]
    public void 줄_태그가_종류를_고른다(string tag, DialogueBoxKind expected)
    {
        Assert.IsTrue(DialogueBoxKindParser.TryParse(tag, out DialogueBoxKind kind));
        Assert.AreEqual(expected, kind);
    }

    [Test]
    public void 걷은_이름_letterbox는_종류가_아니다()
    {
        Assert.IsFalse(DialogueBoxKindParser.TryParse("letterbox", out _));
    }

    [Test]
    public void 기본_배치에_자막과_판_없는_대사의_모양이_있다()
    {
        DialogueSurfaceLayoutPresetDBSO db = ScriptableObject.CreateInstance<DialogueSurfaceLayoutPresetDBSO>();

        try
        {
            DialogueSurfaceLayoutPresetDBSO.Entry caption = db.FindByKind(DialogueBoxKind.Caption);
            Assert.AreEqual(DialogueBoxFrame.None, caption.frame, "자막은 글만 선다");
            Assert.IsTrue(caption.nameInLine, "자막은 이름을 글 앞에 붙인다");

            DialogueSurfaceLayoutPresetDBSO.Entry bare = db.FindByKind(DialogueBoxKind.Bare);
            Assert.AreEqual(DialogueBoxFrame.Rule, bare.frame, "판 없는 대사는 가는 선과 그늘");
            Assert.IsFalse(bare.nameInLine);
            Assert.IsTrue(bare.useName, "이름은 글 위에 따로 선다");

            Assert.AreEqual(DialogueBoxFrame.Box, db.FindByKind(DialogueBoxKind.Surface).frame, "보통 대사는 그대로다");
        }
        finally
        {
            Object.DestroyImmediate(db);
        }
    }
}
