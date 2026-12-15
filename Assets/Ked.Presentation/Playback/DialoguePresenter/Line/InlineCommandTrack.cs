using System.Collections.Generic;
using System.Threading;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 대사 줄에 배치된 연출 명령을 앵커의 순서와 타이밍에 맞춰 실행한다.
///
/// 앵커는 다음 순서로 열린다.
/// Pre → Start → 글 표지(Beat) → End
///
/// 다음 앵커는 이전 앵커의 대기 명령이 끝나고 Gap이 지난 뒤 열린다.
/// 단, 타자기는 글 표지 위치에서만 멈춰 관문을 기다린다.
///
/// 명령은 별도 스텝을 만들지 않고 현재 줄의 스텝에 덧붙인다.
/// </summary>
/// <remarks>
/// 앵커 생성과 순서는 LineBeatSchedule.BuildAnchors가 담당한다.
/// 명령은 실제 앵커가 열릴 때 해석하므로, 대상 슬롯은 그 시점의 무대를 기준으로 판정된다.
///
/// 부르는 차례:
/// Begin → TryPlayNextPreAnchor(StageStepFlow, 앞 앵커마다) → PlayStart
/// → 글자마다 OnCharacterWillAppear → OpenRemainingAsync(줄 끝)
/// 시크로 지나가는 줄은 PlayStart 뒤에 PlayRemaining으로 기다리지 않고 모두 연다.
///
/// 넘어간 줄(cancel)은 기다리지 않고 남은 앵커를 모두 연다 — 끝 상태가 접힘과 같아야 한다.
/// 끊긴 줄(run 무효)은 남은 앵커를 실행하지 않는다.
/// 다음 Begin은 이전 줄의 진행 상태를 초기화한다.
/// </remarks>
public sealed class InlineCommandTrack : ILineRevealHandler
{
    private readonly StageCommandBridge _bridge;
    private readonly CommandPlaybackDriver _playbackDriver;
    private readonly ICommandRunScopeProvider _scopeProvider;
    private readonly PlaybackRuntimeState _playbackState;
    private readonly PlaybackClock _clock;
    private LinePlaybackTrace _trace;

    // 현재 줄의 앵커 — 열리는 차례: Pre → Start → 글 표지 → End
    private IReadOnlyList<LineAnchor> _anchors = new List<LineAnchor>();

    // Start의 자리 — 그 앞이 Pre 앵커다.
    private int _startIndex;

    // 앞으로만 가는 커서 둘 — Pre 앵커의 것과 Start 뒤(글 표지 · End)의 것.
    private int _nextPre;
    private int _next;

    // 비동기 작업이 현재 줄에 속하는지 판별하는 세대 번호
    private int _lineSerial;

    // 첫 클릭으로 글 진행을 서두르는 상태
    private CancellationToken _hurryToken;

    // 마지막으로 연 앵커의 시각과 다음 앵커까지의 최소 간격.
    // 시각은 재생 시계로 잰다 — pause와 같은 배율로 흐른다.
    private double _openedAt;
    private float _gap;

    // 앵커 명령을 현재 스텝에 전달하기 위한 임시 배치
    private readonly List<CommandSpecBase> _batch = new();

    public InlineCommandTrack(
        StageCommandBridge bridge,
        CommandPlaybackDriver playbackDriver,
        ICommandRunScopeProvider scopeProvider,
        PlaybackRuntimeState playbackState,
        PlaybackClock clock)
    {
        _bridge = bridge;
        _playbackDriver = playbackDriver;
        _scopeProvider = scopeProvider;
        _playbackState = playbackState;
        _clock = clock;
    }

    // ----------------------------------------------------------------
    // 줄 초기화
    // ----------------------------------------------------------------

    /// <summary>
    /// 새 줄의 앵커와 진행 상태를 설정한다.
    /// 이전 줄에서 진행 중이던 비동기 작업은 세대 번호가 바뀌어 무효화된다.
    /// </summary>
    public void Begin(EpisodeLine line, CancellationToken hurryToken, LinePlaybackTrace trace = null)
    {
        _trace?.Cancel();
        _trace = trace;
        _lineSerial++;
        _hurryToken = hurryToken;

        _openedAt = _clock.Now;
        _gap = 0f;

        _anchors = line.Anchors ?? new List<LineAnchor>();

        // Start 앞까지가 Pre 앵커다.
        _startIndex = 0;

        while (_startIndex < _anchors.Count &&
               _anchors[_startIndex].Kind == LineAnchorKind.Pre)
        {
            _startIndex++;
        }

        _nextPre = 0;
        _next = _startIndex + 1;
    }

    /// <summary>
    /// 아직 열지 않은 Pre 앵커가 있는지 반환한다.
    /// </summary>
    public bool HasPreAnchors => _nextPre < _startIndex;

    // ----------------------------------------------------------------
    // 앵커 진행
    // ----------------------------------------------------------------

