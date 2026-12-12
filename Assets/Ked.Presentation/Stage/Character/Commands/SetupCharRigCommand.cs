using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
public sealed class SetupCharRigCommandSpec : CommandSpecBase
{
    [Header("Role / Slot")]
    [Tooltip("Rig registration key. Also used as prefix: 'hill' -> 'hill_'.")]
    public string roleKey;

    [Tooltip("CharacterRig prefab used for command presentation. " +
             "Empty fields bake a complete rig from CharacterRigSchema at runtime. " +
             "Prefab the baked result when you need performance setup, external systems, response targets, or shot helpers.")]
    public RectTransform rigPrefab;

    [Header("Stage / Depth")]
    public string stage = StageKeyParser.DefaultStage;

    [Tooltip("처음 깊이(level 눈금 — far 0 · back 10 · mid 14 · front 16 · close 20). 그리는 차례와 카메라 반응을 정한다. 크기는 depth를 적을 때 따른다.")]
    public float depth = Ked.Presentation.Core.DepthLevelLabels.Mid;

    [Tooltip("Base root name. Final name is '{rolePrefix}{rigRootName}'.")]
    public string rigRootName = "CharacterRig";

    [Header("Background")]
    [Tooltip("배경으로 세운다(bg_spawn). 배경은 캐스팅하지 않은 슬롯이다 — " +
             "배역 있는 슬롯을 덮으면 배역을 풀고 경고한다.")]
    public bool asBackground;

    [Tooltip("폴드 밖 — 코어가 접지 않는 리그(컷인 판 · 팝업 그림). 등가성 하네스가 캡처하지 않는다. " +
             "대본 어휘가 아니다 — 파서가 cutin_open · popup을 풀 때만 켠다(docs/PLAN_stage-visibility.md §3.5).")]
    public bool outsideFold;

    public string ResolvedRolePrefix
    {
        get
        {
            if (string.IsNullOrEmpty(roleKey))
                return "";

            return roleKey.EndsWith("_", StringComparison.Ordinal)
                ? roleKey
                : $"{roleKey}_";
        }
    }
}

public sealed class SetupCharRigCommand : CommandBase
{
    private const string VisualEffectMaterialPath = "VisualEffects/M_UICharacterVisual";

    private readonly CharRigSlotResolver _slotResolver;
    private readonly CharacterRigBuilder _rigBuilder;
    private readonly PresentationShotResponseSystem _shotResponse;
    private readonly RigDimSystem _rigDim;
    private readonly RigDrawOrder _drawOrder;
    private readonly SlotDepthSystem _slotDepth;
    private readonly SetupCharRigCommandSpec _spec;

    protected override SkipPolicy SkipPolicy => SkipPolicy.ExecuteEvenIfSkipping;

    private readonly PresentationStage _stage;

    public SetupCharRigCommand(
        PresentationStage stage,
        CharRigSlotResolver slotResolver,
        CharacterRigBuilder rigBuilder,
        PresentationShotResponseSystem shotResponse,
        RigDimSystem rigDim,
        RigDrawOrder drawOrder,
        SlotDepthSystem slotDepth,
        SetupCharRigCommandSpec spec)
    {
        _stage = stage;
        _slotResolver = slotResolver;
        _rigBuilder = rigBuilder;
        _shotResponse = shotResponse;
        _rigDim = rigDim;
        _drawOrder = drawOrder;
        _slotDepth = slotDepth;
        _spec = spec;
    }

