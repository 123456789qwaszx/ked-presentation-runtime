using UnityEngine;
using UnityEngine.UI;

public static class ScreenEffectRigSchema
{
    public enum Refs
    {
        ScreenOverlay_Root,

        Bars_Graphic,
        Cover_Image,
        Vignette_Image,
        Noise_Image,
        Flash_Image,
    }

    public enum ControllerKind
    {
        None,
        Bars,
        Cover,
        Vignette,
        Noise,
        Flash,
    }

    public sealed class NodeDef
    {
        public Refs Id;
        public Refs? Parent;

        public bool NeedsImage;
        public bool StretchFull = true;

        public ControllerKind Controller;
        public string MaterialResourcesPath;

        public Color InitialImageColor = Color.white;
        public bool RaycastTarget = false;
    }

    public static readonly NodeDef[] Nodes =
    {
        new()
        {
            Id = Refs.ScreenOverlay_Root,
            Parent = null,
        },

        // Node array order is the layer order under the same parent.
        // Bottom -> top.

        // 띠 — 화면 위아래의 검은 띠. 덮개보다 아래다 — 덮으면 띠도 덮인다(docs/PLAN_screen-cover.md §8).
        // 제 그림(ScreenBarsGraphic)으로 그려 Image가 없다.
        new()
        {
            Id = Refs.Bars_Graphic,
            Parent = Refs.ScreenOverlay_Root,
            Controller = ControllerKind.Bars,
        },

        // 덮개 — 무대를 가리는 뚜껑이다. 비네트 · 노이즈 · 플래시는 덮인 화면 위에도 얹힌다
        // (docs/PLAN_screen-cover.md §2.1 · D2). 단색이라 전용 머티리얼이 없다.
        new()
        {
            Id = Refs.Cover_Image,
            Parent = Refs.ScreenOverlay_Root,
            NeedsImage = true,
            Controller = ControllerKind.Cover,
            InitialImageColor = new Color(0f, 0f, 0f, 0f),
            RaycastTarget = false,
        },

        new()
        {
            Id = Refs.Vignette_Image,
            Parent = Refs.ScreenOverlay_Root,
            NeedsImage = true,
            Controller = ControllerKind.Vignette,
            MaterialResourcesPath = "VisualEffects/M_UIScreenVignette",
            RaycastTarget = false,
        },

        new()
        {
            Id = Refs.Noise_Image,
            Parent = Refs.ScreenOverlay_Root,
            NeedsImage = true,
            Controller = ControllerKind.Noise,
            MaterialResourcesPath = "VisualEffects/M_UIScreenNoise",
            RaycastTarget = false,
        },

        new()
        {
            Id = Refs.Flash_Image,
            Parent = Refs.ScreenOverlay_Root,
            NeedsImage = true,
            Controller = ControllerKind.Flash,
            MaterialResourcesPath = "VisualEffects/M_UIScreenFlash",
            RaycastTarget = false,
        },
    };
}

public sealed class ScreenEffectRigRefs
{
    public RectTransform RigRoot { get; }

    public RectTransform ScreenOverlay_Root;

    public RectTransform Bars_Graphic;
    public Image Cover_Image;
    public Image Vignette_Image;
    public Image Noise_Image;
    public Image Flash_Image;

    public ScreenBarsEffectController Bars;
    public ScreenCoverEffectController Cover;
    public ScreenVignetteEffectController Vignette;
    public ScreenNoiseEffectController Noise;
    public ScreenFlashEffectController Flash;

    public ScreenEffectRigRefs(RectTransform rigRoot)
    {
        RigRoot = rigRoot;
    }
}