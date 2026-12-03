using System.Collections.Generic;

public sealed class DialogueSurfaceState
{
    // 덩이: 같은 종류의 줄이 이어지는 동안 모이는 줄들(docs/PLAN_line-surfaces.md §2).
    // 줄을 모아 보이는 종류(그 줄이 서는 표면이 답한다 — LineSurfaceTraits.Accumulates. 쌓이는 글 · 메신저)만 덩이를 갖는다.
    // 뷰가 아니라 여기가 쥔다: 줄마다 적고(대사창이 그리는 줄 · 시크가 지나가는 줄 모두 — DialogueBoxPresentationController),
    // 장면을 열거나 되감기 · 로드로 루트부터 다시 달릴 때 비운다(Reset). 그래서 표적 줄에서 덩이가 일반 재생과 같다.
    // 다른 종류의 줄이 오면 덩이가 끝난다 — 모으는 종류끼리도 섞이지 않는다.
    private readonly List<SurfaceRunLine> _runBefore = new();
    private SurfaceRunLine _runCurrent;
    private bool _hasRun;
    private DialogueBoxKind _runKind;

    /// <summary>지금 덩이가 있는가 — 지금 줄이 줄을 모아 보이는 종류다.</summary>
    public bool HasRun => _hasRun;

    /// <summary>지금 덩이의 종류. 덩이가 없으면(HasRun이 거짓) 뜻이 없다.</summary>
    public DialogueBoxKind RunKind => _runKind;

    /// <summary>지금 줄 앞의 덩이 줄들(오래된 것부터). 살아 있는 목록이다 — 받은 쪽은 그 자리에서 읽고 들고 있지 않는다.</summary>
    public IReadOnlyList<SurfaceRunLine> RunBefore => _runBefore;

    /// <summary>줄 하나를 적는다 — 줄을 모아 보이는 종류면 덩이에 더하고, 아니면 덩이를 끝낸다. 종류가 바뀌면 새 덩이다.</summary>
    /// <param name="accumulates">그 줄이 서는 표면이 이 종류의 줄을 모아 보이는가(LineSurfaceTraits.Accumulates).</param>
    public void ObserveLine(DialogueBoxKind kind, in SurfaceRunLine line, bool accumulates)
    {
        if (!accumulates)
        {
            ClearRun();
            return;
        }

        if (HasRun && _runKind != kind)
            ClearRun();

        if (_hasRun)
            _runBefore.Add(_runCurrent);

        _runKind = kind;
        _runCurrent = line;
        _hasRun = true;
    }

    private void ClearRun()
    {
        _runBefore.Clear();
        _runCurrent = default;
        _hasRun = false;
    }

    // 오버라이드된 프리셋 키. BoxKind로 결정.
    public string OverrideLayoutKey { get; private set; }

    public bool HasOverride => OverrideLayoutKey != null;

    public void SetLayout(string key)
    {
        // 빈 값을 기본 키로.
        OverrideLayoutKey = DialogueSurfaceLayoutPresetDBSO.NormalizeKey(key);
    }

    public void Reset()
    {
        OverrideLayoutKey = null;
        ClearRun();
    }
}