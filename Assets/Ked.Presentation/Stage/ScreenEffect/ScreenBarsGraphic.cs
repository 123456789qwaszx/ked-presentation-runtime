using UnityEngine;
using UnityEngine.UI;

// 화면 위아래의 띠 둘을 한 그림으로 그린다 — 높이는 이 그림이 차지한 사각형의 높이에 대한 비(0~1)다.
// 색은 Graphic의 색 그대로다. 클릭을 받지 않는다.
[DisallowMultipleComponent]
[RequireComponent(typeof(CanvasRenderer))]
public sealed class ScreenBarsGraphic : MaskableGraphic
{
    private float _top;
    private float _bottom;

    public float Top => _top;
    public float Bottom => _bottom;

    public void SetBars(float top, float bottom)
    {
        top = Mathf.Clamp01(top);
        bottom = Mathf.Clamp01(bottom);

        if (Mathf.Approximately(top, _top) && Mathf.Approximately(bottom, _bottom))
            return;

        _top = top;
        _bottom = bottom;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();

        Rect rect = GetPixelAdjustedRect();

        AddBar(vh, rect.xMin, rect.yMax - rect.height * _top, rect.xMax, rect.yMax);
        AddBar(vh, rect.xMin, rect.yMin, rect.xMax, rect.yMin + rect.height * _bottom);
    }

    private void AddBar(VertexHelper vh, float xMin, float yMin, float xMax, float yMax)
    {
        if (yMax - yMin <= 0f)
            return;

        int first = vh.currentVertCount;
        Color32 tint = color;

        vh.AddVert(new Vector3(xMin, yMin), tint, Vector2.zero);
        vh.AddVert(new Vector3(xMin, yMax), tint, Vector2.up);
        vh.AddVert(new Vector3(xMax, yMax), tint, Vector2.one);
        vh.AddVert(new Vector3(xMax, yMin), tint, Vector2.right);

        vh.AddTriangle(first, first + 1, first + 2);
        vh.AddTriangle(first + 2, first + 3, first);
    }
}
