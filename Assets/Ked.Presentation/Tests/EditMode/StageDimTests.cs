using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Ked.Presentation.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

// 어둡게(dim · stage_dim · stage_dim_reset) — 리그마다 검정을 곱한다. docs/PLAN_slot-depth.md D14.
// 어느 리그가 어두워지나(무대의 전부 · 슬롯 하나) · 두 출처의 곱 · 나중에 선 리그 · 압축 끝값 · 걷기 · 정지에서 0 · 문법을 고정한다.
public class StageDimTests
{
    private sealed class Pace : ICommandCompressionPolicy
    {
        public bool Compress;
        public bool ShouldCompress => Compress;
    }

    private readonly List<GameObject> _spawned = new();
    private readonly List<Material> _runtimeMaterials = new();
    private StageRigRegistry _stages;
    private CharacterRigRegistry _rigs;
    private RigDimSystem _dim;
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
        _dim = new RigDimSystem(_stages, _rigs);
    }

    [TearDown]
    public void TearDown()
    {
        // 장부의 Clear는 쓰지 않는다 — 리그를 Object.Destroy로 부수는데(재생 중의 경로) 편집 모드에서는 오류다.
        // 리그는 무대(마운트)와 함께 부서지고, 컨트롤러가 만든 런타임 머티리얼만 여기서 거둔다.
        foreach (Material material in _runtimeMaterials)
        {
            if (material != null)
                Object.DestroyImmediate(material);
        }

        _runtimeMaterials.Clear();

        foreach (GameObject go in _spawned)
        {
            if (go != null)
                Object.DestroyImmediate(go);
        }

        _spawned.Clear();
    }

    // SetupCharRigCommand와 같은 배선 — 무대에 세우고, 비주얼 컨트롤러를 달고, 장부에 올린 뒤 무대의 세기를 받는다.
    private CharacterRigRefs BuildRig(string stageKey)
    {
        StageRigRefs stage = _stages.Get(stageKey);
        CharacterRigBuilder builder = new();
        RectTransform rigRoot = builder.BuildCharacterRigRoot();
        rigRoot.SetParent(stage.RigMount, false);

        builder.BindRefsFromRoot(rigRoot, "", out CharacterRigRefs refs);
        refs.StandIn(stage.Space);

        refs.VisualEffect = new RigVisualEffectController(
            refs.CharacterPortraitSprite_Image,
            Resources.Load<Material>("VisualEffects/M_UICharacterVisual"),
            refs.CharacterPortraitSpriteOverlay_Image);

        // 컨트롤러가 복제해 단 머티리얼만 — 원본을 못 읽어 기본 UI 머티리얼이 남아 있으면 건드리지 않는다.
        Material material = refs.CharacterPortraitSprite_Image.material;
        if (material != null && material.name.Contains("_Runtime_"))
            _runtimeMaterials.Add(material);

        _rigs.Register($"{stageKey}_rig_{_rigCount++}", refs);
        _dim.ApplyTo(refs);
        return refs;
    }

    private void Run(StageDimCommandSpec spec, bool compress)
    {
        IEnumerator run = new StageDimCommand(spec, _dim).Execute(new CommandRunScope(new Pace { Compress = compress }));

        // 커맨드는 안쪽 코루틴을 객체로 yield한다 — 한 겹 더 돌린다. 어둡게는 기다리지 않는다.
        while (run.MoveNext())
        {
            if (run.Current is IEnumerator inner)
                while (inner.MoveNext()) { }
        }
    }

    private static StageDimCommandSpec All(float amount, string stage = "stage00")
        => new() { stage = stage, amount = amount, duration = 0f, ease = EaseKind.Linear };

    private static float Gray(float brightness)
        => QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.LinearToGammaSpace(brightness) : brightness;

    [Test]
    public void all은_그_무대에_선_리그_전부다()
    {
        CharacterRigRefs a = BuildRig("stage00");
        CharacterRigRefs b = BuildRig("stage00");
        CharacterRigRefs cutIn = BuildRig("stage01");

        float alphaBefore = a.CharacterPortraitSprite_Image.color.a;

        Run(All(0.45f), compress: false);

        Assert.AreEqual(0.55f, a.VisualEffect.Brightness, 1e-5f);
        Assert.AreEqual(0.55f, b.VisualEffect.Brightness, 1e-5f);
        Assert.AreEqual(1f, cutIn.VisualEffect.Brightness, 1e-5f, "다른 무대(컷인)는 밝다");

        Color color = a.CharacterPortraitSprite_Image.color;
        Assert.AreEqual(Gray(0.55f), color.r, 1e-4f, "그래픽의 색에 검정을 곱한다 — 판을 투명도 0.45로 덮던 것과 같은 밝기");
        Assert.AreEqual(color.r, color.g, 1e-6f);
        Assert.AreEqual(color.r, color.b, 1e-6f);
        Assert.AreEqual(alphaBefore, color.a, 1e-6f, "투명도는 건드리지 않는다");
        Assert.AreEqual(color.r, a.CharacterPortraitSpriteOverlay_Image.color.r, 1e-6f, "위 겹도 같이");
    }

    [Test]
    public void 어두운_무대에_나중에_선_리그도_어둡다()
    {
        Run(All(0.6f), compress: true);

        CharacterRigRefs late = BuildRig("stage00");

        Assert.AreEqual(0.4f, late.VisualEffect.Brightness, 1e-5f);
    }

    [Test]
    public void 슬롯과_무대는_곱하고_서로_지우지_않는다()
    {
        CharacterRigRefs bg = BuildRig("stage00");
        CharacterRigRefs actor = BuildRig("stage00");

        _dim.SnapSlot(bg, 0.5f);
        Assert.AreEqual(0.5f, bg.VisualEffect.Brightness, 1e-5f, "배경만 어둡게");
        Assert.AreEqual(1f, actor.VisualEffect.Brightness, 1e-5f);

        Run(All(0.5f), compress: true);
        Assert.AreEqual(0.25f, bg.VisualEffect.Brightness, 1e-5f, "(1 − 슬롯) × (1 − 무대)");
        Assert.AreEqual(0.5f, actor.VisualEffect.Brightness, 1e-5f);

        Run(All(0f), compress: true);
        Assert.AreEqual(0.5f, bg.VisualEffect.Brightness, 1e-5f, "무대를 걷어도 슬롯의 세기는 남는다");

        _dim.SnapSlot(bg, 0f);
        Assert.AreEqual(1f, bg.VisualEffect.Brightness, 1e-5f);
    }

    [Test]
    public void 딸린_그림_이모지도_같은_밝기를_따른다()
    {
        CharacterRigRefs rig = BuildRig("stage00");

        Run(All(0.5f), compress: true);

        // 어두운 무대에서 뜬 이모지 — 올리는 순간 지금 밝기로 선다.
        GameObject go = new("__Emoji", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(rig.CharacterPortrait_DepthScale, false);
        Image emoji = go.GetComponent<Image>();

        rig.VisualEffect.AddDimFollower(emoji);
        Assert.AreEqual(Gray(0.5f), emoji.color.r, 1e-4f);

        // 그 뒤의 변화도 따라간다.
        _dim.SnapSlot(rig, 0.5f);
        Assert.AreEqual(Gray(0.25f), emoji.color.r, 1e-4f);

        // 부서진 그림은 스스로 잊는다 — 다음 변화에서 예외가 없다.
        Object.DestroyImmediate(go);
        Assert.DoesNotThrow(() => Run(All(0f), compress: true));
    }

    [Test]
    public void 압축_중에는_끝값을_바로_세운다()
    {
        CharacterRigRefs rig = BuildRig("stage00");

        StageDimCommandSpec spec = All(0.7f);
        spec.duration = 2f;

        Run(spec, compress: true);

        Assert.AreEqual(0.7f, _dim.StageAmount("stage00"), 1e-5f, "빨리 넘기기 · 시크로 지나가도 어두운 채");
        Assert.AreEqual(0.3f, rig.VisualEffect.Brightness, 1e-5f);
        Assert.IsFalse(_dim.IsStageTransitioning("stage00"));
    }

    [Test]
    public void reset은_무대와_슬롯의_어둡게를_모두_걷는다()
    {
        CharacterRigRefs a = BuildRig("stage00");
        CharacterRigRefs b = BuildRig("stage01");

        Run(All(0.5f), compress: true);
        Run(All(0.3f, "stage01"), compress: true);
        _dim.SnapSlot(a, 0.4f);

        Run(new StageDimCommandSpec { resetAll = true, duration = 0f }, compress: false);

        Assert.AreEqual(0f, _dim.StageAmount("stage00"));
        Assert.AreEqual(0f, _dim.StageAmount("stage01"));
        Assert.AreEqual(1f, a.VisualEffect.Brightness, 1e-5f);
        Assert.AreEqual(1f, b.VisualEffect.Brightness, 1e-5f);
    }

    [Test]
    public void 정지에서_모두_걷힌다()
    {
        CharacterRigRefs a = BuildRig("stage00");

        Run(All(0.5f), compress: true);
        _dim.SnapSlot(a, 0.4f);

        _dim.ClearImmediate();

        Assert.AreEqual(0f, _dim.StageAmount("stage00"));
        Assert.AreEqual(1f, a.VisualEffect.Brightness, 1e-5f);
    }

    [Test]
    public void 어둡게는_전경이_아니다()
    {
        Assert.IsFalse(new StageDimCommand(All(0.5f), _dim).WaitForCompletion, "기다리지 않는다 — 줄을 넘는다");
    }

    // ── 문법 ─────────────────────────────────────────────────────

    private static List<CommandSpecBase> Parse(string name, params string[] args)
    {
        List<CommandSpecBase> output = new();
        Assert.IsTrue(new StageCommandBridge(null).TryParse(new StageCommand(name, args, "test.yarn:1"), output));
        return output;
    }

    [Test]
    public void 문법_세기_길이_이징_무대()
    {
        StageDimCommandSpec spec = (StageDimCommandSpec)Parse("stage_dim", "0.6", "1s", "OutSine", "stage01")[0];

        Assert.IsFalse(spec.resetAll);
        Assert.AreEqual(0.6f, spec.amount, 1e-5f);
        Assert.AreEqual("stage01", spec.stage);
        Assert.AreEqual(1f, spec.duration, 1e-4f);
        Assert.AreEqual(EaseKind.OutSine, spec.ease);
    }

    [Test]
    public void 문법_생략값_stage00_0점3초_Linear()
    {
        StageDimCommandSpec spec = (StageDimCommandSpec)Parse("stage_dim", "0.45")[0];

        Assert.AreEqual("stage00", spec.stage);
        Assert.AreEqual(0.3f, spec.duration, 1e-4f);
        Assert.AreEqual(EaseKind.Linear, spec.ease);

        StageDimCommandSpec reset = (StageDimCommandSpec)Parse("stage_dim_reset")[0];
        Assert.IsTrue(reset.resetAll);
        Assert.AreEqual(0.3f, reset.duration, 1e-4f);
    }

    [Test]
    public void 문법_길이는_무대보다_앞이다()
    {
        // <<stage_dim 0.2 0fr>> — 0fr는 길이다(무대가 아니다).
        StageDimCommandSpec spec = (StageDimCommandSpec)Parse("stage_dim", "0.2", "0fr")[0];

        Assert.AreEqual("stage00", spec.stage);
        Assert.AreEqual(0f, spec.duration, 1e-4f);
    }

    [Test]
    public void 문법_dim은_슬롯_세기_길이_이징()
    {
        SlotDimCommandSpecCharR spec = (SlotDimCommandSpecCharR)Parse("dim", "bg_main", "0.7", "0.5s", "OutSine")[0];

        Assert.AreEqual("bg_main", spec.roleKey);
        Assert.AreEqual(0.7f, spec.amount, 1e-5f);
        Assert.AreEqual(0.5f, spec.duration, 1e-4f);
        Assert.AreEqual(EaseKind.OutSine, spec.ease);

        SlotDimCommandSpecCharR plain = (SlotDimCommandSpecCharR)Parse("dim", "c1", "0.2")[0];
        Assert.AreEqual(0.3f, plain.duration, 1e-4f);
        Assert.AreEqual(EaseKind.Linear, plain.ease);
    }

    [Test]
    public void 범위_칸은_걷었다()
    {
        // 층을 골라 어둡게 하던 것(stage_dim far …)도, 뜻이 없어진 첫 칸 all도 걷었다 — 첫 칸은 세기다. 읽지 못하면 소리 내고 건너뛴다.
        LogAssert.Expect(LogType.Warning, new Regex("세기가 없거나 숫자가 아니다"));
        Assert.AreEqual(0, Parse("stage_dim", "all", "0.6").Count);

        LogAssert.Expect(LogType.Warning, new Regex("세기가 없거나 숫자가 아니다"));
        Assert.AreEqual(0, Parse("stage_dim", "far", "0.6").Count, "배경만은 <<dim 배경슬롯 세기>>");
    }

    [Test]
    public void 세기가_없으면_건너뛴다()
    {
        LogAssert.Expect(LogType.Warning, new Regex("세기가 없거나 숫자가 아니다"));
        Assert.AreEqual(0, Parse("stage_dim").Count);

        LogAssert.Expect(LogType.Warning, new Regex("세기가 없거나 숫자가 아니다"));
        Assert.AreEqual(0, Parse("dim", "c1").Count);
    }
}
