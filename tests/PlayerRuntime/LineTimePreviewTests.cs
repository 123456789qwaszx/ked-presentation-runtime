using System;
using System.Collections.Generic;
using System.Linq;
using Ked.Presentation.Core;
using NUnit.Framework;

public sealed class LineTimePreviewTests
{
    private sealed class Channel : CommandSpecBase
    {
        public float Duration;
        public float Value;
        public int Starts;
        public bool Committed;
    }

    private sealed class Tween : ClaimTweenCommandBase
    {
        private readonly Channel _channel;
        public Tween(Channel channel) => _channel = channel;
        public override bool WaitForCompletion => _channel.wait;
        protected override float TweenDuration => _channel.Duration;
        protected override void ResolveRefs() { }
        protected override void ClaimTarget() => _channel.Starts++;
        protected override CommandTween CreateTween(float duration) =>
            CommandTweens.Play(_channel, duration, t => _channel.Value = EaseFunctions.Evaluate(EaseKind.OutCubic, t));
        protected override void OnCommitFinalState() => _channel.Committed = true;
    }

    private sealed class Factory : INodeCommandFactory, ICommandCompressionPolicy
    {
        public bool ShouldCompress { get; set; }
        public bool TryCreate(CommandSpecBase spec, out ISequenceCommand command)
        {
            command = new Tween((Channel)spec);
            return true;
        }
    }

    private readonly Factory _factory = new();
    private readonly CommandExecutor _executor = new();
    private PresentationScopeSession _session;
    private CommandPlaybackDriver _driver;

    [SetUp]
    public void SetUp()
    {
        _factory.ShouldCompress = false;
        _executor.Initialize(new CompositeCommandFactory(_factory));
        _session = new PresentationScopeSession(_executor, _factory);
        _session.Start();
        _driver = new CommandPlaybackDriver(_executor, _session);
        _driver.BeginUnit();
    }

    [TearDown]
    public void TearDown() => CommandTweens.StopAll();

    private static readonly LineAnchor[] Anchors =
    {
        new("in", LineAnchorKind.Pre, 0) { Gap = 0.25f },
        new("start", LineAnchorKind.Start, 0) { Gap = 0.25f },
        new("a", LineAnchorKind.Text, 1),
        new("end", LineAnchorKind.End, int.MaxValue)
    };

    private (float x, float alpha, int visible) Sample(long us)
    {
        CommandTweens.StopAll();
        _driver.BeginUnit();
        var move = new Channel { Duration = 1f };
        var fade = new Channel { Duration = 0.5f };
        int visible = 0;
        void Open(LineAnchor anchor, LineTimePreview time)
        {
            if (anchor.Kind == LineAnchorKind.Pre)
                time.Schedule(move);
            if (anchor.Kind == LineAnchorKind.Start)
            {
                time.Schedule(null, 0.125f);
                time.Schedule(fade);
            }
        }
        var preview = new LineTimePreview(us, Anchors, Open, _driver.ApplyPreview, CommandTweens.TickMicroseconds);
        if (preview.RunToStart())
            preview.RunText(new[] { 0.125, 0.125, 0.125 }, i => visible = i);

        Assert.That(preview.NowUs, Is.EqualTo(us));
        Assert.That(move.Starts, Is.EqualTo(1));
        Assert.That(fade.Starts, Is.EqualTo(us < 375000 ? 0 : 1));
        Assert.That(move.Committed, Is.EqualTo(us >= 1000000));
        Assert.That(fade.Committed, Is.EqualTo(us >= 875000));
        return (move.Value, fade.Value, visible);
    }

    [Test]
    public void 앞_앵커부터_글이_끝난_뒤까지_순차_실행한_트윈과_같다()
    {
        var move = new Channel { Duration = 1f };
        var fade = new Channel { Duration = 0.5f };
        var frames = new List<(float, float, int)>();
        _driver.PlayInStep(new[] { move });
        for (int frame = 0; frame <= 20; frame++)
        {
            if (frame == 6) // 0.25초에 창이 열리고 0.125초를 더 기다린 뒤 시작한다.
                _driver.PlayInStep(new[] { fade });
            int visible = frame < 4 ? 0 : frame < 8 ? 1 : frame < 10 ? 2 : 3;
            frames.Add((move.Value, fade.Value, visible));
            CommandTweens.Tick(0.0625f);
            _executor.NextFrame();
        }

        for (int i = 0; i < frames.Count; i++)
            Assert.That(Sample(i * 62500), Is.EqualTo(frames[i]), $"frame {i}");
    }