    /// <summary>
    /// 다음 Pre 앵커를 연다.
    /// 관문 대기는 호출 측에서 담당한다.
    /// </summary>
    public bool TryPlayNextPreAnchor()
    {
        if (!HasPreAnchors)
            return false;

        OpenAnchor(_anchors[_nextPre++]);
        return true;
    }

    /// <summary>
    /// Start 앵커를 연다.
    /// 대사창이 열리기 전에 실행된다.
    /// </summary>
    public void PlayStart()
    {
        if (_startIndex < _anchors.Count)
            OpenAnchor(_anchors[_startIndex]);
    }

    /// <summary>
    /// 타자기가 지나가지 않은 나머지 앵커를 관문을 거쳐 연다.
    /// 그 뒤 End의 Gap만큼 머문다 — 넘김을 받기 전의 최소 시간.
    ///
    /// 넘어간 줄(cancel)은 기다리지 않고 남은 앵커를 모두 연다 — 끝 상태가 접힘과 같아야 한다.
    /// 끊긴 줄(run 무효)은 열지 않는다.
    /// </summary>
    public async Awaitable OpenRemainingAsync(
        LinePresentationRun run,
        CancellationToken cancel)
    {
        int serial = _lineSerial;

        while (IsCurrentLine(serial) &&
               run.IsValid &&
               _next < _anchors.Count)
        {
            await WaitForGateAsync(serial, cancel);

            if (!IsCurrentLine(serial) || !run.IsValid)
                return;

            OpenAnchor(_anchors[_next++]);
        }

        // End의 Gap만큼 머문다.
        while (IsCurrentLine(serial) &&
               run.IsValid &&
               !cancel.IsCancellationRequested &&
               IsGapPending)
        {
            await Awaitable.NextFrameAsync();
        }
    }

    /// <summary>
    /// 남은 앵커를 기다리지 않고 모두 연다.
    /// 시크 등 압축 재생 경로에서 사용한다.
    /// </summary>
    public void PlayRemaining()
    {
        while (_next < _anchors.Count)
            OpenAnchor(_anchors[_next++]);
    }

    /// <summary>
    /// 방금 연 앵커의 Gap이 아직 남아 있는지 반환한다.
    /// StageStepFlow가 Pre 앵커를 하나 열 때마다 묻고, 관문(CanPassGate)도 본다.
    /// 압축 재생 또는 글 서두르기 상태에서는 Gap을 기다리지 않는다.
    /// </summary>
    public bool IsGapPending
    {
        get
        {
            if (_gap <= 0f || _hurryToken.IsCancellationRequested)
                return false;

            CommandRunScope scope = _scopeProvider.CurrentScope;

            if (scope == null ||
                scope.IsCancelled ||
                scope.ShouldCompressCommandExecution)
            {
                return false;
            }

            return _clock.Now - _openedAt < _gap;
        }
    }

    // ----------------------------------------------------------------
    // 앵커 실행
    // ----------------------------------------------------------------

    internal LinePreviewSession CreateTimePreview(string lineId, CancellationToken lifetime,
        System.Func<CommandSpecBase, System.Action> capture) =>
        new(lineId, lifetime, _anchors, ReadPreviewAnchor, capture, _playbackDriver.TryApplyPreview);

    // 앵커 하나를 통째로 해석해야 같은 묶음의 slot과 cast가 뒤 명령의 대상 판정에 쓰인다.
    private LinePreviewSession.Batch ReadPreviewAnchor(LineAnchor anchor)
    {
        bool partial = false;
        var specs = new List<CommandSpecBase>();
        foreach (AtCommand at in anchor.Commands)
        {
            switch (at.Command.Name)
            {
                case "voice": case "stop_voice": case "sfx": case "stop_all_sfx": case "bgm": case "stop_bgm":
                    continue;
                case "actor": case "slot": case "cast": case "pose": case "face": case "face_swap":
                case "place": case "char_move_to": case "left": case "right": case "up": case "down": case "move_reset":
                case "focus_move": case "focus_scale": case "focus_reset":
                case "dim": case "stage_dim": case "stage_dim_reset":
                case "fade": case "fade_in": case "fade_out":
                case "bg_spawn": case "bg_sprite": case "bg_move": case "bg_fade_in": case "bg_fade_out":
                case "shot_reset": case "shot_reset_all": case "shot_dolly": case "shot_track":
                case "pause": case "screen_cover": case "screen_cover_clear":
                    if (!_bridge.TryParseInline(at.Command, at.ToString(), specs))
                        partial = true;
                    break;
                default:
                    partial = true;
                    Debug.LogWarning($"[시각 미리 보기] 지원하지 않는 명령을 건너뛴다. {at}");
                    break;
            }
        }

        var cues = new List<(CommandSpecBase, float)>(specs.Count);
        foreach (CommandSpecBase spec in specs)
        {
            if (spec is WaitCommandSpec pause)
                cues.Add((null, pause.duration));
            else if (spec is ScreenCoverCommandSpec cover && cover.wait)
            {
                // 덮개의 트윈만 시작한다. 뒤 명령을 늦추는 일은 시간표가 맡는다.
                cover.wait = false;
                cues.Add((cover, cover.duration));
            }
            else
                cues.Add((spec, 0f));
        }
        return new LinePreviewSession.Batch(cues, partial);
    }

