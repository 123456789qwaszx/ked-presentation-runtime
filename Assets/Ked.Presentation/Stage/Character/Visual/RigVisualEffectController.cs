using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

// Runtime material owner for a rig's UI Image (character portrait / background sprite).
// POCO (not MonoBehaviour): created by the rig's Setup command, held in {Character,Background}RigRefs.VisualEffect,
// disposed by the matching registry's DestroyRig.
// 주의: runtime material은 rig마다 Instantiate되므로 Dispose가 누락되면 teardown(롤백/seek 리빌드)마다 누수됩니다.
//
// 이 리그의 비주얼(char_visual_* — 어둡게 · 림 · 블러)은 컨트롤러가 의도로 들고 따라간다(IntentTransition) — 커맨드는 목표만 넘긴다.
// 블러는 리그마다 건다 — 초점 블러(depth_focus_on) · 층 블러(stage_blur)는 걷었다(docs/PLAN_slot-depth.md D15).
//
// 어둡게(dim · stage_dim all)는 모양과 다른 축이다 — 그래픽의 색(꼭짓점 색)에 검정을 곱한다. 셰이더가 텍스처에 꼭짓점 색을 곱하므로
// 머티리얼 없이도 듣는다. 출처 둘(슬롯 · 무대)을 곱한다: 밝기 = (1 − 슬롯) × (1 − 무대). RigDimSystem이 쓴다.
public sealed class RigVisualEffectController : IDisposable
{
    public readonly struct Style
    {
        public readonly float Dim;
        public readonly Color DimTintColor;
        public readonly float OuterRim;
        public readonly float InnerRim;
        public readonly Color OuterRimColor;
        public readonly Color InnerRimColor;
        public readonly float Blur;

        public Style(
            float dim,
            Color dimTintColor,
            float outerRim,
            float innerRim,
            Color outerRimColor,
            Color innerRimColor,
            float blur)
        {
            Dim = Mathf.Clamp01(dim);
            DimTintColor = dimTintColor;
            OuterRim = Mathf.Clamp01(outerRim);
            InnerRim = Mathf.Clamp01(innerRim);
            OuterRimColor = outerRimColor;
            InnerRimColor = innerRimColor;
            Blur = Mathf.Clamp01(blur);
        }

        public static Style Lerp(Style from, Style to, float t)
        {
            t = Mathf.Clamp01(t);

            return new Style(
                Mathf.Lerp(from.Dim, to.Dim, t),
                Color.Lerp(from.DimTintColor, to.DimTintColor, t),
                Mathf.Lerp(from.OuterRim, to.OuterRim, t),
                Mathf.Lerp(from.InnerRim, to.InnerRim, t),
                Color.Lerp(from.OuterRimColor, to.OuterRimColor, t),
                Color.Lerp(from.InnerRimColor, to.InnerRimColor, t),
                Mathf.Lerp(from.Blur, to.Blur, t));
        }
    }

    private const float DimBrightness = 0.62f;
    private const float DimSaturation = 0.70f;
    private static readonly Color DefaultDimTintColor = new(0.50f, 0.50f, 0.78f, 1f);

    private static readonly Color DefaultOuterRimColor = Color.white;
    private const float OuterRimWidth = 0.0025f;
    private const float OuterRimSoftness = 0.8f;

    private static readonly Color DefaultInnerRimColor = Color.white;
    private const float InnerRimWidth = 0.003f;
    private const float InnerRimSoftness = 0.8f;

    private static readonly int DimAmountId = Shader.PropertyToID("_DimAmount");
    private static readonly int DimBrightnessId = Shader.PropertyToID("_DimBrightness");
    private static readonly int DimSaturationId = Shader.PropertyToID("_DimSaturation");
    private static readonly int DimTintColorId = Shader.PropertyToID("_DimTintColor");

    private static readonly int RimAmountId = Shader.PropertyToID("_RimAmount");
    private static readonly int RimColorId = Shader.PropertyToID("_RimColor");
    private static readonly int RimWidthId = Shader.PropertyToID("_RimWidth");
    private static readonly int RimSoftnessId = Shader.PropertyToID("_RimSoftness");

    private static readonly int InnerRimAmountId = Shader.PropertyToID("_InnerRimAmount");
    private static readonly int InnerRimColorId = Shader.PropertyToID("_InnerRimColor");
    private static readonly int InnerRimWidthId = Shader.PropertyToID("_InnerRimWidth");
    private static readonly int InnerRimSoftnessId = Shader.PropertyToID("_InnerRimSoftness");


    private static readonly int BlurAmountId = Shader.PropertyToID("_BlurAmount");

    // 셰이더 그래프의 Boolean Keyword(Multi Compile). 꺼져 있으면 밉+5탭 경로가 변형에서 통째로 빠진다.
    private const string BlurKeyword = "_BLUR";

    // 0에 가까운 값까지 켜 두면 눈에 안 보이는 블러 때문에 비싼 변형을 쓰게 된다.
    private const float BlurKeywordThreshold = 0.001f;

    private readonly Image _targetImage;