    // 기준 실행은 명령이 한 프레임 중간에 시작하면 그 뒤의 시간만 새 트윈에 준다.
    // Unity의 NextFrameAsync를 흉내 내는 시험은 아니다. 그 경로도 앞으로 이 기준에 맞춘다.
    [TestCase(24)]
    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    [TestCase(144)]
    public void 프레임_사이에_시작한_명령은_남은_시간만큼_진행한_결과와_시크가_같다(int fps)
    {
        const long fadeAt = 375000; // 앞 앵커 0.25초 + start의 pause 0.125초
        var move = new Channel { Duration = 1f };
        var fade = new Channel { Duration = 0.5f };
        _driver.PlayInStep(new[] { move });

        var reference = new List<(long us, float x, float alpha, int visible)>();
        long previous = 0;
        for (int frame = 0; frame <= fps; frame++)
        {
            long now = (long)Math.Round(frame * 1000000d / fps, MidpointRounding.AwayFromZero);
            if (previous < fadeAt && now >= fadeAt)
            {
                CommandTweens.Tick((fadeAt - previous) / 1000000f);
                _driver.PlayInStep(new[] { fade });
                previous = fadeAt;
            }

            if (now > previous)
                CommandTweens.Tick((now - previous) / 1000000f);
            _executor.NextFrame();
            previous = now;
            int visible = now < 250000 ? 0 : now < 500000 ? 1 : now < 625000 ? 2 : 3;
            reference.Add((now, move.Value, fade.Value, visible));
        }

        // 임의 접근은 순차 실행의 이전 프레임에 의존하지 않아야 한다.
        foreach (var expected in Enumerable.Reverse(reference))
        {
            var actual = Sample(expected.us);
            Assert.That(actual.x, Is.EqualTo(expected.x).Within(0.00001f), $"x at {expected.us} us");
            Assert.That(actual.alpha, Is.EqualTo(expected.alpha).Within(0.00001f), $"alpha at {expected.us} us");
            Assert.That(actual.visible, Is.EqualTo(expected.visible), $"visible at {expected.us} us");
        }
    }

    [Test]
    public void 경계_직전과_정각을_구별하고_왕복해도_결과가_같다()
    {
        Assert.That(Sample(249999).visible, Is.Zero);
        Assert.That(Sample(250000).visible, Is.EqualTo(1));
        Assert.That(Sample(374999).alpha, Is.Zero);
        Assert.That(Sample(375001).alpha, Is.Positive);
        Assert.That(Sample(499999).visible, Is.EqualTo(1));
        Assert.That(Sample(500000).visible, Is.EqualTo(2));
        var before = Sample(800000);
        Assert.That(Sample(1200000), Is.EqualTo((1f, 1f, 3)));
        Assert.That(Sample(800000), Is.EqualTo(before));
        Assert.That(Sample(800000), Is.EqualTo(before));
    }

    [Test]
    public void 전경은_누적하고_글은_표지에서만_기다리며_같은_시각엔_앞_묶음부터_연다()
    {
        var events = new List<string>();
        LineTimePreview preview = null;
        void Record(string name) => events.Add($"{preview.NowUs} {name}");
        void Open(LineAnchor anchor, LineTimePreview time)
        {
            Record(anchor.Name);
            if (anchor.Kind == LineAnchorKind.Start)
            {
                time.Schedule(null, 0.125f);
                time.Schedule(new Channel(), 0.25f);
                time.Schedule(new Channel());
            }
            if (anchor.Kind == LineAnchorKind.End)
            {
                time.Schedule(null, 0.1f);
                time.Schedule(new Channel());
            }
        }
        preview = new LineTimePreview(900000, Anchors, Open, _ => Record("command"), _ => { });
        Assert.True(preview.RunToStart());
        preview.RunText(new[] { 0.05, 0.0, 0.125 }, i => Record($"glyph{i}"));
        Assert.That(events, Is.EqualTo(new[]
        {
            "0 in", "250000 start", "250000 glyph1", "375000 command", "625000 command",
            "625000 a", "625000 glyph2", "625000 glyph3", "750000 end", "850000 command"
        }));
    }

    [Test]
    public void 삼십분의_일초씩_더해도_한_초에_글자가_밀리지_않는다()
    {
        int visible = 0;
        var preview = new LineTimePreview(1000000, Array.Empty<LineAnchor>(), null, null, _ => { });
        Assert.True(preview.RunToStart());
        preview.RunText(Enumerable.Repeat(1d / 30, 32).ToArray(), i => visible = i);
        Assert.That(visible, Is.EqualTo(31));
    }

