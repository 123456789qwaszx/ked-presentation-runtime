using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 무대의 기준 화면 — 무대가 서는 노드를 늘 기준 크기로 두고, 화면에 들어가게 통째로 줄인다.
///
/// 왜: 무대의 자리(place · 컷인 · 옆 판의 마스크 · 카메라 반응)는 모두 무대 중심에서 잰 px다. 무대가 화면 크기로 늘어나 있으면
/// 화면비가 바뀔 때 무대의 폭이 바뀌어, 폭에서 세는 것(옆 판의 변)과 중심에서 세는 것(안의 사람)이 서로 어긋나고
/// 좁은 화면에서는 양쪽 끝이 잘린다. 이 노드가 기준 크기를 지키면 어느 화면에서나 같은 무대다 — 남는 곳은 띠가 가린다.
///
///   화면이 기준과 같은 비   그대로(배율 1, 띠 없음)
///   화면이 더 좁다(16:9 …)  폭에 맞춰 줄이고 위아래에 띠
///   화면이 더 넓다          높이에 맞추고 양옆에 띠(기준 밖으로 비치는 배경을 가린다)
///
/// 이 부품은 무대와 화면 효과 층의 **부모**에 단다(예제에서는 PresentationUIRoot가 단다). 대사창 같은 UI는 다른 캔버스라 따르지 않는다.
/// 띠는 이 노드의 바로 다음 형제로 서는 그림 넷이다 — 재생 중에만 있고 씬에 저장되지 않는다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public sealed class StageAspectFrame : MonoBehaviour
{
    private const string BarsName = "StageAspectBars";

    [Tooltip("무대의 기준 크기(캔버스 px). 예: 1920×1080, 원본 재현 씬은 2340×1080. 0이면 아무것도 하지 않는다(화면 크기로 늘어난 채).")]
    [SerializeField] private Vector2 referenceSize;

    [Tooltip("띠의 색.")]
    [SerializeField] private Color barColor = Color.black;

    private RectTransform _rect;
    private RectTransform _parent;
    private RectTransform _bars;

    // 띠 넷 — 왼 · 오른 · 아래 · 위.
    private readonly RectTransform[] _bar = new RectTransform[4];

    private Vector2 _appliedParentSize = new(-1f, -1f);
    private Vector2 _appliedReference;

    public Vector2 ReferenceSize => referenceSize;

    /// <summary>기준 크기를 정하고 바로 맞춘다 — 무대를 세우기 전에 부른다(무대의 폭이 처음부터 기준이게).</summary>
    public void SetReference(Vector2 size)
    {
        referenceSize = size;
        Apply();
    }

    private void OnEnable() => Apply();

    // 화면 크기가 바뀌면 다시 맞춘다 — 이 노드의 크기는 고정이라 부모의 크기를 직접 본다.
    private void Update()
    {
        if (_parent != null && (_parent.rect.size != _appliedParentSize || referenceSize != _appliedReference))
            Apply();
    }

    private void OnDisable()
    {
        if (_bars != null)
            _bars.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_bars != null)
            Destroy(_bars.gameObject);
    }

    private void Apply()
    {
        _rect = (RectTransform)transform;
        _parent = _rect.parent as RectTransform;

        if (_parent == null || !StageAspectFit.IsValid(referenceSize))
            return;

        Vector2 parentSize = _parent.rect.size;
        float scale = StageAspectFit.Scale(parentSize, referenceSize);

        _rect.anchorMin = _rect.anchorMax = _rect.pivot = new Vector2(0.5f, 0.5f);
        _rect.anchoredPosition = Vector2.zero;
        _rect.sizeDelta = referenceSize;
        _rect.localScale = new Vector3(scale, scale, 1f);

        _appliedParentSize = parentSize;
        _appliedReference = referenceSize;

        if (Application.isPlaying)
            LayoutBars(StageAspectFit.Margin(parentSize, referenceSize));
    }

    // 띠 — 부모(화면)에서 무대가 차지하지 않는 곳. 양옆은 높이 전체, 위아래는 폭 전체다.
    private void LayoutBars(Vector2 margin)
    {
        EnsureBars();

        SetBar(_bar[0], new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(margin.x, 0f));
        SetBar(_bar[1], new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(margin.x, 0f));
        SetBar(_bar[2], new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, margin.y));
        SetBar(_bar[3], new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, margin.y));
    }

    private static void SetBar(RectTransform bar, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 size)
    {
        bar.anchorMin = anchorMin;
        bar.anchorMax = anchorMax;
        bar.pivot = pivot;
        bar.anchoredPosition = Vector2.zero;
        bar.sizeDelta = size;

        // 남는 곳이 없으면 그리지 않는다.
        bar.gameObject.SetActive(size.x > 0.5f || size.y > 0.5f);
    }

    private void EnsureBars()
    {
        if (_bars != null)
        {
            _bars.gameObject.SetActive(true);
            _bars.SetSiblingIndex(_rect.GetSiblingIndex() + 1);
            return;
        }

        GameObject root = new(BarsName, typeof(RectTransform)) { hideFlags = HideFlags.DontSave };
        root.layer = gameObject.layer;

        _bars = (RectTransform)root.transform;
        _bars.SetParent(_parent, false);
        _bars.anchorMin = Vector2.zero;
        _bars.anchorMax = Vector2.one;
        _bars.offsetMin = Vector2.zero;
        _bars.offsetMax = Vector2.zero;
        _bars.SetSiblingIndex(_rect.GetSiblingIndex() + 1);

        for (int i = 0; i < _bar.Length; i++)
        {
            GameObject go = new($"Bar_{i}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)) { hideFlags = HideFlags.DontSave };
            go.layer = gameObject.layer;

            Image image = go.GetComponent<Image>();
            image.color = barColor;
            image.raycastTarget = false;

            _bar[i] = (RectTransform)go.transform;
            _bar[i].SetParent(_bars, false);
        }
    }
}

/// <summary>기준 화면의 셈 — 화면(부모) 크기와 기준 크기에서 배율과 남는 곳. 화면 없이 시험한다.</summary>
public static class StageAspectFit
{
    public static bool IsValid(Vector2 reference) => reference.x > 0f && reference.y > 0f;

    /// <summary>기준 크기가 화면에 들어가는 배율 — 폭 · 높이 가운데 더 빠듯한 쪽. 화면이 커도 1을 넘지 않는다(키우지 않는다).</summary>
    public static float Scale(Vector2 screen, Vector2 reference)
    {
        if (!IsValid(reference) || screen.x <= 0f || screen.y <= 0f)
            return 1f;

        return Mathf.Min(1f, Mathf.Min(screen.x / reference.x, screen.y / reference.y));
    }

    /// <summary>무대가 차지하고 남는 곳 — 한쪽 띠의 크기(x는 양옆 띠의 폭, y는 위아래 띠의 높이). 남지 않으면 0.</summary>
    public static Vector2 Margin(Vector2 screen, Vector2 reference)
    {
        float scale = Scale(screen, reference);

        return new Vector2(
            Mathf.Max(0f, (screen.x - reference.x * scale) * 0.5f),
            Mathf.Max(0f, (screen.y - reference.y * scale) * 0.5f));
    }
}