    /// <summary>
    /// 앵커의 명령을 해석해 현재 줄의 스텝에 추가한다.
    /// 이후 다음 앵커가 열릴 수 있는 시각과 Gap을 갱신한다.
    /// </summary>
    private void OpenAnchor(LineAnchor anchor)
    {
        LinePlaybackTrace.Batch observed = _trace?.Open(anchor);
        for (int i = 0; i < anchor.Commands.Count; i++)
        {
            AtCommand at = anchor.Commands[i];
            int before = _batch.Count;
            _bridge.TryParseInline(at.Command, at.ToString(), _batch);
            observed?.Bind(at.Command.Name, i, _batch.Count - before);
        }

        PlayCommandBatch(observed);

        _openedAt = _clock.Now;
        _gap = anchor.Gap;
    }

    /// <summary>
    /// 모아 둔 명령을 현재 스텝에 전달한다.
    /// </summary>
    private void PlayCommandBatch(ICommandBatchObserver observer)
    {
        if (_batch.Count == 0)
            return;

        _playbackDriver.PlayInStep(_batch, observer);
        _batch.Clear();
    }

    // ----------------------------------------------------------------
    // 관문(Gate)
    // ----------------------------------------------------------------

    /// <summary>
    /// 다음 앵커를 열 수 있는지 판단한다.
    ///
    /// ① 이전 앵커의 대기 명령이 끝났는가? — 이 줄에서 기다리는 명령(pause · screen_cover 등)을 실행했을 때만 본다.
    /// ② 이전 앵커의 Gap이 지났는가?
    ///
    /// 글 서두르기 상태에서는 진행 중인 대기 명령을 스텝 서두르기로 끝낸다.
    /// </summary>
    private bool CanPassGate(CancellationToken cancel)
    {
        // 넘어간 줄은 기다리지 않는다 — 열지 말지는 부른 쪽이 정한다.
        if (cancel.IsCancellationRequested)
            return true;

        CommandRunScope scope = _scopeProvider.CurrentScope;

        if (scope == null || scope.IsCancelled)
            return true;

        // 기다리는 명령이 실행 중이면 완료될 때까지 관문을 통과하지 않는다.
        if (_playbackDriver.UnitHasWaits && scope.CommandIsPlaying)
        {
            if (_hurryToken.IsCancellationRequested &&
                !scope.ShouldCompressCommandExecution)
            {
                _playbackState.HurryStep();
            }

            return false;
        }

        return !IsGapPending;
    }

    /// <summary>
    /// 관문이 열릴 때까지 기다린다.
    /// 줄이 바뀌면 이전 줄의 대기를 중단한다.
    /// </summary>
    private async Awaitable WaitForGateAsync(
        int serial,
        CancellationToken cancel)
    {
        while (IsCurrentLine(serial) && !CanPassGate(cancel))
        {
            await Awaitable.NextFrameAsync();
        }
    }

    // ----------------------------------------------------------------
    // 타자기와 앵커 동기화
    // ----------------------------------------------------------------

    /// <summary>
    /// 지정한 글자 위치까지의 앵커를 순서대로 연다.
    /// 각 앵커는 관문을 통과한 뒤 실행된다.
    /// </summary>
    private async Awaitable OpenUpToAsync(
        int characterIndex,
        CancellationToken cancel)
    {
        int serial = _lineSerial;

        while (IsCurrentLine(serial) &&
               _next < _anchors.Count &&
               _anchors[_next].Position <= characterIndex)
        {
            await WaitForGateAsync(serial, cancel);

            // 줄이 바뀌었거나 넘어간 줄이면 여기서 멈춘다 — 넘어간 줄의 남은 앵커는 OpenRemainingAsync가 연다.
            if (!IsCurrentLine(serial) || cancel.IsCancellationRequested)
                return;

            OpenAnchor(_anchors[_next++]);
        }
    }

    // ----------------------------------------------------------------
    // 실행 상태 확인
    // ----------------------------------------------------------------

    /// <summary>
    /// 비동기 작업이 여전히 현재 줄에 속하는지 확인한다.
    /// </summary>
    private bool IsCurrentLine(int serial)
    {
        return serial == _lineSerial;
    }

    // ----------------------------------------------------------------
    // ILineRevealHandler
    // ----------------------------------------------------------------

    void ILineRevealHandler.OnLineDisplayBegin()
    {
    }

    Awaitable ILineRevealHandler.OnCharacterWillAppear(
        int currentCharacterIndex,
        CancellationToken cancellationToken)
    {
        // 현재 글자 위치에 도달한 앵커가 없으면 기다릴 필요가 없다.
        if (_next >= _anchors.Count ||
            _anchors[_next].Position > currentCharacterIndex)
        {
            return AwaitableTasks.Completed;
        }

        return OpenUpToAsync(currentCharacterIndex, cancellationToken);
    }

    void ILineRevealHandler.OnLineDisplayComplete()
    {
    }
}