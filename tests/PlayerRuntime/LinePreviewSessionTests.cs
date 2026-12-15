using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Ked.Presentation.Core;
using NUnit.Framework;

public sealed class LinePreviewSessionTests
{
    private sealed class Spec : CommandSpecBase
    {
        public float Delta;
        public bool Fade;
    }

    // 앞 줄을 압축한 결과는 위치 10, 투명도 0이다.
    private sealed class Stage
    {
        private readonly object _track = new();
        private float _x = 10f;
        private float _alpha;
        private int _glyphs;
        private bool _showing;
        public int ReadCount, Captures, Plays, Restores;
        public bool Unsupported, FailPlay, FailRestore;
        public readonly LinePreviewSession Session;
        public (float, float, int) State => (_x, _alpha, _showing ? _glyphs : 0);

        public Stage(CancellationToken token = default)
        {
            LineAnchor[] anchors =
            {
                new("in", LineAnchorKind.Pre, 0) { Gap = 0.25f },
                new("start", LineAnchorKind.Start, 0) { Gap = 0.25f },
                new("a", LineAnchorKind.Text, 1),
                new("end", LineAnchorKind.End, int.MaxValue)
            };
            Session = new LinePreviewSession("line:x", token, anchors, Read, Capture, Play);
        }

        private LinePreviewSession.Batch Read(LineAnchor anchor)
        {
            ReadCount++;
            List<(CommandSpecBase, float)> cues = anchor.Name switch
            {
                "in" => new() { (new Spec { Delta = 10 }, 0f) },
                "start" => new() { (null, 0.125f), (new Spec { Fade = true }, 0f) },
                "a" => new() { (new Spec { Delta = -5 }, 0f) },
                _ => new()
            };
            return new LinePreviewSession.Batch(cues, anchor.Name == "a");
        }

        private Action Capture(CommandSpecBase spec)
        {
            if (Unsupported)
                return null;
            Captures++;
            bool fade = ((Spec)spec).Fade;
            float previous = fade ? _alpha : _x;
            return () =>
            {
                if (FailRestore)
                    throw new InvalidOperationException("사라진 대상");
                Restores++;
                if (fade) _alpha = previous;
                else _x = previous;
            };
        }

        private bool Play(CommandSpecBase spec)
        {
            Plays++;
            if (FailPlay)
                return false;
            var move = (Spec)spec;
            if (move.Fade)
                CommandTweens.Play(this, 0.5f, t => _alpha = t);
            else
            {
                CommandTweens.Complete(_track);
                float from = _x;
                CommandTweens.Play(_track, 0.8f, t => _x = from + move.Delta * t);
            }
            return true;
        }

        public void Open(long us)
        {
            var preview = Session.Begin(us);
            var delays = new[] { 0.125, 0.125, 0.125 };
            void Text(LineTimePreview time) => time.RunText(delays, i => _glyphs = i);
            _showing = preview.RunToStart();
            if (_showing)
                Text(preview);
            Session.Hold(_showing ? Text : null, visible => _showing = visible);
        }
    }

    [SetUp, TearDown]
    public void Clear() => CommandTweens.StopAll();

    [Test]
    public void 생략된_명령이_있는_앵커_앞으로_돌아가면_일부_반영_표시가_사라진다()
    {
        var stage = new Stage();
        stage.Open(800000);
        Assert.That(stage.Session.Partial, Is.True);
        Assert.That(stage.Session.TrySeek("line:x", 250000), Is.True);
        Assert.That(stage.Session.Partial, Is.False);
        Assert.That(stage.Session.TrySeek("line:x", 800000), Is.True);
        Assert.That(stage.Session.Partial, Is.True);
    }

    [Test]
    public void 같은_대상을_다시_움직여도_앞뒤_왕복이_장면_재구성과_같다()
    {
        var random = new Random(54);
        long[] times = new long[] { 0, 249999, 250000, 374999, 375000, 500000, 800000, 1200000, 800000, 0, 0, 1 }
            .Concat(Enumerable.Range(0, 1000).Select(_ => (long)random.Next(0, 1300000))).ToArray();
        var fresh = times.Select(t =>
        {
            CommandTweens.StopAll();
            var stage = new Stage();
            stage.Open(t);
            return stage.State;
        }).ToArray();

        CommandTweens.StopAll();
        var held = new Stage();
        held.Open(300000);
        Assert.That(held.Captures, Is.EqualTo(1));
        for (int i = 0; i < times.Length; i++)
        {
            Assert.True(held.Session.TrySeek("line:x", times[i]));
            Assert.That(held.State, Is.EqualTo(fresh[i]), $"요청 {i}, 시각 {times[i]}");
        }
        Assert.That(held.ReadCount, Is.EqualTo(4));
        Assert.That(held.Captures, Is.EqualTo(3));
    }

    [Test]
    public void 아직_실행되지_않은_예약은_되감고_난_뒤_한_번만_시작한다()
    {
        var stage = new Stage();
        stage.Open(300000);
        Assert.True(stage.Session.TrySeek("line:x", 300000));
        Assert.True(stage.Session.TrySeek("line:x", 375000));
        Assert.That(stage.Plays, Is.EqualTo(4));
        Assert.That(stage.Captures, Is.EqualTo(2));
        Assert.That(stage.Restores, Is.EqualTo(2));
    }

    [Test]
    public void 다른_줄과_음수_시각과_취소된_줄은_기존_화면에_손대지_않는다()
    {
        using var cts = new CancellationTokenSource();
        var stage = new Stage(cts.Token);
        Assert.False(stage.Session.TrySeek("line:x", 0));
        stage.Open(400000);
        var state = stage.State;
        Assert.False(stage.Session.TrySeek("line:y", 0));
        Assert.False(stage.Session.TrySeek("line:x", -1));
        cts.Cancel();
        Assert.False(stage.Session.TrySeek("line:x", 0));
        Assert.That(stage.State, Is.EqualTo(state));
        Assert.That(stage.Restores, Is.Zero);
        Assert.True(CommandTweens.HasActive);
    }

    [Test]
    public void 앞_앵커만_봤다면_첫_대사창은_다시_열어야_한다()
    {
        var stage = new Stage();
        stage.Open(125000);
        Assert.True(stage.Session.TrySeek("line:x", 249999));
        Assert.False(stage.Session.TrySeek("line:x", 250000));
        Assert.False(stage.Session.TrySeek("line:x", 0));
    }

    [Test]
    public void 앞_줄의_트윈이_남았으면_그_상태를_기준으로_삼지_않는다()
    {
        CommandTweens.Play(null, 1f, null);
        var stage = new Stage();
        stage.Open(0);
        Assert.False(stage.Session.TrySeek("line:x", 0));
        Assert.True(CommandTweens.HasActive);
    }

    [Test]
    public void 나중에_처음_만난_복원_불가_명령은_현재_요청을_그린_뒤_재사용을_막는다()
    {
        var stage = new Stage();
        stage.Open(250000);
        stage.Unsupported = true;
        Assert.True(stage.Session.TrySeek("line:x", 625000));
        Assert.That(stage.State.Item2, Is.EqualTo(0.5f));
        Assert.False(stage.Session.TrySeek("line:x", 400000));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void 복원이나_실행이_실패한_줄은_다시_쓰지_않는다(bool restore)
    {
        var stage = new Stage();
        stage.Open(400000);
        stage.FailRestore = restore;
        stage.FailPlay = !restore;
        Assert.False(stage.Session.TrySeek("line:x", 600000));
        stage.FailRestore = stage.FailPlay = false;
        Assert.False(stage.Session.TrySeek("line:x", 400000));
    }
}
