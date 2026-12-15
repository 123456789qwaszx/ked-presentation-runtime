using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// 재생 단위 하나의 수명 — 열기, 재생, 정지, 루트부터 다시 달리기.
///
/// 이 저장소는 재생 단위의 루트를 하나만 둔다.
/// 롤백 기록·백로그의 장면 경계·줄 시크는 전부 "지금 단위의 루트"를 기준으로 움직이고,
/// 그 기준이 서고 무너지는 순서를 이 타입 하나가 갖는다.
///
/// 호스트가 말하는 것은 둘뿐이다.
/// - 이 단위에서 무엇을 재생할지 — PlayAsync(nodeName)
/// - 되감을 때 자기 기록을 어디까지 자를지 — RestartFromRootAsync가 돌려주는 롤백 표적 색인
///
/// 순서:
///   열기     정지(이전 단위 정리) → BeginScene → 백로그 장면 경계 → (재개 예약이 있으면) 재개 시크
///   다시     정지 완료 대기 → PrepareReplay → 롤백 표적 소비
///   정지     재생 구간(열기 또는 다시부터)마다 한 번. 진행 중인 정지가 있으면 그것을 돌려준다.
///
/// 재개 예약은 PlaybackMemory.Restore가 건다. 다음에 열리는 단위 하나가 그것을 가져간다 —
/// 호스트는 "기억을 되돌린 뒤 평소처럼 연다"만 하면 된다.
///
/// 정지를 한 구간에 한 번으로 묶는 이유: ScenePresentation.StopAsync는 스코프를 끝낸다.
/// 리플레이 요청과 끝내기 요청이 겹치면 두 번 끝나 버린다.
/// 롤백 기록은 정지에서 비워지므로, 단위를 열 때 정지가 빠지면 롤백 좌표와 백로그 좌표가 어긋난다.
/// </summary>
public sealed class PlaybackUnit
{
    private readonly IPlaybackStage _stage;
    private readonly BacklogRecorder _backlog;
    private readonly RollbackHistory _rollbackHistory;

    private Task _stopTask = Task.CompletedTask;
    private bool _stopIssued;

    // 앞 앵커를 보여 줄지는 이번 실행의 정책이다. 저장되는 LineTarget에는 싣지 않는다.
    private (LineTarget Target, bool PlayPrelude) _pendingResume;

    internal PlaybackUnit(
        IPlaybackStage stage,
        BacklogRecorder backlog,
        RollbackHistory rollbackHistory)
    {
        _stage = stage;
        _backlog = backlog;
        _rollbackHistory = rollbackHistory;
    }

    /// <summary>
    /// 지금 단위 안의 마지막 줄 색인(롤백 좌표). 없으면 -1.
    /// 호스트가 자기 기록(진행 선택 등)에 붙이는 앵커다 — 되감을 때 이 좌표로 자른다.
    /// </summary>
    public int LastHistoryIndex => _rollbackHistory.LastHistoryIndex;

    /// <summary>
    /// 지금 줄 시크(되감기 또는 재개) 중인가. 시크 중에는 화면에 보이는 것이 없다 —
    /// 호스트는 이때 자기 기록(진행 선택 등)으로 자동 응답한다.
    /// </summary>
    public bool IsSeeking => _stage.IsSeeking;

    /// <summary>
    /// 시크를 버리고 일반 재생으로 돌아간다.
    /// 호스트의 기록이 바닥났는데 표적 줄에 아직 닿지 못했을 때 쓴다(대본이 바뀐 경우).
    /// </summary>
    public void AbandonSeek() => _stage.AbandonSeek();

    /// <summary>다음에 열리는 단위가 이 재개 지점까지 시크한다. null이면 예약을 지운다.</summary>
    internal void StageResume(LineTarget resume, bool playPrelude = false)
        => _pendingResume = (resume, playPrelude);

    /// <summary>새 단위를 연다. 이전 단위가 남긴 무대를 먼저 정리한다.</summary>
    public async Task OpenAsync(CancellationToken cancellationToken = default)
    {
        _stopIssued = false;
        await StopAsync();

        // 정리하는 사이 끝내기 요청이 왔다면 열지 않는다. 재개 예약은 다음 열기로 남는다.
        cancellationToken.ThrowIfCancellationRequested();

        _stopIssued = false;

        _stage.BeginScene();
        _backlog.MarkSceneBoundary();

        var (resume, playPrelude) = _pendingResume;
        _pendingResume = default;

        if (resume != null)
            _stage.BeginResume(resume, playPrelude);
    }

    /// <summary>이 단위에서 노드 하나를 재생한다. 정지되면 끝난다.</summary>
    public Task PlayAsync(string nodeName) => _stage.PlayEpisodeAsync(nodeName);

    /// <summary>재생을 멈춘다. 한 구간에 한 번만 실제로 멈추고, 겹친 요청은 같은 작업을 기다린다.</summary>
    /// <remarks>
    /// 정지의 작업은 멈추기 시작하기 전에 자리에 놓는다. 정지가 도는 도중에 들어온 요청도 같은 작업을 기다려야 한다 —
    /// 정지는 기다리지 않고 그 자리에서 노드를 끝내므로(EpisodeScriptRunner — docs/PLAN_runtime-owns-script.md 3단계),
    /// 노드를 기다리던 호스트가 정지 도중에 깨어나 되감기(RestartFromRootAsync)로 들어온다. 그때 아직 끝나지 않은
    /// 이 정지를 기다리지 않으면, 정지의 남은 정리(롤백 기록 비우기 · 스코프 끝내기 …)가 새로 연 재생을 지운다.
    /// </remarks>
    public Task StopAsync()
    {
        if (_stopIssued)
            return _stopTask;

        _stopIssued = true;

        TaskCompletionSource<bool> stopped = new();
        _stopTask = stopped.Task;

        _ = RunStopAsync(stopped);
        return _stopTask;
    }

    private async Task RunStopAsync(TaskCompletionSource<bool> stopped)
    {
        try
        {
            await _stage.StopAsync();
            stopped.TrySetResult(true);
        }
        catch (System.Exception error)
        {
            stopped.TrySetException(error);
        }
    }

    /// <summary>
    /// 같은 단위를 루트부터 다시 달릴 준비를 한다. 롤백 표적이 있으면 그 색인을 돌려준다(없으면 null).
    /// 호스트는 그 색인 뒤의 자기 기록을 자르고 루트 노드부터 다시 재생한다.
    /// 표적 줄까지는 줄 시크가 데려간다.
    /// </summary>
    public async Task<int?> RestartFromRootAsync(CancellationToken cancellationToken = default)
    {
        // 리플레이 요청이 건 정지가 끝날 때까지 기다린다. 아직 안 걸렸다면 여기서 건다.
        await StopAsync();

        cancellationToken.ThrowIfCancellationRequested();

        _stage.PrepareReplay();
        _stopIssued = false;

        return _rollbackHistory.TakeRollbackTarget(out RollbackPoint target)
            ? target.historyIndex
            : null;
    }
}
