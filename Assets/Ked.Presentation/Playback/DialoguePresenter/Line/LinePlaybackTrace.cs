using System;
using System.Collections.Generic;
using System.Threading;
using Ked.Presentation.Core;

// 줄 하나를 실제로 실행한 순서다. 이전 줄을 압축한 시간은 빼고, 첫 앵커가 열린 때부터 잰다.
// 열고 있는 줄마다 새로 만든다. 지난 줄의 콜백이 새 줄의 기록을 고칠 수 없다.
public sealed class LinePlaybackTrace
{
    public sealed class Entry
    {
        public string kind;
        public long atUs;
        public string anchor;
        public string anchorKind;
        public string command;
        public int? commandIndex;
        public int? specIndex;
        public bool? compressed;
        public int? visible;
    }

    public sealed class Report
    {
        public readonly int version = 1;
        public readonly string traceId = Guid.NewGuid().ToString("N");
        public string lineId;
        public int occurrence;
        public float initialRate;
        public float? unitsPerSecond;
        public float? speedMultiplier;
        public bool includesSpeaker;
        public bool hurried;
        public int unstartedSpecs;
        public readonly List<Entry> events = new();
    }

    private readonly PlaybackClock _clock;
    private readonly Report _report;
    private Action<Report> _publish;
    private double? _zero;
    private int _pending;
    private bool _displayed;
    private CancellationToken _visual;
    private CancellationToken _hurry;

    public LinePlaybackTrace(PlaybackClock clock, string lineId, int occurrence, Action<Report> publish)
    {
        _clock = clock;
        _publish = publish;
        _report = new Report { lineId = lineId, occurrence = occurrence, initialRate = clock.Rate };
    }

    internal void Cancel() => _publish = null;

    private void Record(Entry entry)
    {
        if (_publish == null || _visual.IsCancellationRequested)
            return;

        _zero ??= _clock.Now;
        entry.atUs = (long)Math.Round((_clock.Now - _zero.Value) * 1000000d, MidpointRounding.AwayFromZero);
        _report.events.Add(entry);
    }

    internal Batch Open(LineAnchor anchor)
    {
        Record(new Entry { kind = "anchor", anchor = anchor.Name, anchorKind = anchor.Kind.ToString() });
        return anchor.Commands.Count == 0 ? null : new Batch(this, anchor.Name);
    }

    internal void TypingStarted(float unitsPerSecond, float speedMultiplier, bool includesSpeaker)
    {
        _report.unitsPerSecond = unitsPerSecond;
        _report.speedMultiplier = speedMultiplier;
        _report.includesSpeaker = includesSpeaker;
        Record(new Entry { kind = "typingStart" });
    }

    internal void Reveal(int visible) => Record(new Entry { kind = "reveal", visible = visible });
    internal void TypingEnded() => Record(new Entry { kind = "typingEnd" });

    internal void Displayed(CancellationToken visual, CancellationToken hurry)
    {
        _visual = visual;
        _hurry = hurry;
        _displayed = true;
        Record(new Entry { kind = "displayed" });
        TryPublish();
    }

    // end에 pause가 있으면 표시가 끝나도 전경이 아직 돌 수 있다.
    private void TryPublish()
    {
        if (!_displayed || _pending != 0 || _publish == null || _visual.IsCancellationRequested)
            return;

        _report.hurried = _hurry.IsCancellationRequested;
        Record(new Entry { kind = "ready" });
        Action<Report> publish = _publish;
        _publish = null;
        publish(_report);
    }

    // 한 대본 명령이 여러 스펙으로 풀리더라도 원래 순번과 스펙별 진입 시각을 보존한다.
    internal sealed class Batch : ICommandBatchObserver
    {
        private readonly LinePlaybackTrace _trace;
        private readonly string _anchor;
        private readonly List<(string Name, int CommandIndex, int SpecIndex)> _sources = new();
        private bool _finished;

        internal Batch(LinePlaybackTrace trace, string anchor)
        {
            _trace = trace;
            _anchor = anchor;
        }

        internal void Bind(string name, int commandIndex, int count)
        {
            if (count == 0)
            {
                _trace.Record(new Entry { kind = "noSpec", anchor = _anchor, command = name, commandIndex = commandIndex });
                return;
            }

            if (_sources.Count == 0)
                _trace._pending++;

            for (int i = 0; i < count; i++)
                _sources.Add((name, commandIndex, i));
            _trace._report.unstartedSpecs += count;
        }

        public void OnCommandStarting(int specIndex, bool compressed)
        {
            if (_finished || _trace._publish == null)
                return;

            var source = _sources[specIndex];
            _trace._report.unstartedSpecs--;
            _trace.Record(new Entry
            {
                kind = "command", anchor = _anchor, command = source.Name,
                commandIndex = source.CommandIndex, specIndex = source.SpecIndex, compressed = compressed
            });
        }

        public void OnBatchFinished()
        {
            if (_finished || _sources.Count == 0)
                return;

            _finished = true;
            _trace._pending--;
            _trace.TryPublish();
        }
    }
}
