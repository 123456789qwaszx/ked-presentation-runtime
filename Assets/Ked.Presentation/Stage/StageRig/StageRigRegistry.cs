using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 무대 키 → StageRigRefs. 조립이 본 무대를 세워 등록하고, 커맨드 · 샷 시스템 · 슬롯 리졸버가 여기서 꺼낸다.
///
/// 덮는 화면은 미리 세우지 않는다(docs/PLAN_overlay-screens.md D1) — 대본이 처음 부른 이름으로 그때 선다(OverlayMount가 있을 때).
/// 이름은 자유로운 낱말이다: 옛 대본의 stage01 · stage02도 그저 이름이다. 장면 경계에서 함께 사라진다(DestroyOverlays).
/// OverlayMount가 없으면(시험 · 도구) 없는 무대를 꺼낼 때 예외다.
/// </summary>
public sealed class StageRigRegistry
{
    private readonly StageRigBuilder _builder;
    private readonly Dictionary<string, StageRigRefs> _stages = new(StringComparer.Ordinal);
    private readonly List<StageRigRefs> _ordered = new();

    public StageRigRegistry(StageRigBuilder builder)
    {
        _builder = builder;
    }

    /// <summary>덮는 화면이 설 곳 — 조립이 준다(본 무대와 같은 mount). 없으면 덮는 화면을 그때 세우지 않는다.</summary>
    public RectTransform OverlayMount { get; set; }

    /// <summary>덮는 화면이 새로 섰다 — 틀(창)을 세우는 쪽이 듣는다(StageFrameRegistry).</summary>
    public event Action<StageRigRefs> OverlayBuilt;

    /// <summary>덮는 화면이 곧 사라진다 — 그 안에 선 리그를 장부에서 치우는 쪽이 듣는다(ScenePresentation). 화면은 아직 서 있다.</summary>
    public event Action<StageRigRefs> OverlayDestroying;

    /// <summary>덮는 화면이 사라졌다(닫힘 · 장면 경계).</summary>
    public event Action<string> OverlayDestroyed;

    // 닫는 모션이 돌고 있는 화면 — 모션이 끝나면 부서진다. 그 전에 같은 이름을 다시 부르면 바로 부수고 새로 세운다.
    private readonly HashSet<string> _closing = new(StringComparer.Ordinal);

    /// <summary>
    /// 화면에 그려지는 무대 — 조립이 세운 순서(뒤가 위). 화면 전체에 걸리는 일(마스크 지우기 · 어둡게 · 샷 · 틀 · 캡처)이 이것을 돈다.
    /// 화면 밖 무대(BuildOffscreen — 촬영소)는 여기에 없다.
    /// </summary>
    public IReadOnlyList<StageRigRefs> All => _ordered;

    /// <summary>mount 아래에 무대를 세우고 등록한다. 같은 키가 이미 있으면 예외 — 무대는 한 번만 선다.</summary>
    public StageRigRefs Build(RectTransform mount, string stageKey)
    {
        if (_stages.ContainsKey(stageKey))
            throw new InvalidOperationException($"[StageRigRegistry] 무대 '{stageKey}'는 이미 서 있다.");

        StageRigRefs refs = _builder.Build(mount, stageKey);

        _stages[stageKey] = refs;
        _ordered.Add(refs);

        return refs;
    }

    /// <summary>
    /// 화면 밖 무대를 세운다 — 키로는 꺼낼 수 있지만(리그가 선다) All에는 들지 않는다.
    /// 화면의 무대가 아니므로 화면 전체에 걸리는 명령 · 장면 경계의 되돌리기 · 샷이 건드리지 않는다(docs/PLAN_portrait-capture.md).
    /// </summary>
    public StageRigRefs BuildOffscreen(RectTransform mount, string stageKey)
    {
        if (_stages.ContainsKey(stageKey))
            throw new InvalidOperationException($"[StageRigRegistry] 무대 '{stageKey}'는 이미 서 있다.");

        StageRigRefs refs = _builder.Build(mount, stageKey);

        _stages[stageKey] = refs;

        return refs;
    }

    public StageRigRefs Get(string stageKey)
    {
        // 닫는 중인 화면을 다시 부르면 닫기를 끝내고 새로 세운다 — 사라질 화면에 리그를 세우지 않는다.
        if (_closing.Contains(stageKey))
            DestroyOverlay(stageKey);

        if (_stages.TryGetValue(stageKey, out StageRigRefs refs))
            return refs;

        if (OverlayMount == null || StageRoles.Of(stageKey) == StageRole.Main)
            throw new InvalidOperationException($"[StageRigRegistry] 무대 '{stageKey}'가 없다. 서 있는 무대: {string.Join(", ", _stages.Keys)}");

        return BuildOverlay(stageKey);
    }

