using System.Collections.Generic;
using Ked.Presentation.Core;

public sealed class YarnPlaybackDriver
{
    private readonly CommandExecutor _executor;
    private readonly ICommandRunScopeProvider _scopeProvider;

    // <<at 표지 명령>> — 다음 대사 줄의 것. 줄에 들어갈 때 그 줄의 앵커로 가져간다(InlineCommandTrack.Begin).
    // 붙을 줄이 없이 노드가 끝나면 대본의 오류다 — 실행하지 않고 버린다(ScenePresentation).
    private readonly List<AtCommand> _collectedAt = new();

    // <<gap 이름 길이>> — 다음 대사 줄의 앵커에 붙는 간격(docs/PLAN_line-anchor.md A8). <<at>>과 같이 줄에 들어갈 때 가져간다.
    private readonly List<GapCommand> _collectedGaps = new();

    // 이 줄이 실행기의 스텝을 열었나 — 처음 실행하는 묶음이 연다.
    // 여는 것이 앞 단위의 남은 전환을 마무리하는 경계다. 그 뒤의 묶음은 덧붙는다(docs/PLAN_line-anchor.md A13).
    private bool _unitOpened;

    // 이 단위에서 기다리는 명령(pause · screen_cover)을 실행했나 — 다음 앵커의 관문(AR3 ①)이 본다.
    // 기다림이 없는 줄은 명령이 그 자리에서 다 시작되므로 관문이 볼 것이 없다.
    private bool _unitHasWaits;

    private CommandRunScope CurrentScope => _scopeProvider?.CurrentScope;

    public YarnPlaybackDriver(CommandExecutor executor, ICommandRunScopeProvider scopeProvider)
    {
        _executor = executor;
        _scopeProvider = scopeProvider;
    }

    public void EnqueueAt(in AtCommand at) => _collectedAt.Add(at);

    public IReadOnlyList<AtCommand> CollectedAt => _collectedAt;

    // 쌓인 <<at>>을 가져간다 — 쓴 순서.
    public List<AtCommand> TakeCollectedAt()
    {
        var ats = new List<AtCommand>(_collectedAt);
        _collectedAt.Clear();
        return ats;
    }

    public void EnqueueGap(in GapCommand gap) => _collectedGaps.Add(gap);

    // 쌓인 <<gap>>을 가져간다 — 쓴 순서.
    public List<GapCommand> TakeCollectedGaps()
    {
        var gaps = new List<GapCommand>(_collectedGaps);
        _collectedGaps.Clear();
        return gaps;
    }

    // 새 줄에 들어선다 — 이 줄이 처음 실행하는 묶음이 실행기의 스텝을 연다.
    public void BeginUnit()
    {
        _unitOpened = false;
        _unitHasWaits = false;
    }

    public bool UnitHasWaits => _unitHasWaits;

    // 앵커 하나의 명령을 실행한다. 이 줄의 첫 묶음이면 실행기의 스텝을 열고, 그 뒤의 묶음은 덧붙는다.
    public void PlayInStep(IReadOnlyList<CommandSpecBase> specs)
    {
        Play(new List<CommandSpecBase>(specs));
    }

    private void Play(List<CommandSpecBase> specs)
    {
        for (int i = 0; i < specs.Count && !_unitHasWaits; i++)
            _unitHasWaits = specs[i] != null && specs[i].wait;

        CommandRunScope scope = CurrentScope;

        if (_unitOpened)
        {
            // 스텝 경계를 치지 않는다 — 앞 묶음의 아직 도는 전환을 마무리하지 않는다.
            _executor.PlaySpecsInStep(specs, scope);
            return;
        }

        _unitOpened = true;
        _executor.PlaySpecs(specs, scope);
    }

    // 줄에 붙지 못하고 남은 <<at>> · <<gap>>을 실행하지 않고 버린다. 버린 <<at>>이 있으면 개수와 첫 명령을 돌려준다(로그용).
    public bool TryDiscardPending(out int count, out string summary)
    {
        count = _collectedAt.Count;
        _collectedGaps.Clear();

        if (count == 0)
        {
            summary = string.Empty;
            return false;
        }

        summary = $"<<at>>×{count} — {_collectedAt[0]}{(count > 1 ? " …" : "")}";
        _collectedAt.Clear();
        return true;
    }
}
