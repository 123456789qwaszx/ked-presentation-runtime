using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 그림 팝업 — 화면 위의 그림(docs/PLAN_overlay-screens.md D7). 무대가 아니다: 리그 공간 · 카메라 · 마스크가 없다.
///
///   Popups                모든 무대(본 무대 · 덮는 화면) 위 — mount의 맨 뒤 형제
///     {이름}_Popup        그림 한 장(Image + CanvasGroup). 이름으로 열고 닫는다
///
/// 뒤를 어둡게 하는 것까지 팝업의 일이다 — 열면 서 있는 무대의 리그가 모두 어두워지고(RigDimSystem), 마지막 팝업이 닫히면 돌아온다.
/// 세기 0이면 어둡게 하지 않는다. 장면 경계에서 모두 사라진다(Clear).
/// </summary>
public sealed class PopupLayer
{
    private sealed class Popup
    {
        public GameObject Root;
        public CanvasGroup Group;
        public CommandTween Fade;
        public float Dim;
    }

    private readonly StageRigRegistry _stages;
    private readonly Dictionary<string, Popup> _popups = new(StringComparer.Ordinal);

    private RectTransform _root;

    /// <summary>뒤를 어둡게 할 때 쓰는 시스템 — 조립이 준다(ScenePresentation). 없으면 그림만 띄운다.</summary>
    public RigDimSystem Dim { get; set; }

    public PopupLayer(StageRigRegistry stages)
    {
        _stages = stages ?? throw new ArgumentNullException(nameof(stages));
    }

    public bool IsOpen(string name) => _popups.ContainsKey(name);

    /// <summary>
    /// 연다 — 그림을 세우고 seconds 동안 페이드 인한다(0 이하면 바로). 같은 이름이 열려 있으면 그림을 갈고 다시 페이드 인한다.
    /// 크기는 원본 픽셀 × pictureScale, center는 화면 중심 기준 px. dim은 뒤를 어둡게 하는 세기(0 ~ 1).
    /// </summary>
    public void Open(string name, Sprite sprite, Vector2 center, float pictureScale, float dim, float seconds)
    {
        if (_stages.OverlayMount == null)
        {
            Debug.LogWarning("[PopupLayer] 팝업이 설 곳(OverlayMount)이 없다 — 건너뛴다.");
            return;
        }

        Popup popup = Ensure(name);

        Image image = popup.Root.GetComponent<Image>();
        image.sprite = sprite;
        image.enabled = sprite != null;

        RectTransform rect = (RectTransform)popup.Root.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = sprite != null ? sprite.rect.size : Vector2.zero;
        rect.anchoredPosition = center;
        rect.localScale = new Vector3(pictureScale, pictureScale, 1f);

        popup.Dim = Mathf.Clamp01(dim);
        ApplyDim(seconds);

        Fade(popup, 0f, 1f, seconds, null);
    }

    /// <summary>닫는다 — seconds 동안 페이드 아웃한 뒤 사라진다. 마지막 팝업이면 뒤의 어둡게도 함께 걷힌다. 열려 있지 않으면 false.</summary>
    public bool Close(string name, float seconds)
    {
        if (!_popups.TryGetValue(name, out Popup popup))
            return false;

        // 닫기 시작할 때 장부에서 뺀다 — 뒤의 어둡게가 그림과 함께 걷히고, 같은 이름을 바로 다시 열 수 있다.
        _popups.Remove(name);
        ApplyDim(seconds);

        GameObject root = popup.Root;
        Fade(popup, popup.Group.alpha, 0f, seconds, () => DestroyNode(root));

        return true;
    }

    /// <summary>장면 경계 — 모든 팝업을 바로 치운다. 어둡게는 부른 쪽이 따로 되돌린다(RigDimSystem.ClearImmediate).</summary>
    public void Clear()
    {
        foreach (Popup popup in _popups.Values)
            popup.Fade?.Stop();

        _popups.Clear();

        if (_root == null)
            return;

        // 닫는 중이던 그림까지 함께.
        for (int i = _root.childCount - 1; i >= 0; i--)
            DestroyNode(_root.GetChild(i).gameObject);
    }

    private Popup Ensure(string name)
    {
        if (_popups.TryGetValue(name, out Popup popup))
        {
            popup.Fade?.Stop();
            popup.Fade = null;
            return popup;
        }

        if (_root == null)
        {
            GameObject rootGo = new("Popups", typeof(RectTransform));
            _root = (RectTransform)rootGo.transform;
            _root.SetParent(_stages.OverlayMount, false);
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = _root.offsetMax = Vector2.zero;
        }

        // 덮는 화면은 뒤에 서도 제 차례의 자리로 끼어든다 — 팝업의 뿌리는 늘 맨 뒤(= 맨 위)다.
        _root.SetAsLastSibling();

        GameObject go = new($"{name}_Popup", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        go.transform.SetParent(_root, false);
        go.GetComponent<Image>().raycastTarget = false;

        popup = new Popup { Root = go, Group = go.GetComponent<CanvasGroup>() };
        popup.Group.alpha = 0f;
        popup.Group.blocksRaycasts = false;

        _popups[name] = popup;
        return popup;
    }

    private void Fade(Popup popup, float from, float to, float seconds, Action onEnd)
    {
        popup.Fade?.Stop();
        popup.Fade = null;

        CanvasGroup group = popup.Group;

        if (!(seconds > 0f))
        {
            group.alpha = to;
            onEnd?.Invoke();
            return;
        }

        group.alpha = from;

        popup.Fade = CommandTweens.Play(
            popup.Root,
            seconds,
            progress =>
            {
                if (group != null)
                    group.alpha = from + (to - from) * progress;
            },
            () =>
            {
                popup.Fade = null;
                onEnd?.Invoke();
            });
    }

    // 뒤의 어둡게 — 열린 팝업 가운데 가장 센 값으로, 서 있는 무대 전부에. 열린 팝업이 없으면 0.
    private void ApplyDim(float seconds)
    {
        if (Dim == null)
            return;

        float amount = 0f;

        foreach (Popup popup in _popups.Values)
            amount = Mathf.Max(amount, popup.Dim);

        IReadOnlyList<StageRigRefs> stages = _stages.All;

        for (int i = 0; i < stages.Count; i++)
        {
            if (seconds > 0f)
                Dim.FollowStage(stages[i].StageKey, amount, seconds, EaseKind.Linear);
            else
                Dim.SnapStage(stages[i].StageKey, amount);
        }
    }

    private static void DestroyNode(GameObject go)
    {
        if (go == null)
            return;

        if (Application.isPlaying)
            UnityEngine.Object.Destroy(go);
        else
            UnityEngine.Object.DestroyImmediate(go);
    }
}
