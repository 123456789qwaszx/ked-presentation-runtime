using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 에피소드 재생기 — 대본 목록(ScriptCatalog)의 구운 에피소드로 칸을 차례로 돈다(docs/PLAN_runtime-owns-script.md 2 ~ 4단계).
/// 재생 단위가 부르는 자리(IEpisodeNodeRunner) · 넘김의 계약(ILineAdvance) · 에피소드의 소식(IEpisodeEvents) ·
/// 줄 찾기(IScriptLineLookup)를 함께 든다.
///
///   RunNodeAsync(이름)
///     회차 하나를 연다 → 에피소드를 찾는다 → 굽지 못한 에피소드면 소리 내고 돌지 않는다 → 조건을 푼다(맞지 않으면 돌지 않는다 —
///     줄로 가기가 열어 둔 에피소드는 묻지 않는다: OpenConditions)
///     → 칸을 차례로:
///        줄        그 줄의 넘김 신호 둘을 만들고 줄을 보이는 자리(LinePresentationHost)에 넘긴다 — 넘어갈 때까지
///        바로 실행  브리지에 넘긴다(surface_layout …)
///        들름      그 에피소드를 같은 길로 돌고 이 자리로 돌아온다
///
///   StopAsync — 기다리지 않는다(3단계). 회차를 끝냈다고 적고 그 자리에서 돌려준다.
///     도는 줄은 버린다(LinePresentationHost.Abandon) — 다음 프레임에 스스로 빠져나오되, 끝난 회차의 것이라
///     새 회차의 상태(넘김 신호 · 도는 중인가)도, 줄을 보이는 자리의 공유 상태도 건드리지 않는다.
///     그래서 되감기 · 다시 재생의 길(정지 → 무대 비움 → 장면 루트부터 다시 → 표적 줄)이 한 프레임 안에 이어진다 —
///     프레임이 끝날 때까지 화면은 직전의 것 그대로다. 장면 루트에서 무대를 세우는 구조는 그대로다.
/// </summary>
public sealed class EpisodeScriptRunner : IEpisodeNodeRunner, ILineAdvance, IEpisodeEvents, IScriptLineLookup
{
    private const string Tag = "[구운 대본]";

    // 들름 안의 들름 — 대본의 고리를 막는다. 디렉터의 분기 카드는 한 겹이다.
    private const int MaxDetourDepth = 8;

    // 노드 하나를 도는 회차. 끝난 회차의 것은 무엇도 지금 회차를 건드리지 않는다.
    private sealed class Session
    {
        public readonly CancellationTokenSource Stop = new();
        public readonly TaskCompletionSource<bool> Done = new();

        // 지금 줄의 넘김 신호 — 서두르기는 다음 줄에, 다음 줄은 정지에 이어져 있다.
        public CancellationTokenSource Next;
        public CancellationTokenSource Hurry;

        public bool Ended;
    }

    private readonly ScriptCatalog _scripts;
    private readonly LinePresentationHost _lines;
    private readonly StageCommandBridge _bridge;

    // 조건이 읽는 스탯 — 키 → 지금 값. 조립 루트가 진행을 세운 뒤 꽂는다(UseStatReader).
    private Func<string, int> _readStat;

    // 조건을 묻지 않고 도는 에피소드 — 줄로 가기(미리 보기)가 표적 줄에 닿는 데 필요한 것만 연다(OpenConditions). 평소에는 비어 있다.
    private readonly HashSet<string> _openEpisodes = new(StringComparer.Ordinal);

    // 지금 회차. 없으면 null.
    private Session _session;

    public EpisodeScriptRunner(ScriptCatalog scripts, LinePresentationHost lines, StageCommandBridge bridge)
    {
        _scripts = scripts ?? throw new ArgumentNullException(nameof(scripts));
        _lines = lines ?? throw new ArgumentNullException(nameof(lines));
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
    }

    public bool IsRunning => _session != null;

    public event Action<string> EpisodeStarted;
    public event Action PlaybackCompleted;

    public bool TryFindLine(string lineId, out EpisodeLine line)
    {
        return _scripts.TryFindLine(lineId, out line);
    }

    /// <summary>조건이 읽는 스탯을 꽂는다 — 진행의 지금 상태(없는 키 · 진행 없음이면 던진다).</summary>
    public void UseStatReader(Func<string, int> readStat) => _readStat = readStat;

    /// <summary>
    /// 이 에피소드들은 조건을 묻지 않고 돈다 — 줄로 가기(미리 보기 — docs/PLAN_player.md §5.3)가 표적 줄에 닿는 데 필요한 것만 넘긴다.
    /// 스탯은 건드리지 않는다 — 다른 에피소드의 조건은 평소처럼 푼다. 부를 때마다 앞의 목록을 갈아 든다:
    /// null이나 빈 목록이면 모두 닫는다(평소의 재생). 회차를 여는 쪽이 회차마다 부른다.
    /// </summary>
    public void OpenConditions(IEnumerable<string> episodeNames)
    {
        _openEpisodes.Clear();

        if (episodeNames == null)
            return;

        foreach (string name in episodeNames)
            _openEpisodes.Add(name);
    }

