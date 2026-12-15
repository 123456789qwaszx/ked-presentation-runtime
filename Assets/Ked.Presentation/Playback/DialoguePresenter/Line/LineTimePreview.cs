using System;
using System.Collections.Generic;
using Ked.Presentation.Core;

// 한 줄의 첫 앞 앵커(없으면 start)가 0이다. 목표 시각까지 연출과 글을 한 번만 전진시킨다.
// 대기 명령은 같은 묶음의 뒤 명령과 다음 앵커를 붙잡는다. 타자기는 다음 표지까지 계속 간다.
public sealed class LineTimePreview
{
    private long _targetUs;
    private readonly IReadOnlyList<LineAnchor> _anchors;
    private readonly Action<LineAnchor, LineTimePreview> _open;
    private readonly Action<CommandSpecBase> _play;
    private readonly Action<long> _tickUs;
    private readonly Queue<(long At, CommandSpecBase Spec)> _pending = new();

    private int _next;
    private double _cursor;
    private double _gate;
    private double _commandAt;

    public long NowUs { get; private set; }

    public LineTimePreview(long targetUs, IReadOnlyList<LineAnchor> anchors,
        Action<LineAnchor, LineTimePreview> open, Action<CommandSpecBase> play, Action<long> tickUs)
    {
        Reset(targetUs);
        _anchors = anchors;
        _open = open;
        _play = play;
        _tickUs = tickUs;
    }

    // 같은 줄을 다시 그릴 때 재사용한다. 이전 시각 뒤로 예약했던 명령도 버린다.
    internal void Reset(long targetUs)
    {
        if (targetUs < 0)
            throw new ArgumentOutOfRangeException(nameof(targetUs));

        _targetUs = targetUs;
        _pending.Clear();
        _next = 0;
        _cursor = _gate = _commandAt = 0;
        NowUs = 0;
    }

    // 앵커를 열 때 원래 순서대로 부른다. pause는 spec 없이 시간만 예약한다.
    public void Schedule(CommandSpecBase spec, float waitSeconds = 0f)
    {
        if (spec != null)
            _pending.Enqueue((ToUs(_commandAt), spec));
        _commandAt += Duration(waitSeconds);
        _gate = Math.Max(_gate, _commandAt);
    }

    // false면 아직 앞 앵커 구간이다. 대사창을 열지 않는다.
    public bool RunToStart()
    {
        while (_next < _anchors.Count && _anchors[_next].Kind == LineAnchorKind.Pre)
            if (!OpenNext())
                return false;

        return _next >= _anchors.Count || _anchors[_next].Kind != LineAnchorKind.Start || OpenNext();
    }

    // 각 글자가 나타난 뒤의 대기 시간. 기호 묶음의 중간 글자는 0이다.
    public void RunText(IReadOnlyList<double> delays, Action<int> reveal)
    {
        for (int i = 0; i < delays.Count; i++)
        {
            while (_next < _anchors.Count && _anchors[_next].Position <= i)
                if (!OpenNext())
                    return;

            reveal(i + 1);
            if (!AdvanceTo(_cursor + Duration(delays[i])))
                return;
        }

        // 글 끝 표지와 end. 글이 끝나도 아직 도는 트윈은 목표 시각까지 진행한다.
        while (_next < _anchors.Count)
            if (!OpenNext())
                return;

        FlushThrough(_targetUs);
    }

    private bool OpenNext()
    {
        if (!AdvanceTo(Math.Max(_cursor, _gate)))
            return false;

        LineAnchor anchor = _anchors[_next++];
        _commandAt = _cursor;
        _gate = _cursor + Duration(anchor.Gap);
        _open(anchor, this);
        FlushThrough(NowUs);
        return true;
    }

    private bool AdvanceTo(double seconds)
    {
        // 글자마다 반올림한 대기를 더하지 않는다. 누적 시각을 한 번만 반올림한다.
        _cursor = seconds;
        long at = ToUs(seconds);
        FlushThrough(Math.Min(at, _targetUs));
        return at <= _targetUs;
    }

    private void FlushThrough(long until)
    {
        while (_pending.Count > 0 && _pending.Peek().At <= until)
        {
            var next = _pending.Dequeue();
            TickTo(next.At);
            _play(next.Spec);
        }
        TickTo(until);
    }

    private void TickTo(long at)
    {
        if (at <= NowUs)
            return;

        long delta = at - NowUs;
        NowUs = at;
        _tickUs(delta);
    }

    private static double Duration(double seconds) =>
        seconds > 0 && !double.IsInfinity(seconds) ? seconds : 0;

    private static long ToUs(double seconds) => seconds >= long.MaxValue / 1000000d
        ? long.MaxValue : (long)Math.Round(seconds * 1000000d, MidpointRounding.AwayFromZero);
}
