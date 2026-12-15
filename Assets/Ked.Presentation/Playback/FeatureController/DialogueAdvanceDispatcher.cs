// 넘김 입력(사용자 · 자동 · 빨리 넘기기)을 받아 관문을 지나 지금 줄을 서두르거나 넘긴다.
// 줄을 넘기는 것은 넘김의 계약(ILineAdvance)이다 — 에피소드 재생기가 구현한다.
public sealed class DialogueAdvanceDispatcher
{
    private AdvanceGate _gate;
    private ILineAdvance _lines;
    private LineDisplayState _lineDisplayState;
    private PlaybackRuntimeState _playbackState;

    public bool IsDialogueRunning =>
        _lines != null &&
        _lines.IsRunning;
    
    /// <summary>
    /// 다음 라인을 요청하기 직전, 등가성 하네스의 관측점으로 사용.
    /// </summary>
    public event System.Action BeforeNextLineDispatched;

    public void Initialize(
        AdvanceGate gate,
        ILineAdvance lines,
        LineDisplayState lineDisplayState,
        PlaybackRuntimeState playbackState)
    {
        _gate = gate;
        _lines = lines;
        _lineDisplayState = lineDisplayState;
        _playbackState = playbackState;
    }

    public void DispatchAdvance() => DispatchAdvance(AdvanceRequestKind.User);
    public void DispatchAutoAdvance() => DispatchAdvance(AdvanceRequestKind.Auto);
    public void DispatchRapidSkipAdvance() => DispatchAdvance(AdvanceRequestKind.RapidSkip);

    // #auto 줄 — 다 보인 줄을 넘긴다(서두르기 없음). 다음 줄을 요청했으면 true.
    // 관문이 막으면(연출 명령 · 시크 · 쿨다운) false — 다음 프레임에 다시. 재생기가 멈췄으면 넘길 것이 없다 — true.
    public bool TryDispatchLineAutoAdvance()
    {
        if (_playbackState.IsTimePreview)
            return false;
        if (!_lines.IsRunning)
            return true;

        if (!_lineDisplayState.IsLineFullyShown)
            return false;

        if (!_gate.TryAccept(AdvanceRequestKind.Auto))
            return false;

        RequestNextLine(AdvanceRequestKind.Auto);
        return true;
    }

    private void DispatchAdvance(AdvanceRequestKind kind)
    {
        if (_playbackState.IsTimePreview)
            return;
        if (kind == AdvanceRequestKind.User && _gate.IsForegroundBusy)
        {
            HurryWhileBusy();
            return;
        }

        // 글 없는 구간(줄의 앞 앵커) — 넘길 줄도 서두를 글도 없다. 스스로 끝난다.
        if (IsTextlessStretch)
            return;

        if (!_gate.TryAccept(kind))
            return;

        if (!_lines.IsRunning)
            return;

        if (!_lineDisplayState.IsLineFullyShown)
        {
            _lines.RequestHurryUpLine();
            _gate.AddCooldownSeconds(_gate.GetCooldownAfterHurryUp(kind));
        }
        else
        {
            RequestNextLine(kind);
        }
    }

    // 전경(pause)이 도는 동안의 사용자 입력 — 클릭하면 언제나 진행된다(PLAN_stage-step-inline-markup.md §7.1).
    //   글이 아직 나오는 줄      글을 서두른다. 스텝은 건드리지 않는다.
    //   글 없는 구간            스텝을 서두른다 — 전경이 끝나 구간이 스스로 끝난다. 줄의 앞 앵커면 남은 앞 앵커가
    //                          모두 끝값으로 놓이고 start부터 제 속도다(docs/PLAN_line-anchor.md A12).
    //   글이 다 나온 줄          스텝을 서두르고, 전경이 끝나는 대로 다음 줄로 넘긴다(#auto와 같은 길).
    // 스텝 서두르기 = 압축 래치: 돌던 pause가 그 자리에서 끝나고 남은 명령은 끝값으로 간다.
    // 이미 돌던 트윈은 다음 줄의 경계가 가속해 끝낸다 — 앞 앵커를 서두른 줄은 start 앞에서(StageStepFlow).
    private void HurryWhileBusy()
    {
        bool stageStep = IsTextlessStretch;

        if (!stageStep && !_lines.IsRunning)
            return;

        if (!_gate.TryAcceptWhileBusy())
            return;

        _gate.AddCooldownSeconds(_gate.GetCooldownAfterHurryUp(AdvanceRequestKind.User));

        if (!stageStep && !_lineDisplayState.IsLineFullyShown)
        {
            _lines.RequestHurryUpLine();
            return;
        }

        _playbackState.HurryStep();

        if (!stageStep)
            _lineDisplayState.SetLineAutoAdvance(true);
    }

    // 글 없이 명령만 도는 구간인가 — 줄의 앞 앵커(대사창이 열리기 전).
    private bool IsTextlessStretch => _lineDisplayState.IsLinePreludeActive;

    private void RequestNextLine(AdvanceRequestKind kind)
    {
        BeforeNextLineDispatched?.Invoke();

        _lines.RequestNextLine();
        _gate.AddCooldownSeconds(_gate.GetCooldownAfterNextLine(kind));
    }
}