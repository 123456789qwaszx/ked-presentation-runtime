using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 유니티 값 ↔ 코어 값 타입 변환 — 벡터와 노드 상태.
/// </summary>
public static class PresentationCoreConversions
{
    public static Vec2 ToCore(this Vector2 v) => new(v.x, v.y);

    public static Vec3 ToCore(this Vector3 v) => new(v.x, v.y, v.z);

    public static Vector2 ToUnity(this Vec2 v) => new(v.X, v.Y);

    public static Vector3 ToUnity(this Vec3 v) => new(v.X, v.Y, v.Z);

    // RectTransform의 지금 상태를 코어 값으로 읽음. 장부 · 확정 쓰기 · 등가성 캡처가 같은 읽기를 쓴다.
    public static RectNodeState ToCoreState(this RectTransform rect)
        => new(
            anchoredPosition: rect.anchoredPosition.ToCore(),
            anchorMin: rect.anchorMin.ToCore(),
            anchorMax: rect.anchorMax.ToCore(),
            pivot: rect.pivot.ToCore(),
            sizeDelta: rect.sizeDelta.ToCore(),
            localScale: rect.localScale.ToCore(),
            localEulerAngles: rect.localEulerAngles.ToCore());
}