    public Task RunNodeAsync(string nodeName)
    {
        if (_session != null)
            throw new InvalidOperationException($"{Tag} '{nodeName}' — 이미 도는 에피소드가 있다. 멈춘 뒤에 연다.");

        Session session = new();
        _session = session;

        _ = RunSessionAsync(session, nodeName);
        return session.Done.Task;
    }

    /// <summary>회차를 끝낸다 — 기다리지 않는다. 돌려주는 작업은 이미 끝나 있다.</summary>
    public Task StopAsync()
    {
        Session session = _session;

        if (session == null)
            return Task.CompletedTask;

        session.Stop.Cancel();
        _lines.Abandon();

        End(session);
        return Task.CompletedTask;
    }

    public void RequestNextLine() => _session?.Next?.Cancel();

    public void RequestHurryUpLine() => _session?.Hurry?.Cancel();

    private async Task RunSessionAsync(Session session, string nodeName)
    {
        try
        {
            await RunEpisodeAsync(session, nodeName, 0);

            // 끝까지 갔다 — 마지막 줄의 화면 작업과 넘김 기다림을 놓는다.
            // 도는 줄이 없으니 기다리지 않는다. 멈춘 회차는 StopAsync가 이미 했다.
            if (!session.Ended)
            {
                await _lines.EndAsync();
                Raise(PlaybackCompleted, nodeName);
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"{Tag} '{nodeName}' — 에피소드를 돌다 예외: {ex}");
        }
        finally
        {
            End(session);
        }
    }

    private async Task RunEpisodeAsync(Session session, string name, int depth)
    {
        if (!_scripts.TryGetEpisode(name, out EpisodeScript episode))
        {
            Debug.LogError($"{Tag} '{name}' — 대본 목록에 없다. 돌 것이 없다.");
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

        Raise(EpisodeStarted, name);

        foreach (EpisodeStep step in episode.Steps)
        {
            if (session.Ended)
                return;

            switch (step.Kind)
            {
                case EpisodeStepKind.Line:
                    await RunLineAsync(session, step.Line);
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

                    await RunEpisodeAsync(session, step.DetourTarget, depth + 1);
                    break;
            }
        }
    }

    private async Task RunLineAsync(Session session, EpisodeLine line)
    {
        session.Next = CancellationTokenSource.CreateLinkedTokenSource(session.Stop.Token);
        session.Hurry = CancellationTokenSource.CreateLinkedTokenSource(session.Next.Token);

        try
        {
            await _lines.RunLineAsync(line, new LineAdvanceTokens(session.Next.Token, session.Hurry.Token));
        }
        catch (OperationCanceledException)
        {
            // 정지 · 넘김 — 줄은 스스로 정리하고 빠져나왔다.
        }
        catch (Exception ex)
        {
            // 줄 하나가 던져도 다음 칸은 돈다 — 예외는 남기고 넘어간다.
            Debug.LogError($"{Tag} {line.Source} 줄을 보이다 예외: {ex}");
        }

        // 버려진 줄의 신호는 놓아 둔다 — 아직 그 줄이 쥐고 있을 수 있다(늦게 빠져나온다). 회차와 함께 버려진다.
        if (session.Ended)
            return;

        session.Hurry.Dispose();
        session.Next.Dispose();
        session.Hurry = null;
        session.Next = null;
    }

    private bool IsConditionMet(EpisodeScript episode)
    {
        if (episode.Condition == null)
            return true;

        // 줄로 가기가 열어 둔 에피소드 — 조건을 풀지 않는다.
        if (_openEpisodes.Contains(episode.Name))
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

    // 소식을 낸다 — 받는 쪽의 예외는 재생을 막지 않는다.
    private static void Raise(Action<string> handler, string name)
    {
        try
        {
            handler?.Invoke(name);
        }
        catch (Exception ex)
        {
            Debug.LogError($"{Tag} '{name}' — 에피소드에 들어선 소식을 받는 쪽이 던졌다: {ex}");
        }
    }

    private static void Raise(Action handler, string name)
    {
        try
        {
            handler?.Invoke();
        }
        catch (Exception ex)
        {
            Debug.LogError($"{Tag} '{name}' — 재생이 끝난 소식을 받는 쪽이 던졌다: {ex}");
        }
    }

    private static int NoStatReader(string key)
        => throw new InvalidOperationException($"스탯을 읽는 함수가 꽂히지 않았다(stat(\"{key}\")) — 조립 루트가 UseStatReader를 부른다.");

    // 회차를 끝낸다 — 한 번만. 지금 회차였으면 비우고, 기다리는 쪽(재생 단위)에 끝났다고 알린다.
    private void End(Session session)
    {
        if (session.Ended)
            return;

        session.Ended = true;

        if (ReferenceEquals(_session, session))
            _session = null;

        session.Done.TrySetResult(true);
    }
}
