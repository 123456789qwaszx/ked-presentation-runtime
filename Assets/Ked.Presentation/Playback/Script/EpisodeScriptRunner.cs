using System;
using System.Threading;
using System.Threading.Tasks;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 에피소드 재생기 — 구운 대본(ScriptBook)으로 에피소드의 칸을 차례로 돈다(docs/PLAN_runtime-owns-script.md 2단계).
/// 재생 단위가 Yarn을 부르던 자리(IEpisodeNodeRunner)와 넘김의 계약(ILineAdvance)의 구운 표 쪽이다.
///
///   RunNodeAsync(이름)
///     에피소드를 찾는다 → 굽지 못한 에피소드면 소리 내고 돌지 않는다 → 조건을 푼다(맞지 않으면 돌지 않는다)
///     → 칸을 차례로:
///        줄        그 줄의 넘김 신호 둘을 만들고 줄을 보이는 자리(LinePresentationHost)에 넘긴다 — 넘어갈 때까지
///        바로 실행  브리지에 넘긴다(surface_layout …)
///        들름      그 에피소드를 같은 길로 돌고 이 자리로 돌아온다
///   StopAsync    정지 신호 → 지금 줄의 신호도 끊긴다 → 줄이 빠져나오고 칸 돌기가 멈출 때까지 기다린다
///
/// 되감기는 아직 옛 길이다(멈춤 → 비움 → 처음부터 → 줄 시크) — 3단계에서 커서로 바꾼다.
/// </summary>
public sealed class EpisodeScriptRunner : IEpisodeNodeRunner, ILineAdvance
{
    private const string Tag = "[구운 대본]";

    // 들름 안의 들름 — 대본의 고리를 막는다. 디렉터의 분기 카드는 한 겹이다.
    private const int MaxDetourDepth = 8;

    private readonly ScriptBook _book;
    private readonly LinePresentationHost _lines;
    private readonly YarnCommandBridge _bridge;

    // 조건이 읽는 스탯 — 키 → 지금 값. 조립 루트가 진행을 세운 뒤 꽂는다(UseStatReader).
    private Func<string, int> _readStat;

    private CancellationTokenSource _stopCts;
    private Task _running = Task.CompletedTask;

    // 지금 줄의 넘김 신호 — 서두르기는 다음 줄에, 다음 줄은 정지에 이어져 있다.
    private CancellationTokenSource _nextCts;
    private CancellationTokenSource _hurryCts;

    public EpisodeScriptRunner(ScriptBook book, LinePresentationHost lines, YarnCommandBridge bridge)
    {
        _book = book ?? throw new ArgumentNullException(nameof(book));
        _lines = lines ?? throw new ArgumentNullException(nameof(lines));
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
    }

    public bool IsRunning { get; private set; }

    /// <summary>조건이 읽는 스탯을 꽂는다 — Yarn의 stat()과 같은 상태 · 같은 규칙(없는 키 · 진행 없음이면 던진다).</summary>
    public void UseStatReader(Func<string, int> readStat) => _readStat = readStat;

    public Task RunNodeAsync(string nodeName)
    {
        if (IsRunning)
            throw new InvalidOperationException($"{Tag} '{nodeName}' — 이미 도는 에피소드가 있다. 멈춘 뒤에 연다.");

        _stopCts = new CancellationTokenSource();
        IsRunning = true;

        _running = RunRootAsync(nodeName, _stopCts.Token);
        return _running;
    }

    public async Task StopAsync()
    {
        if (!IsRunning)
            return;

        _stopCts.Cancel();

        // 줄의 화면 작업과 넘김 기다림을 놓고, 도는 줄이 빠져나올 때까지.
        await _lines.EndAsync();

        // 칸 돌기가 멈출 때까지.
        await _running;
    }

    public void RequestNextLine() => _nextCts?.Cancel();

    public void RequestHurryUpLine() => _hurryCts?.Cancel();

