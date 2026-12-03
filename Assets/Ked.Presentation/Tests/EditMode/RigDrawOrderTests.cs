using System.Collections.Generic;
using Ked.Presentation.Core;
using NUnit.Framework;
using UnityEngine;

// 그리는 차례(RigDrawOrder) — 깊이 순, 같은 깊이는 배경이 인물보다 뒤, 그다음은 먼저 선 쪽이 뒤. docs/PLAN_slot-depth.md D12.
// 층이 형제 순서로 하던 일을 리그의 형제 순서가 대신한다 — 앞 형제가 뒤에 그려진다.
public class RigDrawOrderTests
{
    private readonly List<GameObject> _spawned = new();
    private StageRigRegistry _stages;
    private CharacterRigRegistry _rigs;
    private RigDrawOrder _order;
    private int _rigCount;

    [SetUp]
    public void SetUp()
    {
        GameObject go = new("__Mount", typeof(RectTransform));
        _spawned.Add(go);
        RectTransform mount = (RectTransform)go.transform;
        mount.sizeDelta = new Vector2(1920f, 1080f);

        _stages = new StageRigRegistry(new StageRigBuilder());
        _stages.Build(mount, "stage00");
        _stages.Build(mount, "stage01");

        _rigs = new CharacterRigRegistry();
        _order = new RigDrawOrder(_rigs);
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

    // SetupCharRigCommand와 같은 차례 — 무대에 세우고, 깊이를 적고, 장부에 올린 뒤 차례를 맞춘다.
    private CharacterRigRefs Stand(string stageKey, float depth, bool asBackground = false)
    {
        StageRigRefs stage = _stages.Get(stageKey);

        CharacterRigBuilder builder = new();
        RectTransform rigRoot = builder.BuildCharacterRigRoot();
        rigRoot.SetParent(stage.RigMount, false);

        builder.BindRefsFromRoot(rigRoot, "", out CharacterRigRefs refs);
        refs.StandIn(stage.Space);
        refs.Depth = depth;
        refs.IsBackground = asBackground;

        _rigs.Register($"{stageKey}_rig_{_rigCount++}", refs);
        _order.Stand(refs);
        return refs;
    }

    private static int Index(CharacterRigRefs rig) => rig.RigRoot.GetSiblingIndex();

    [Test]
    public void 먼_리그가_뒤에_그려진다_선_차례와_상관없이()
    {
        CharacterRigRefs actor = Stand("stage00", DepthLevelLabels.Mid);
        CharacterRigRefs front = Stand("stage00", DepthLevelLabels.Front);
        CharacterRigRefs background = Stand("stage00", DepthLevelLabels.Far);

        Assert.That(Index(background), Is.LessThan(Index(actor)), "배경은 나중에 서도 인물 뒤다");
        Assert.That(Index(actor), Is.LessThan(Index(front)));
    }

    [Test]
    public void 같은_깊이는_먼저_선_쪽이_뒤다()
    {
        CharacterRigRefs first = Stand("stage00", DepthLevelLabels.Mid);
        CharacterRigRefs second = Stand("stage00", DepthLevelLabels.Mid);
        CharacterRigRefs third = Stand("stage00", DepthLevelLabels.Mid);

        Assert.That(Index(first), Is.LessThan(Index(second)));
        Assert.That(Index(second), Is.LessThan(Index(third)));
    }

    [Test]
    public void 같은_깊이면_배경은_나중에_서도_인물보다_뒤다()
    {
        CharacterRigRefs person = Stand("stage01", DepthLevelLabels.Mid);
        CharacterRigRefs backdrop = Stand("stage01", DepthLevelLabels.Mid, asBackground: true);

        Assert.Less(
            backdrop.RigRoot.GetSiblingIndex(),
            person.RigRoot.GetSiblingIndex(),
            "판의 바탕을 인물과 같은 깊이로 나중에 세워도 인물을 덮지 않는다");
    }

    [Test]
    public void 더_깊은_배경은_인물을_덮는다()
    {
        CharacterRigRefs person = Stand("stage01", DepthLevelLabels.Mid);
        CharacterRigRefs cover = Stand("stage01", DepthLevelLabels.Mid + 1f, asBackground: true);

        Assert.Greater(
            cover.RigRoot.GetSiblingIndex(),
            person.RigRoot.GetSiblingIndex(),
            "인물 앞을 덮으려면 깊이를 더 깊게 준다");
    }

    [Test]
    public void 깊이가_바뀌어_엇갈리면_차례가_뒤집힌다()
    {
        CharacterRigRefs a = Stand("stage00", DepthLevelLabels.Mid);
        CharacterRigRefs b = Stand("stage00", DepthLevelLabels.Mid);

        // a가 앞으로 걸어 나온다 — depth 커맨드의 전환이 숫자를 옮길 때마다 SlotDepthSystem이 이것을 부른다.
        a.Depth = DepthLevelLabels.Front;
        _order.Apply(a.Space);
        Assert.That(Index(b), Is.LessThan(Index(a)));

        // 같은 깊이로 돌아오면 먼저 선 쪽이 다시 뒤다.
        a.Depth = DepthLevelLabels.Mid;
        _order.Apply(a.Space);
        Assert.That(Index(a), Is.LessThan(Index(b)));
    }

    [Test]
    public void 무대마다_따로_센다()
    {
        CharacterRigRefs main = Stand("stage00", DepthLevelLabels.Close);
        CharacterRigRefs plate = Stand("stage01", DepthLevelLabels.Far);
        CharacterRigRefs actor = Stand("stage01", DepthLevelLabels.Mid);

        Assert.That(main.RigRoot.parent, Is.EqualTo(_stages.Get("stage00").RigMount));
        Assert.That(Index(plate), Is.LessThan(Index(actor)), "컷인 판은 그 무대의 인물 뒤");
        Assert.That(Index(main), Is.EqualTo(0), "다른 무대의 리그는 이 무대의 차례에 끼지 않는다");
    }
}