    // 덮는 화면을 그 이름으로 세운다. 겹치는 차례는 지금은 이름 순이다(본 무대가 맨 아래) — 옛 대본의 stage01 < stage02 < stage03이
    // 전과 같은 차례로 겹친다. 여닫는 수명이 생기면 연 차례로 바꾼다(docs/PLAN_overlay-screens.md 3단계).
    private StageRigRefs BuildOverlay(string stageKey)
    {
        StageRigRefs refs = _builder.Build(OverlayMount, stageKey);
        _stages[stageKey] = refs;

        int at = _ordered.Count;

        for (int i = 0; i < _ordered.Count; i++)
        {
            if (_ordered[i].Role == StageRole.Overlay && string.CompareOrdinal(stageKey, _ordered[i].StageKey) < 0)
            {
                at = i;
                break;
            }
        }

        _ordered.Insert(at, refs);

        // 바로 아래에 겹칠 무대의 다음 자리에 둔다 — mount의 다른 형제는 건드리지 않는다.
        // 틀(창)은 이 뒤에 서고 무대 루트의 자리를 물려받는다(StageFrameBuilder.EnsureWindow).
        if (at > 0)
            refs.Root.SetSiblingIndex(TopNodeOf(_ordered[at - 1]).GetSiblingIndex() + 1);

        OverlayBuilt?.Invoke(refs);

        return refs;
    }

    /// <summary>
    /// 장면 경계 — 덮는 화면을 모두 부순다. 본 무대와 화면 밖 무대(촬영소)는 남는다.
    /// </summary>
    public void DestroyOverlays()
    {
        for (int i = _ordered.Count - 1; i >= 0; i--)
        {
            if (_ordered[i].Role == StageRole.Overlay)
                DestroyOverlay(_ordered[i].StageKey);
        }
    }

    /// <summary>그 덮는 화면은 닫는 중이다 — 닫는 모션을 건 쪽이 알리고, 모션이 끝나면 DestroyOverlay를 부른다.</summary>
    public void BeginClosing(string stageKey)
    {
        if (_stages.TryGetValue(stageKey, out StageRigRefs stage) && stage.Role == StageRole.Overlay)
            _closing.Add(stageKey);
    }

    /// <summary>
    /// 덮는 화면 하나를 부순다 — 닫으면 안의 것이 함께 사라진다(docs/PLAN_overlay-screens.md D6).
    /// 그 안의 리그는 OverlayDestroying을 듣는 쪽이 장부에서 치운다. 없는 이름 · 본 무대면 아무 일도 없다(여러 번 불러도 된다).
    /// </summary>
    public void DestroyOverlay(string stageKey)
    {
        _closing.Remove(stageKey);

        if (!_stages.TryGetValue(stageKey, out StageRigRefs stage) || stage.Role != StageRole.Overlay || !_ordered.Contains(stage))
            return;

        OverlayDestroying?.Invoke(stage);

        _ordered.Remove(stage);
        _stages.Remove(stageKey);

        // 돌고 있는 모션(마스크 전환 · 창)을 끊은 뒤에 부순다 — 틀은 구독한 쪽이 끊는다.
        stage.Mask.StopMotion();
        OverlayDestroyed?.Invoke(stageKey);

        // 파괴 전에 뗀다 — 같은 프레임에 같은 이름으로 다시 세울 때 이름 찾기가 삭제 예정 노드를 잡지 않게.
        Transform top = TopNodeOf(stage);
        top.SetParent(null, false);

        if (Application.isPlaying)
            UnityEngine.Object.Destroy(top.gameObject);
        else
            UnityEngine.Object.DestroyImmediate(top.gameObject);
    }

    // 그 무대의 맨 위 노드 — 틀이 섰으면 창, 아니면 무대 루트.
    private Transform TopNodeOf(StageRigRefs stage)
    {
        Transform parent = stage.Root.parent;

        return parent != null && parent != OverlayMount && parent.name == StageFrameBuilder.WindowNameOf(stage.StageKey)
            ? parent
            : stage.Root;
    }

    /// <summary>장면 경계 — 무대마다 마스크를 기준 모양으로.</summary>
    public void ResetAllMasksToBaseline()
    {
        for (int i = 0; i < _ordered.Count; i++)
            _ordered[i].Mask.ResetToBaseline();
    }

    /// <summary>이 rect를 품은 무대. 어느 무대에도 없으면 예외 — 무대 밖의 것을 무대 좌표로 재려는 것이다.</summary>
    public StageRigRefs StageOf(Transform rect)
    {
        for (int i = 0; i < _ordered.Count; i++)
        {
            if (rect.IsChildOf(_ordered[i].Root))
                return _ordered[i];
        }

        throw new InvalidOperationException($"[StageRigRegistry] '{rect.name}'은 어느 무대 아래에도 없다.");
    }
}
