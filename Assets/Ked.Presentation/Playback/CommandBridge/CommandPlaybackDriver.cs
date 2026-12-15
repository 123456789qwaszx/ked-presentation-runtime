using System.Collections.Generic;
using Ked.Presentation.Core;

public sealed class CommandPlaybackDriver
{
    private readonly CommandExecutor _executor;
    private readonly ICommandRunScopeProvider _scopeProvider;

    // 이 줄이 실행기의 스텝을 열었나 — 처음 실행하는 묶음이 연다.
    // 여는 것이 앞 단위의 남은 전환을 마무리하는 경계다. 그 뒤의 묶음은 덧붙는다(docs/PLAN_line-anchor.md A13).
    private bool _unitOpened;

    // 이 단위에서 기다리는 명령(pause · screen_cover)을 실행했나 — 다음 앵커의 관문(AR3 ①)이 본다.
    // 기다림이 없는 줄은 명령이 그 자리에서 다 시작되므로 관문이 볼 것이 없다.
    private bool _unitHasWaits;

    private CommandRunScope CurrentScope => _scopeProvider?.CurrentScope;

    public CommandPlaybackDriver(CommandExecutor executor, ICommandRunScopeProvider scopeProvider)
    {
        _executor = executor;
        _scopeProvider = scopeProvider;
    }

    // 새 줄에 들어선다 — 이 줄이 처음 실행하는 묶음이 실행기의 스텝을 연다.
    public void BeginUnit()
    {
        _unitOpened = false;
        _unitHasWaits = false;
    }

    public bool UnitHasWaits => _unitHasWaits;

    // 앵커 하나의 명령을 실행한다. 이 줄의 첫 묶음이면 실행기의 스텝을 열고, 그 뒤의 묶음은 덧붙는다.
    public void PlayInStep(IReadOnlyList<CommandSpecBase> specs, ICommandBatchObserver observer = null)
    {
        Play(new List<CommandSpecBase>(specs), observer);
    }

    private void Play(List<CommandSpecBase> specs, ICommandBatchObserver observer)
    {
        for (int i = 0; i < specs.Count && !_unitHasWaits; i++)
            _unitHasWaits = specs[i] != null && specs[i].wait;

        CommandRunScope scope = CurrentScope;

        if (_unitOpened)
        {
            // 스텝 경계를 치지 않는다 — 앞 묶음의 아직 도는 전환을 마무리하지 않는다.
            _executor.PlaySpecsInStep(specs, scope, observer);
            return;
        }

        _unitOpened = true;
        _executor.PlaySpecs(specs, scope, observer);
    }
}