    // 같은 runtime material을 함께 쓰는 두 번째 그래픽(캐릭터 초상의 위 겹).
    // 없을 수 있다 — 그래픽이 하나뿐인 리그라면 null이다(배경도 지금은 캐릭터 리그라 둘 다 있다).
    private readonly Image _companionImage;

    private Material _runtimeMaterial;

    private float _dimAmount;
    private float _outerRimAmount;
    private float _innerRimAmount;

    private Color _dimTintColor;
    private Color _outerRimColor;
    private Color _innerRimColor;

    private float _blurAmount;

    // 어둡게 — 슬롯의 세기(전환은 여기서 갖는다)와 무대의 세기(RigDimSystem이 써 준다).
    private float _slotDim;
    private float _stageDim;

    // 이 리그에 딸려 선 그림(이모지) — 초상과 같은 밝기를 받는다. 부서진 것은 쓸 때 잊는다.
    private readonly List<Image> _dimFollowers = new();

    private readonly IntentTransition<Style> _styleTransition;
    private readonly IntentTransition<float> _slotDimTransition;

    public float DimAmount => _dimAmount;
    public float OuterRimAmount => _outerRimAmount;
    public float InnerRimAmount => _innerRimAmount;
    public float BlurAmount => _blurAmount;

    public Color DimTintColor => _dimTintColor;
    public Color OuterRimColor => _outerRimColor;
    public Color InnerRimColor => _innerRimColor;

    public Style PresentedStyle => new(
        _dimAmount,
        _dimTintColor,
        _outerRimAmount,
        _innerRimAmount,
        _outerRimColor,
        _innerRimColor,
        _blurAmount);

    public bool IsStyleTransitioning => _styleTransition.IsTransitioning;

    public float SlotDim => _slotDim;
    public float StageDim => _stageDim;
    public bool IsSlotDimTransitioning => _slotDimTransition.IsTransitioning;

    /// <summary>어둡게가 남긴 밝기(선형) — (1 − 슬롯) × (1 − 무대). 1 = 그대로, 0 = 검정.</summary>
    public float Brightness => (1f - _slotDim) * (1f - _stageDim);

    public RigVisualEffectController(
        Image targetImage,
        Material sourceMaterial,
        Image companionImage = null)
    {
        _targetImage = targetImage;
        _companionImage = companionImage;

        _dimTintColor = DefaultDimTintColor;
        _outerRimColor = DefaultOuterRimColor;
        _innerRimColor = DefaultInnerRimColor;

        _styleTransition = new IntentTransition<Style>(PresentedStyle, () => PresentedStyle, ApplyStyle, Style.Lerp, this);
        _slotDimTransition = new IntentTransition<float>(0f, () => _slotDim, ApplySlotDim, Mathf.Lerp, this);

        if (targetImage == null)
        {
            Debug.LogWarning("[RigVisualEffectController] targetImage is null.");
            return;
        }

        if (sourceMaterial == null)
        {
            Object context = targetImage;

            Debug.LogWarning(
                "[RigVisualEffectController] sourceMaterial is null. " +
                "Check the Resources path in the rig's Setup command.",
                context);
            return;
        }

        Image runtimeNameSource = targetImage;

        _runtimeMaterial = Object.Instantiate(sourceMaterial);
        _runtimeMaterial.name = $"{sourceMaterial.name}_Runtime_{runtimeNameSource.name}";

        if (targetImage != null)
            targetImage.material = _runtimeMaterial;

        if (_companionImage != null)
            _companionImage.material = _runtimeMaterial;

        ApplyStaticStyle();
        ApplyDynamicValues();

        MarkMaterialDirty();
    }

    public void FollowStyle(in Style style, float duration, EaseKind ease) => _styleTransition.Follow(style, duration, ease);
    public void SnapStyle(in Style style) => _styleTransition.Snap(style);
    public void AccelerateStyle(float speedUpMultiplier) => _styleTransition.Accelerate(speedUpMultiplier);

    public void FollowSlotDim(float amount, float duration, EaseKind ease) => _slotDimTransition.Follow(Mathf.Clamp01(amount), duration, ease);
    public void SnapSlotDim(float amount) => _slotDimTransition.Snap(Mathf.Clamp01(amount));

    // 무대의 세기 — 전환은 RigDimSystem이 갖고, 여기는 보이는 값만 받는다.
    public void SetStageDim(float amount)
    {
        _stageDim = Mathf.Clamp01(amount);
        ApplyBrightness();
    }

    private void ApplySlotDim(float amount)
    {
        _slotDim = Mathf.Clamp01(amount);
        ApplyBrightness();
    }

