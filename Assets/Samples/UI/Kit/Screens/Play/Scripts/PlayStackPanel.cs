using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Ked.Samples.UI
{
    /// <summary>
    /// 재생 화면의 쌓이는 글 — 대사창 없이 왼쪽 위에 한 줄씩 쌓인다. 앞 줄들은 흐리게 남고, 지금 줄이 그 아래에 선다(타자기가 연다).
    /// 프리팹에 없다 — 대사창 틀 바로 아래에 코드로 세운다. 재생 런타임은 모른다.
    /// 재생 쪽 계약(ked 본체의 쌓이는 글 화면)은 앱이 이것 위에 구현한다(ked: KedUIApp/Runtime/Flow/KedStackView).
    ///
    /// 자리 · 글자 크기 · 줄 사이는 화면의 비로 정한다 — 화면이 커지면 글도 같이 커진다.
    /// </summary>
    public sealed class PlayStackPanel
    {
        // 글이 서는 칸 — 화면 폭 · 높이의 비. 위에서부터 아래로 찬다.
        private const float Left = 0.16f;
        private const float Right = 0.84f;
        private const float Top = 0.83f;

        // 글자 크기와 한 줄의 높이 — 화면 높이의 비.
        private const float FontRatio = 0.038f;
        private const float RowRatio = 0.059f;

        // 앞 줄들의 색 — 지금 줄(흰색)보다 흐리다.
        private static readonly Color PreviousColor = new(1f, 1f, 1f, 0.6f);

        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly TMP_Text _previous;
        private readonly TMP_Text _line;

        /// <param name="before">이 형제의 바로 아래(먼저 그려지는 자리)에 선다 — 대사창 틀.</param>
        /// <param name="template">글꼴을 빌릴 글자 — 대사창의 줄.</param>
        public PlayStackPanel(RectTransform before, TMP_Text template)
        {
            _root = NewRect("StackPanel", before.parent);
            _root.SetSiblingIndex(before.GetSiblingIndex());
            _root.anchorMin = Vector2.zero;
            _root.anchorMax = Vector2.one;
            _root.offsetMin = Vector2.zero;
            _root.offsetMax = Vector2.zero;

            _group = _root.gameObject.AddComponent<CanvasGroup>();

            _previous = NewText("Previous", template);
            _previous.color = PreviousColor;

            _line = NewText("Line", template);

            SetShown(false);
        }

        public CanvasGroup Group => _group;

        /// <summary>지금 줄의 글자 — 타자기가 이 글자를 한 자씩 연다.</summary>
        public TMP_Text Line => _line;

        /// <summary>앞 줄들을 흐리게 세우고, 지금 줄을 그 아래에 놓는다. 지금 줄은 한 글자도 보이지 않게 둔다(타자기가 연다).</summary>
        public void Render(IReadOnlyList<string> previous, string current)
        {
            float fontSize = _root.rect.height * FontRatio;
            float lineSpacing = LineSpacing(fontSize);

            _previous.fontSize = fontSize;
            _previous.lineSpacing = lineSpacing;
            _line.fontSize = fontSize;
            _line.lineSpacing = lineSpacing;

            string before = previous == null || previous.Count == 0 ? string.Empty : string.Join("\n", previous);
            _previous.text = before;

            // 지금 줄의 윗변 = 앞 줄들 다음 줄이 놓일 자리 — 같은 글꼴 · 크기 · 줄 사이로 잰 「앞 줄들 + 한 줄」과 「한 줄」의 높이 차.
            float down = 0f;

            if (before.Length > 0)
            {
                float width = _previous.rectTransform.rect.width;
                down = _previous.GetPreferredValues(before + "\n.", width, 0f).y
                       - _previous.GetPreferredValues(".", width, 0f).y;
            }

            _line.rectTransform.offsetMin = Vector2.zero;
            _line.rectTransform.offsetMax = new Vector2(0f, -down);

            _line.text = current ?? string.Empty;
            _line.maxVisibleCharacters = 0;
            _line.ForceMeshUpdate();
        }

        public void SetVisibleImmediate(bool visible)
        {
            KedUIUtil.SetActive(_root, true);
            SetShown(visible);
        }

        /// <summary>켜 두되 보이지 않게 — 페이드 인의 출발점.</summary>
        public void PrepareHidden()
        {
            KedUIUtil.SetActive(_root, true);
            SetShown(false);
        }

        /// <summary>보이기만 바꾼다(알파). 입력은 받지 않는다 — 진행 클릭은 아래의 AdvanceArea가 받는다.</summary>
        public void SetShown(bool visible)
        {
            _group.alpha = visible ? 1f : 0f;
            _group.interactable = false;
            _group.blocksRaycasts = false;
        }

        // TMP의 줄 사이(글자 크기의 1/100 단위) — 한 줄이 화면 높이의 RowRatio가 되게.
        private float LineSpacing(float fontSize)
        {
            TMP_FontAsset asset = _previous.font;

            if (asset == null || fontSize <= 0f || asset.faceInfo.pointSize <= 0f)
                return 0f;

            float natural = fontSize * asset.faceInfo.lineHeight / asset.faceInfo.pointSize;
            return (_root.rect.height * RowRatio - natural) / (fontSize * 0.01f);
        }

        private TMP_Text NewText(string name, TMP_Text template)
        {
            RectTransform rect = NewRect(name, _root);
            rect.anchorMin = new Vector2(Left, 0f);
            rect.anchorMax = new Vector2(Right, Top);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();

            if (template != null)
            {
                text.font = template.font;
                text.fontSharedMaterial = template.fontSharedMaterial;
            }

            text.alignment = TextAlignmentOptions.TopLeft;
            text.textWrappingMode = TextWrappingModes.Normal;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = Color.white;
            text.raycastTarget = false;

            return text;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            GameObject go = new(name, typeof(RectTransform));
            go.layer = parent.gameObject.layer;

            RectTransform rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);

            return rect;
        }
    }
}
