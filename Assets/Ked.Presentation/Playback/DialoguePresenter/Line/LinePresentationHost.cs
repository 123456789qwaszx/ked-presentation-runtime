using System.Collections.Generic;
using System.Threading;
using Ked.Presentation.Core;
using Yarn.Unity;

/// <summary>
/// 줄을 보이는 자리 — 구운 줄(EpisodeLine) 하나를 줄 흐름(LinePresentationFlow)에 넘기고, 그 줄의 화면 수명을 든다.
/// 두 길이 같이 쓴다: 에피소드 재생기(구운 표의 길)와 Yarn 어댑터(CustomLinePresenter — Yarn의 길).
///
/// 든 것:
///   줄의 화면 수명   다음 줄이 화면 작업을 열거나, 줄을 끊거나(AbortCurrentLine), 재생이 끝나면(EndAsync) 무효가 된다.
///   넘김 기다림의 수명   재생이 끝나면 넘김을 기다리던 줄이 풀려나온다.
///   빠져나옴     도는 줄이 실제로 빠져나왔는지 — Yarn의 길의 끝내기(EndAsync)가 기다린다. 없으면 정지 뒤에도 줄이 살아남아
///                다음 재생의 줄을 하나 더 넘길 수 있다.
///   회차         구운 표의 길의 정지(Abandon)는 기다리지 않는다(3단계) — 회차를 올려 도는 줄을 버린다.
///                버려진 줄은 다음 프레임에 스스로 빠져나오되 공유 상태를 건드리지 않는다(LinePresentationContext.IsAbandoned).
/// </summary>
public sealed class LinePresentationHost : ILineAborter
{
    private readonly LinePresentationFlow _flow;
    private readonly PlaybackRuntimeState _playbackState;

    private CancellationTokenSource _lifetimeCts = new();
    private CancellationTokenSource _lineVisualCts;
    private YarnTaskCompletionSource _lineDrain;

    // 버린 횟수 — 줄은 들어설 때의 값을 쥐고, 다르면 버려진 것이다.
    private int _generation;

    public LinePresentationHost(LinePresentationFlow flow, PlaybackRuntimeState playbackState)
    {
        _flow = flow;
        _playbackState = playbackState;
    }

    /// <summary>줄 하나를 보인다 — 넘어가거나(다음 줄) 끊길 때까지.</summary>
    public async YarnTask RunLineAsync(EpisodeLine line, LineAdvanceTokens tokens)
    {
        YarnTaskCompletionSource drain = new();
        _lineDrain = drain;

        try
        {
            int generation = _generation;

            LinePresentationContext ctx = new()
            {
                IsAbandoned = () => generation != _generation,
                Line = line,
                Tags = ToArray(line.Tags),
                Token = tokens,
                ShouldUseImmediateTransition = _playbackState.IsSpeedUpMode,
                IsRapidSkip = _playbackState.IsRapidSkipMode,
            };

            await _flow.RunAsync(
                ctx,
                beginRun: BeginRun,
                waitForAdvance: WaitForAdvanceAsync);
        }
        finally
        {
            drain.TrySetResult();

            if (ReferenceEquals(_lineDrain, drain))
                _lineDrain = null;
        }
    }

    /// <summary>지금 줄의 화면 작업을 끊는다. 그 줄의 run은 무효가 되어 stale 경로로 정리된다.</summary>
    public void AbortCurrentLine() => CancelLineVisual();

    /// <summary>
    /// 도는 줄을 버린다 — 기다리지 않는다(구운 표의 길의 정지 — docs/PLAN_runtime-owns-script.md 3단계).
    /// 화면 작업과 넘김 기다림을 놓고 회차를 올린다. 버려진 줄은 늦게 빠져나오며 아무것도 정리하지 않는다 —
    /// 다음 재생이 무대와 대사창을 처음부터 다시 세운다(ScenePresentation.PrepareReplay).
    /// </summary>
    public void Abandon()
    {
        _generation++;

        CancelLineVisual();
        ResetLifetime();

        _lineDrain = null;
    }

    /// <summary>도는 줄이 있나 — RunLineAsync에 들어가 아직 빠져나오지 않았다.</summary>
    public bool HasLineInFlight => _lineDrain != null;

    /// <summary>재생이 끝났다 — 화면 작업과 넘김 기다림을 놓고, 도는 줄이 빠져나올 때까지 기다린다.</summary>
    public async YarnTask EndAsync()
    {
        CancelLineVisual();
        ResetLifetime();

        YarnTaskCompletionSource drain = _lineDrain;

        if (drain != null)
            await drain.Task;
    }

    /// <summary>조립 루트가 사라질 때 — 남은 기다림을 모두 놓는다.</summary>
    public void Dispose()
    {
        CancelLineVisual();

        _lifetimeCts?.Cancel();
        _lifetimeCts?.Dispose();
        _lifetimeCts = null;
    }

    private LinePresentationRun BeginRun()
    {
        CancelLineVisual();

        _lineVisualCts = CancellationTokenSource.CreateLinkedTokenSource(_lifetimeCts.Token);

        return new LinePresentationRun(_lineVisualCts.Token);
    }

    private async YarnTask WaitForAdvanceAsync(LineAdvanceTokens tokens)
    {
        using CancellationTokenSource cts =
            CancellationTokenSource.CreateLinkedTokenSource(tokens.NextContentToken, _lifetimeCts.Token);

        await YarnTask.WaitUntilCanceled(cts.Token).SuppressCancellationThrow();
    }

    private void ResetLifetime()
    {
        _lifetimeCts?.Cancel();
        _lifetimeCts?.Dispose();
        _lifetimeCts = new CancellationTokenSource();
    }

    private void CancelLineVisual()
    {
        if (_lineVisualCts == null)
            return;

        _lineVisualCts.Cancel();
        _lineVisualCts.Dispose();
        _lineVisualCts = null;
    }

    private static string[] ToArray(IReadOnlyList<string> tags)
    {
        if (tags == null || tags.Count == 0)
            return System.Array.Empty<string>();

        string[] array = new string[tags.Count];

        for (int i = 0; i < tags.Count; i++)
            array[i] = tags[i];

        return array;
    }
}