    private async Task RunRootAsync(string nodeName, CancellationToken stop)
    {
        try
        {
            await RunEpisodeAsync(nodeName, 0, stop);

            // 끝까지 갔다 — Yarn의 길에서 대화가 끝날 때와 같이 마지막 줄의 화면 작업과 넘김 기다림을 놓는다.
            // 멈춘 길은 StopAsync가 이미 했다.
            if (!stop.IsCancellationRequested)
                await _lines.EndAsync();
        }
        finally
        {
            IsRunning = false;
            ClearLineTokens();

            _stopCts?.Dispose();
            _stopCts = null;
        }
    }

    private async Task RunEpisodeAsync(string name, int depth, CancellationToken stop)
    {
        if (!_book.TryGetEpisode(name, out EpisodeScript episode))
        {
            Debug.LogError($"{Tag} '{name}' — 구운 대본에 없다. 돌 것이 없다.");
            return;
        }

        if (!episode.IsBaked)
        {
            Debug.LogError(
                $"{Tag} '{name}' — 굽지 못한 에피소드라 돌지 않는다 ({episode.File}):\n  " +
                string.Join("\n  ", episode.Refusals));
            return;
        }

        if (!IsConditionMet(episode))
            return;

        foreach (EpisodeStep step in episode.Steps)
        {
            if (stop.IsCancellationRequested)
                return;

            switch (step.Kind)
            {
                case EpisodeStepKind.Line:
                    await RunLineAsync(step.Line, stop);
                    break;

                case EpisodeStepKind.Immediate:
                    if (!_bridge.TryRunImmediate(step.Command))
                        Debug.LogError($"{Tag} {step.Source} <<{step.Command.Name}>> — 바로 실행하는 명령인데 브리지가 모른다.");
                    break;

                case EpisodeStepKind.Detour:
                    if (depth >= MaxDetourDepth)
                    {
                        Debug.LogError($"{Tag} {step.Source} <<detour {step.DetourTarget}>> — 들름이 {MaxDetourDepth}겹을 넘었다(고리?). 들르지 않는다.");
                        break;
                    }

                    await RunEpisodeAsync(step.DetourTarget, depth + 1, stop);
                    break;
            }
        }
    }

    private async Task RunLineAsync(EpisodeLine line, CancellationToken stop)
    {
        _nextCts = CancellationTokenSource.CreateLinkedTokenSource(stop);
        _hurryCts = CancellationTokenSource.CreateLinkedTokenSource(_nextCts.Token);

        try
        {
            await _lines.RunLineAsync(line, new LineAdvanceTokens(_nextCts.Token, _hurryCts.Token));
        }
        catch (OperationCanceledException)
        {
            // 정지 · 넘김 — 줄은 스스로 정리하고 빠져나왔다.
        }
        catch (Exception ex)
        {
            // 줄 하나가 던져도 다음 칸은 돈다 — Yarn의 길과 같다(표현자의 예외는 남기고 넘어간다).
            Debug.LogError($"{Tag} {line.Source} 줄을 보이다 예외: {ex}");
        }
        finally
        {
            ClearLineTokens();
        }
    }

    private bool IsConditionMet(EpisodeScript episode)
    {
        if (episode.Condition == null)
            return true;

        try
        {
            return episode.Condition.IsMet(_readStat ?? NoStatReader);
        }
        catch (Exception ex)
        {
            // 조용히 통과시키지 않는다 — 소리 내고 돌지 않는다.
            Debug.LogError($"{Tag} '{episode.Name}' — 조건 <<if {episode.Condition}>>을 풀지 못해 돌지 않는다: {ex.Message}");
            return false;
        }
    }

    private static int NoStatReader(string key)
        => throw new InvalidOperationException($"스탯을 읽는 함수가 꽂히지 않았다(stat(\"{key}\")) — 조립 루트가 UseStatReader를 부른다.");

    private void ClearLineTokens()
    {
        _hurryCts?.Dispose();
        _hurryCts = null;

        _nextCts?.Dispose();
        _nextCts = null;
    }
}