    // 꼭짓점 색은 감마로 적는다 — 선형 색 공간에서는 UI가 선형으로 바꿔 곱하므로, 밝기(선형)를 감마로 옮겨 적어야
    // 검은 판을 투명도 α로 덮던 것(아래 밝기 ×(1 − α))과 같은 화면이 된다.
    private void ApplyBrightness()
    {
        float brightness = Brightness;

        float gray = QualitySettings.activeColorSpace == ColorSpace.Linear
            ? Mathf.LinearToGammaSpace(brightness)
            : brightness;

        ApplyGray(_targetImage, gray);
        ApplyGray(_companionImage, gray);

        for (int i = _dimFollowers.Count - 1; i >= 0; i--)
        {
            if (_dimFollowers[i] == null)
                _dimFollowers.RemoveAt(i);
            else
                ApplyGray(_dimFollowers[i], gray);
        }
    }

    /// <summary>
    /// 이 리그에 딸려 선 그림을 어둡게에 올린다 — 지금 밝기로 바로 맞추고, 그 뒤의 변화도 따라간다.
    /// 그림이 부서지면 스스로 잊는다(따로 내리지 않는다). 슬롯에 서는 이모지가 쓴다.
    /// </summary>
    public void AddDimFollower(Image image)
    {
        if (image == null || _dimFollowers.Contains(image))
            return;

        _dimFollowers.Add(image);
        ApplyBrightness();
    }

    private static void ApplyGray(Image image, float gray)
    {
        if (image == null)
            return;

        image.color = new Color(gray, gray, gray, image.color.a);
    }

    private void ApplyStyle(Style style)
    {
        _dimAmount = style.Dim;
        _dimTintColor = style.DimTintColor;
        _outerRimAmount = style.OuterRim;
        _innerRimAmount = style.InnerRim;
        _outerRimColor = style.OuterRimColor;
        _innerRimColor = style.InnerRimColor;
        _blurAmount = style.Blur;

        Refresh();
    }

    private void Refresh()
    {
        if (_runtimeMaterial == null)
            return;

        ApplyDynamicValues();
        MarkMaterialDirty();
    }

    // 스타일은 생성 시 한 번만 기록. tween마다 반복하지 않음.
    private void ApplyStaticStyle()
    {
        if (_runtimeMaterial == null)
            return;

        ApplyStaticStyleTo(_runtimeMaterial);
        PushMaterialToGraphics();
    }

    private void ApplyDynamicValues()
    {
        if (_runtimeMaterial == null)
            return;

        ApplyDynamicValuesTo(_runtimeMaterial);
        PushMaterialToGraphics();
    }

    public void Dispose()
    {
        // material 파괴 전에 이 컨트롤러가 소유한 전환을 먼저 정리.
        // (tween target이 POCO이므로 KillTweenOnHierarchy로는 잡히지 않는다.)
        _styleTransition.Stop();
        _slotDimTransition.Stop();
        CommandTweens.Stop(this);

        if (_runtimeMaterial != null)
        {
            Object.Destroy(_runtimeMaterial);
            _runtimeMaterial = null;
        }
    }

    private void MarkMaterialDirty()
    {
        if (_targetImage != null)
            _targetImage.SetMaterialDirty();

        if (_companionImage != null)
            _companionImage.SetMaterialDirty();
    }

    private void ApplyDynamicValuesTo(Material material)
    {
        material.SetFloat(DimAmountId, _dimAmount);
        material.SetColor(DimTintColorId, _dimTintColor);

        material.SetFloat(RimAmountId, _outerRimAmount);
        material.SetColor(RimColorId, _outerRimColor);

        material.SetFloat(InnerRimAmountId, _innerRimAmount);
        material.SetColor(InnerRimColorId, _innerRimColor);

        material.SetFloat(BlurAmountId, _blurAmount);

        // 캐시한 on/off로 가드하지 않는다 — materialForRendering은 Mask 등에 의해 새로 만들어질 수 있고,
        // 그때 키워드가 빠지면 Keyword의 Off 분기로 떨어진다.
        if (_blurAmount > BlurKeywordThreshold)
            material.EnableKeyword(BlurKeyword);
        else
            material.DisableKeyword(BlurKeyword);
    }

    private void ApplyStaticStyleTo(Material material)
    {
        material.SetFloat(DimBrightnessId, DimBrightness);
        material.SetFloat(DimSaturationId, DimSaturation);

        material.SetFloat(RimWidthId, OuterRimWidth);
        material.SetFloat(RimSoftnessId, OuterRimSoftness);

        material.SetFloat(InnerRimWidthId, InnerRimWidth);
        material.SetFloat(InnerRimSoftnessId, InnerRimSoftness);
    }

    // Mask 등에 의해 Canvas가 서브 Material을 생성했을 때, 실제 사용하는 것과 Image의 Material을 같게 함.
    private void PushMaterialToGraphics()
    {
        PushMaterialToGraphic(_targetImage);
        PushMaterialToGraphic(_companionImage);
    }

    private void PushMaterialToGraphic(Image image)
    {
        if (image == null)
            return;

        image.SetMaterialDirty();

        Material renderingMaterial = image.materialForRendering;
        if (renderingMaterial == null)
            return;

        ApplyStaticStyleTo(renderingMaterial);
        ApplyDynamicValuesTo(renderingMaterial);

        image.canvasRenderer.SetMaterial(renderingMaterial, image.mainTexture);
    }
}