    protected override IEnumerator ExecuteInner(CommandRunScope scope)
    {
        SetupCharRigCommandSpec spec = _spec;

        string rigKey = spec.roleKey;
        string rolePrefix = spec.ResolvedRolePrefix;

        // 배경 = 캐스팅하지 않은 슬롯. 배역이 남으면 `fade_in hana`이 배경을 페이드한다.
        // 코어 StageReducer.Background도 같은 자리에서 배역을 푼다.
        if (spec.asBackground && _stage.castRegistry.TryPeekCharacter(rigKey, out string castCharacter))
        {
            Debug.LogWarning(
                $"[SetupCharRigCommand] 배경 '{rigKey}'가 배역 있는 슬롯(캐릭터 '{castCharacter}')을 덮는다 — 배역을 푼다. " +
                "배경과 캐릭터는 같은 키 공간이다. 다른 키를 쓰려던 것이 아닌지 확인할 것.");

            _stage.castRegistry.UncastCharRig(rigKey);
        }

        // 슬롯 키가 캐스팅된 캐릭터 키와 같으면, 그 키로 부르는 명령은 캐릭터 쪽 슬롯으로 풀린다
        // (CharacterRigResolver — 캐릭터 키가 먼저). 이 리그에는 닿지 않는다. 조용히 두지 않는다.
        if (_stage.castRegistry.TryGetSlotKey(rigKey, out string characterSlot) &&
            !string.Equals(characterSlot, rigKey, StringComparison.Ordinal))
        {
            Debug.LogWarning(
                $"[SetupCharRigCommand] 슬롯 키 '{rigKey}'가 캐스팅된 캐릭터 키와 같다(그 캐릭터는 슬롯 '{characterSlot}'). " +
                $"'{rigKey}'로 부르는 명령은 슬롯 '{characterSlot}'으로 간다 — 이 리그를 움직이려면 다른 키를 쓸 것.");
        }

        // 재선언 = 새 리그(옛 리그는 Register가 부순다). 새 리그는 좌우 반전 전이다 — 배역의 방향도 되돌린다.
        // 그대로 두면 바인딩은 Left인데 그림은 Right라, 다음 mirror 토글이 아무것도 바꾸지 않는다.
        if (_stage.characterRigs.TryPeekRig(rigKey, out _) &&
            _stage.castRegistry.TryPeekFacing(rigKey, out CharacterFacing previousFacing) &&
            previousFacing != CharacterFacing.Right)
        {
            _stage.castRegistry.SetFacing(rigKey, CharacterFacing.Right);
        }

        RectTransform rigRoot = _rigBuilder.BuildCharacterRigRoot(
            spec.rigPrefab,
            rolePrefix,
            spec.rigRootName);

        RigSpaceRefs space = _slotResolver.Resolve(spec.stage);
        rigRoot.SetParent(space.Mount, false);

        _rigBuilder.BindRefsFromRoot(rigRoot, rolePrefix, out CharacterRigRefs refs);
        refs.StandIn(space);

        // 처음 깊이 — 세울 때 적은 숫자(level 눈금 — 생략값은 인물 mid · 배경 far. 컷인 판은 far · 팝업 그림은 close).
        // 배경(과 배경 방식으로 서는 판 · 그림)은 크기를 깊이에 맡기지 않는다. 코어 StageReducer.SpawnSlot과 같은 값이다.
        refs.Depth = spec.depth;
        refs.DepthDrivesSize = !spec.asBackground;
        refs.IsBackground = spec.asBackground;

        // 인물은 처음 깊이의 크기 · Y로 선다 — 깊이 숫자 하나가 크기의 근거다(docs/PLAN_slot-depth.md C5).
        _slotDepth.ApplySize(refs);

        // 샷이 이미 움직여 있으면 새 리그도 제 깊이만큼의 카메라 반응으로 선다.
        _shotResponse.ApplyResponseTo(refs);

        // 배경은 화면 전체를 덮는다 — 리그 안의 그래픽 전부(본 그림·위 겹)가 클릭을 받지 않게 한다.
        // 위 겹(CharacterPortraitSpriteOverlay_Image)은 스프라이트 없이 화면 크기로 늘어나 있어 그대로면 레이캐스트를 받는다.
        if (spec.asBackground)
        {
            foreach (Graphic graphic in rigRoot.GetComponentsInChildren<Graphic>(true))
                graphic.raycastTarget = false;
        }

        Material sourceMaterial = Resources.Load<Material>(VisualEffectMaterialPath);
        refs.VisualEffect = new RigVisualEffectController(
            refs.CharacterPortraitSprite_Image,
            sourceMaterial,
            refs.CharacterPortraitSpriteOverlay_Image);

        // 무대가 이미 어두우면(stage_dim all) 새 리그도 그 세기로 선다.
        _rigDim.ApplyTo(refs);

        _stage.characterRigs.Register(rigKey, refs, spec.outsideFold);

        // 그리는 차례 — 깊이 순, 같은 깊이는 먼저 선 쪽이 뒤. 장부에 오른 뒤에 맞춘다.
        _drawOrder.Stand(refs);

        //StripRolePrefixForBake(rigRoot, rolePrefix, spec.rigRootName);
        yield break;
    }

    #region Helpers

    private static void StripRolePrefixForBake(RectTransform rigRoot, string rolePrefix, string rigRootName)
    {
        if (rigRoot == null)
            return;

        if (string.IsNullOrEmpty(rolePrefix))
            return;

        StripPrefixRecursive(rigRoot, rolePrefix);

        rigRoot.name = rigRootName;
    }

    private static void StripPrefixRecursive(Transform root, string rolePrefix)
    {
        if (root.name.StartsWith(rolePrefix, StringComparison.Ordinal))
            root.name = root.name.Substring(rolePrefix.Length);

        for (int i = 0; i < root.childCount; i++)
            StripPrefixRecursive(root.GetChild(i), rolePrefix);
    }

    #endregion
}