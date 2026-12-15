using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Ked.Presentation.Core;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

public sealed class LinePlaybackTraceTests
{
    private sealed class Spec : CommandSpecBase
    {
        public bool Missing;
    }

    private sealed class Command : ISequenceCommand
    {
        public bool WaitForCompletion { get; set; }
        public IEnumerator Execute(CommandRunScope scope)
        {
            if (WaitForCompletion && !scope.ShouldCompressCommandExecution)
                yield return null;
        }
    }

    private sealed class Factory : INodeCommandFactory, ICommandCompressionPolicy
    {
        public bool ShouldCompress { get; set; }
        public bool TryCreate(CommandSpecBase spec, out ISequenceCommand command)
        {
            command = new Command { WaitForCompletion = spec.wait };
            return !((Spec)spec).Missing;
        }
    }

    private PlaybackClock _clock;
    private CommandExecutor _executor;
    private CommandPlaybackDriver _driver;
    private Factory _factory;
    private List<LinePlaybackTrace.Report> _results;

    [SetUp]
    public void SetUp()
    {
        _results = new();
        _clock = new PlaybackClock();
        _clock.AdvanceFrame(10, 10);
        _executor = new CommandExecutor();
        _factory = new Factory();
        _executor.Initialize(new CompositeCommandFactory(_factory));
        var session = new PresentationScopeSession(_executor, _factory);
        session.Start();
        _driver = new CommandPlaybackDriver(_executor, session);
        _driver.BeginUnit();
    }

    private LinePlaybackTrace Begin() => new(_clock, "line:x", 2, _results.Add);

    private static LineAnchor Anchor(string name, LineAnchorKind kind)
    {
        var anchor = new LineAnchor(name, kind, 0);
        anchor.Commands.Add(new AtCommand(name, new StageCommand("pause", new[] { "0.25s" })));
        return anchor;
    }

    [Test]
    public void 첫_앵커부터_재며_전경_뒤의_실제_진입과_준비_시각을_기록한다()
    {
        var trace = Begin();
        _clock.AdvanceFrame(1f, 1f);
        trace.Open(new LineAnchor("in", LineAnchorKind.Pre, 0));
        _clock.AdvanceFrame(0.125f, 1);
        trace.Open(new LineAnchor("start", LineAnchorKind.Start, 0));
        trace.TypingStarted(30, 1, false);
        trace.Reveal(1);
        _clock.AdvanceFrame(0.125f, 1);
        trace.Open(new LineAnchor("a", LineAnchorKind.Text, 1));
        trace.Reveal(2);
        trace.TypingEnded();
        var batch = trace.Open(Anchor("end", LineAnchorKind.End));
        batch.Bind("pause", 0, 1);
        batch.Bind("pose", 1, 2);
        _driver.PlayInStep(new Spec[] { new() { wait = true }, new(), new() }, batch);
        trace.Displayed(default, default);
        Assert.That(_results, Is.Empty);

        _clock.SetRate(0.5f);
        _clock.AdvanceFrame(0.5f, 1f);
        _executor.NextFrame();
        var report = _results.Single();
        Assert.That(report.occurrence, Is.EqualTo(2));
        Assert.That(report.events.Select(e => e.kind), Is.EqualTo(new[]
        {
            "anchor", "anchor", "typingStart", "reveal", "anchor", "reveal", "typingEnd",
            "anchor", "command", "displayed", "command", "command", "ready"
        }));
        Assert.That(report.events.Select(e => e.atUs), Is.EqualTo(new long[]
        {
            0, 125000, 125000, 125000, 250000, 250000, 250000, 250000, 250000, 250000, 500000, 500000, 500000
        }));
        var commands = report.events.Where(e => e.kind == "command").ToArray();
        Assert.That(commands.Select(e => e.command), Is.EqualTo(new[] { "pause", "pose", "pose" }));
        Assert.That(commands.Select(e => e.commandIndex), Is.EqualTo(new[] { 0, 1, 1 }));
        Assert.That(commands.Select(e => e.specIndex), Is.EqualTo(new[] { 0, 0, 1 }));
        Assert.That(report.unstartedSpecs, Is.Zero);
    }