    [TestCase(0.1f, 100000L)]
    [TestCase(13f / 30f, 433333L)]
    [TestCase(2f, 2000000L)]
    [TestCase(0.8f, 800000L)]
    [TestCase(1f, 1000000L)]
    [TestCase(3f, 3000000L)]
    public void 글자마다_나눠_진행해도_트윈이_정각에_끝난다(float duration, long endUs)
    {
        foreach (long us in new[] { endUs - 1, endUs })
        {
            CommandTweens.StopAll();
            var channel = new Channel { Duration = duration };
            var preview = new LineTimePreview(us,
                new[] { new LineAnchor("start", LineAnchorKind.Start, 0) },
                (_, time) => time.Schedule(channel), _driver.ApplyPreview, CommandTweens.TickMicroseconds);
            preview.RunToStart();
            preview.RunText(Enumerable.Repeat(1d / 30, 100).ToArray(), _ => { });
            Assert.That(channel.Committed, Is.EqualTo(us == endUs));
        }
    }

    [Test]
    public void 압축_중이거나_대기하는_명령은_동기_실행하지_않는다()
    {
        var spec = new Channel { Duration = 1f, wait = true };
        Assert.False(_executor.TryApplyImmediate(spec, _session.CurrentScope));
        spec.wait = false;
        _factory.ShouldCompress = true;
        Assert.False(_executor.TryApplyImmediate(spec, _session.CurrentScope));
        Assert.That(spec.Starts, Is.Zero);
    }

    [TestCase("{\"previewLine\":\"line:x\",\"atUs\":0}", 0L)]
    [TestCase("{\"previewLine\":\"line:x\",\"atUs\":400000}", 400000L)]
    [TestCase("{\"previewLine\":\"line:x\"}", null)]
    public void 시각_생략과_영초를_구분한다(string json, long? expected)
    {
        Assert.True(PlayerRequestFile.TryRead(PlayerTests.Request(json.Contains("atUs") ? "seek" : "previewLine", json), out var request, out _));
        Assert.That(request.AtUs, Is.EqualTo(expected));
    }

    [TestCase("{\"previewLine\":\"line:x\",\"trace\":true,\"atUs\":1}")]
    [TestCase("{\"previewLine\":\"line:x\",\"atUs\":-1}")]
    [TestCase("{\"previewLine\":\"line:x\",\"atUs\":0.5}")]
    [TestCase("{\"previewLine\":\"line:x\",\"atUs\":\"0\"}")]
    [TestCase("{\"previewLine\":\"line:x\",\"atUs\":null}")]
    [TestCase("{\"previewLine\":\"line:x\",\"atUs\":9223372036854775808}")]
    [TestCase("{\"line\":\"line:x\",\"atUs\":0}")]
    [TestCase("{\"story\":\"x\",\"atUs\":0}")]
    public void 잘못된_시각을_일반_이동으로_처리하지_않는다(string json)
    {
        Assert.False(PlayerRequestFile.TryRead(PlayerTests.Request(json.Contains("atUs") ? "seek" : "previewLine", json), out var request, out _));
        Assert.IsNull(request);
    }

    [Test]
    public void 교차_전환_중인_두_곡과_이전_장면의_예약을_비운다()
    {
        var a = new UnityEngine.AudioSource();
        var b = new UnityEngine.AudioSource();
        var clock = new PlaybackClock();
        clock.AdvanceFrame(0.25f, 1f);
        var bgm = new BgmPlayer(a, b, _executor, clock);
        bgm.Play(new UnityEngine.AudioClip(), 0, true);
        bgm.Play(new UnityEngine.AudioClip(), 1f, false);
        Assert.True(a.isPlaying && b.isPlaying && a.volume > 0 && b.volume > 0);

        bgm.SilenceForPreview();
        _executor.NextFrame();
        Assert.False(a.isPlaying || b.isPlaying);
        Assert.True(a.clip == null && b.clip == null && bgm.Intent == null);
        Assert.That(a.volume + b.volume, Is.Zero);

        bgm.Hold();
        bgm.Play(new UnityEngine.AudioClip(), 0, true);
        Assert.False(bgm.IsPlaying);
        bgm.SilenceForPreview();
        bgm.Release();
        Assert.False(bgm.IsPlaying);
        bgm.Play(new UnityEngine.AudioClip(), 0, true);
        Assert.True(bgm.IsPlaying);
    }

    [Test]
    public void 명령줄_시각은_중복_없이_정수_하나만_받는다()
    {
        bool Read(string args, out long? value) => PlayerRequestFile.TryReadTimeArgument(args.Split(' '), out value);
        Assert.True(Read("--preview-line line:x", out long? missing));
        Assert.IsNull(missing);
        Assert.True(Read("--at-us 0", out long? zero));
        Assert.That(zero, Is.Zero);
        foreach (string args in new[] { "--at-us", "--at-us -1", "--at-us 1.0", "--at-us 0 --at-us 2" })
            Assert.False(Read(args, out _), args);
    }
}
