using System;
using Ked.Presentation.Core;
using UnityEngine;

public static class NodeTargetWriter
{
    // NodeTarget의 상태를 코어 값으로 읽음.
    public static RectNodeState Capture(RectTransform rect)
    {
        return new RectNodeState(
            anchoredPosition: rect.anchoredPosition.ToCore(),
            anchorMin: rect.anchorMin.ToCore(),
            anchorMax: rect.anchorMax.ToCore(),
            pivot: rect.pivot.ToCore(),
            sizeDelta: rect.sizeDelta.ToCore(),
            localScale: rect.localScale.ToCore(),
            localEulerAngles: rect.localEulerAngles.ToCore());
    }

    // NodeTarget의 상태를 타겟(Unity.RectTransform)에 적용.
    public static void Write(RectTransform rect, in NodeTarget target)
    {
        if (!IsWritable(target.Kind))
            throw new ArgumentException($"확정 쓰기 대상이 아닌 타깃 종류: {target.Kind}", nameof(target));

        RectNodeState settled = target.ApplyTo(Capture(rect));

        switch (target.Kind)
        {
            case NodeTargetKind.AnchoredPosition:
                rect.anchoredPosition = settled.AnchoredPosition.ToUnity();
                break;

            case NodeTargetKind.LocalScaleXY:
                rect.localScale = settled.LocalScale.ToUnity();
                break;

            case NodeTargetKind.LocalEulerAngles:
                rect.localEulerAngles = settled.LocalEulerAngles.ToUnity();
                break;
        }
    }

    private static bool IsWritable(NodeTargetKind kind)
        => kind == NodeTargetKind.AnchoredPosition
        || kind == NodeTargetKind.LocalScaleXY
        || kind == NodeTargetKind.LocalEulerAngles;
}