    [Test]
    public void 팩토리에서_거절한_스펙이_뒤_명령의_이름을_바꾸지_않는다()
    {
        var trace = Begin();
        var batch = trace.Open(Anchor("start", LineAnchorKind.Start));
        batch.Bind("missing", 0, 1);
        batch.Bind("empty", 1, 0);
        batch.Bind("face", 2, 1);
        _driver.PlayInStep(new Spec[] { new() { Missing = true }, new() }, batch);
        trace.Displayed(default, default);
        var report = _results.Single();
        Assert.That(report.unstartedSpecs, Is.EqualTo(1));
        Assert.That(report.events.Single(e => e.kind == "noSpec").command, Is.EqualTo("empty"));
        Assert.That(report.events.Single(e => e.kind == "command").command, Is.EqualTo("face"));
    }

    [Test]
    public void 두_묶음_중_남은_전경과_취소된_줄을_완료로_기록하지_않는다()
    {
        using var cts = new CancellationTokenSource();
        var trace = Begin();
        var batch = trace.Open(Anchor("start", LineAnchorKind.Start));
        batch.Bind("pause", 0, 1);
        _driver.PlayInStep(new Spec[] { new() { wait = true } }, batch);
        var other = trace.Open(Anchor("end", LineAnchorKind.End));
        other.Bind("face", 0, 1);
        _driver.PlayInStep(new Spec[] { new() }, other);
        trace.Displayed(cts.Token, default);
        Assert.That(_results, Is.Empty);
        cts.Cancel();
        _executor.NextFrame();
        Assert.That(_results, Is.Empty);
    }

    [Test]
    public void 중단한_실행의_늦은_콜백이_다음_기록에_섞이지_않는다()
    {
        var old = Begin();
        var batch = old.Open(Anchor("in", LineAnchorKind.Pre));
        batch.Bind("pause", 0, 1);
        old.Displayed(default, default);
        old.Cancel();
        var current = Begin();
        current.Open(new LineAnchor("start", LineAnchorKind.Start, 0));
        batch.OnCommandStarting(0, false);
        batch.OnBatchFinished();
        current.Displayed(default, default);
        Assert.That(_results.Single().events.Select(e => e.kind), Is.EqualTo(new[] { "anchor", "displayed", "ready" }));
    }

    [Test]
    public void 압축과_서두르기를_남기고_같은_파일에_완료한_줄만_교체한다()
    {
        string folder = Directory.CreateTempSubdirectory().FullName;
        try
        {
            var trace = Begin();
            var batch = trace.Open(Anchor("start", LineAnchorKind.Start));
            batch.Bind("pause", 0, 1);
            _factory.ShouldCompress = true;
            _driver.PlayInStep(new Spec[] { new() { wait = true } }, batch);
            trace.Displayed(default, new CancellationToken(true));
            var first = _results.Single();
            PlayerTraceFile.Write(folder, first);
            string path = Path.Combine(folder, PlayerTraceFile.Name);
            var json = JObject.Parse(File.ReadAllText(path));
            Assert.True((bool)json["hurried"]);
            Assert.True((bool)json["events"][1]["compressed"]);
            Assert.That((long)json["events"][1]["atUs"], Is.Zero);
            Assert.That((string)json["lineId"], Is.EqualTo("line:x"));
            Assert.That((int)json["version"], Is.EqualTo(1));

            var again = Begin();
            again.Open(new LineAnchor("start", LineAnchorKind.Start, 0));
            again.Displayed(default, default);
            PlayerTraceFile.Write(folder, _results.Last());
            var latest = JObject.Parse(File.ReadAllText(path));
            Assert.That((string)latest["traceId"], Is.Not.EqualTo(first.traceId));
            Assert.That(Directory.GetFiles(folder), Has.Length.EqualTo(1));
        }
        finally { Directory.Delete(folder, true); }
    }

    [TestCase("{\"previewLine\":\"line:x\",\"trace\":true}", true, true)]
    [TestCase("{\"previewLine\":\"line:x\"}", true, false)]
    [TestCase("{\"previewLine\":\"line:x\",\"trace\":\"true\"}", false, false)]
    [TestCase("{\"line\":\"line:x\",\"trace\":true}", false, false)]
    [TestCase("{\"story\":\"story\",\"trace\":true}", false, false)]
    public void 실행_기록은_줄_미리보기에서만_직접_켠다(string json, bool valid, bool enabled)
    {
        Assert.That(PlayerRequestFile.TryRead(json, out var request, out _), Is.EqualTo(valid));
        Assert.That(request?.Trace ?? false, Is.EqualTo(enabled));
    }
}
