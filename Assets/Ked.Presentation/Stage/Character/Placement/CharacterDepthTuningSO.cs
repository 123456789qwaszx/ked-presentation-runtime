using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>깊이 하나에서 풀린 값 — 초상의 DepthOffset(Y)과 DepthScale(배율)에 쓴다.</summary>
[Serializable]
public struct CharacterDepthPresetValue
{
    public Vector2 depthY;

    public float depthScale;
}

/// <summary>깊이의 앵커 하나 — "깊이 얼마일 때 배율 · Y는 이것".</summary>
[Serializable]
public struct CharacterDepthAnchor
{
    [Tooltip("깊이(level 눈금 — 설계 구간 0 ~ 20. far 0 · back 10 · mid 14 · front 16 · close 20).")]
    public float depth;

    [Tooltip("그 깊이에서의 배율.")]
    public float scale;

    [Tooltip("그 깊이에서의 Y(px — 위가 +).")]
    public float y;

    public CharacterDepthAnchor(float depth, float scale, float y)
    {
        this.depth = depth;
        this.scale = scale;
        this.y = y;
    }
}

/// <summary>
/// 깊이 → 크기 · Y. 앵커의 목록 하나다(docs/PLAN_slot-depth.md §4) — 깊이마다 앵커를 놓으면 그 사이는 코어 AnchorCurve가
/// 앵커의 값만으로 부드럽게 잇는다(접선을 저장하지 않는다). 양 끝 밖은 끝 기울기로 이어 간다.
/// 라벨(far · mid …)은 독립된 값이 아니라 이 곡선 위의 눈금이다(코어 DepthLevelLabels).
/// 재생 · 폴드 · 툴의 미리보기가 같은 함수를 지난다 — 덤프는 presets/depth.json.
/// 앵커는 깊이 리그 도구(Ked/깊이 리그)로 화면을 보며 잡는다.
/// </summary>
[CreateAssetMenu(menuName = "CPS/CharRig/Tuning/Character Depth Tuning", fileName = "CharacterDepthTuning")]
public sealed class CharacterDepthTuningSO : ScriptableObject
{
    [Tooltip("깊이의 앵커 — 차례는 상관없다(깊이 순으로 읽는다). 같은 깊이가 둘이면 뒤의 것을 쓴다.")]
    public List<CharacterDepthAnchor> anchors = DefaultAnchors();

    // 곡선에 넘길 꼴(깊이 오름차순의 배열 셋) — 앵커가 바뀌면 다시 편다.
    [NonSerialized] private float[] _depths;
    [NonSerialized] private float[] _scales;
    [NonSerialized] private float[] _ys;

    /// <summary>
    /// 눈금 다섯에 앵커 하나씩. mid(14)가 항등(배율 1 · Y 0)이다 — 슬롯은 처음 깊이의 크기로 서므로(docs/PLAN_slot-depth.md C5),
    /// 깊이를 적지 않은 인물이 스키마 크기 그대로 서게 기준을 mid에 둔다(2026-12-12).
    /// 옛 곡선(층이 있던 때의 꺾은선 — mid 1.708 · −664)을 배율은 1.708로 나누고 Y는 +664 옮긴 값이다.
    /// 깊이 사이의 배율 비와 Y의 차(무대 px)는 그대로다.
    /// </summary>
    public static List<CharacterDepthAnchor> DefaultAnchors() => new()
    {
        new CharacterDepthAnchor(DepthLevelLabels.Far, 0.50351f, 784f),
        new CharacterDepthAnchor(DepthLevelLabels.Back, 0.80796f, 224f),
        new CharacterDepthAnchor(DepthLevelLabels.Mid, 1f, 0f),
        new CharacterDepthAnchor(DepthLevelLabels.Front, 1.09602f, -112f),
        new CharacterDepthAnchor(DepthLevelLabels.Close, 1.28806f, -336f),
    };

    public CharacterDepthPresetValue ResolveLevel(float levelValue)
    {
        if (_depths == null)
            Rebuild();

        // 앵커가 없으면 그려진 크기 그대로 — 배율 1 · Y 0.
        if (_depths.Length == 0)
            return new CharacterDepthPresetValue { depthY = Vector2.zero, depthScale = 1f };

        return new CharacterDepthPresetValue
        {
            depthY = new Vector2(0f, AnchorCurve.Evaluate(_depths, _ys, levelValue)),
            depthScale = DepthAnchors.ClampScale(AnchorCurve.Evaluate(_depths, _scales, levelValue)),
        };
    }

    /// <summary>앵커를 코드에서 고친 뒤 부른다(깊이 리그 도구) — 다음 ResolveLevel이 새 앵커로 푼다.</summary>
    public void Invalidate() => _depths = null;

    private void OnValidate() => Invalidate();

    private void Rebuild()
    {
        IReadOnlyList<CharacterDepthAnchor> list = anchors ?? new List<CharacterDepthAnchor>();

        DepthAnchors.Sorted(list, a => a.depth, a => a.scale, a => a.y, out _depths, out _scales, out _ys);
    }
}
