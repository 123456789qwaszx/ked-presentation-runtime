using NUnit.Framework;

[TestFixture]
public class PlayerTests
{
    [Test]
    public void 긴_프레임과_배속_변경을_거쳐도_시각과_트윈이_같이_간다()
    {
        var clock = new PlaybackClock();
        float value = 0;
        CommandTweens.Play(null, 1f, t => value = t);
        clock.SetRate(0.5f);
        clock.AdvanceFrame(2f, 0.25f);
        clock.SetRate(1f);
        CommandTweens.Tick(clock.DeltaTime);
        Assert.That(clock.Now, Is.EqualTo(0.125));
        Assert.That(value, Is.EqualTo(clock.Now));
        clock.AdvanceFrame(0.125f, 0.25f);
        CommandTweens.Tick(clock.DeltaTime);
        Assert.That(clock.Now, Is.EqualTo(0.25));
        Assert.That(value, Is.EqualTo(clock.Now));
    }

    [TestCase(-1f)]
    [TestCase(float.NaN)]
    [TestCase(float.PositiveInfinity)]
    public void 잘못된_증분이_시계를_망가뜨리지_않는다(float invalid)
    {
        var clock = new PlaybackClock();
        clock.AdvanceFrame(0.125f, 1f);
        clock.AdvanceFrame(invalid, 1f);
        Assert.That(clock.DeltaTime, Is.Zero);
        clock.AdvanceFrame(0.25f, invalid);
        Assert.That(clock.DeltaTime, Is.Zero);
        float value = 0f;
        CommandTweens.Play(null, 1f, t => value = t);
        CommandTweens.Tick(invalid);
        CommandTweens.Tick(0.25f);
        Assert.That(value, Is.EqualTo(0.25f));
        Assert.That(clock.Now, Is.EqualTo(0.125));
    }

    [Test]
    public void 완료_중_예외가_나도_다음_틱에서_정상적으로_진행한다()
    {
        object target = new();
        CommandTweens.Play(target, 1f, null, () => throw new System.InvalidOperationException());
        Assert.Throws<System.InvalidOperationException>(() => CommandTweens.Complete(target));
        float progress = 0;
        CommandTweens.Play(target, 1f, t => progress = t);
        CommandTweens.Tick(0.25f);
        Assert.That(progress, Is.EqualTo(0.25f));
    }

    [TearDown]
    public void TearDown() => CommandTweens.StopAll();

    [Test]
    public void 완료_콜백에서_중단하고_새로_등록해도_다음_틱까지_기다린다()
    {
        object target = new();
        int completed = 0;
        float value = 0;
        CommandTweens.Play(target, 1, null, () =>
        {
            completed++;
            CommandTweens.StopAll();
            CommandTweens.Play(target, 1, t => value = t);
        });
        CommandTweens.Play(target, 1, null, () => completed++);
        CommandTweens.Complete(target);
        Assert.That(completed, Is.EqualTo(1));
        Assert.That(value, Is.Zero);
        CommandTweens.Tick(0.25f);
        Assert.That(value, Is.EqualTo(0.25f));
    }

    [Test]
    public void 중첩_완료와_대상_중단이_다른_트윈을_건너뛰지_않는다()
    {
        object a = new(), b = new();
        int completed = 0;
        CommandTweens.Play(a, 1, null, () => CommandTweens.Complete(b));
        CommandTweens.Play(b, 1, null, () => CommandTweens.Stop(b));
        CommandTweens.Play(a, 1, null, () => completed++);
        CommandTweens.Complete(a);
        Assert.That(completed, Is.EqualTo(1));
    }

    [Test]
    public void 줄_미리보기는_독립된_요청이다()
    {
        Assert.True(PlayerRequestFile.TryRead(Request("previewLine", "{\"previewLine\":\"line:x\"}"), out var preview, out _));
        Assert.That(preview.PreviewLine, Is.EqualTo("line:x"));
        Assert.False(PlayerRequestFile.TryRead("{\"line\":\"line:y\"}", out _, out _));
        Assert.True(PlayerRequestFile.TryRead(Request("stand", "{\"stand\":{\"character\":\"a\"}}"), out var stand, out _));
        Assert.That(stand.Stand.Figure.Character, Is.EqualTo("a"));
    }

    internal static string Request(string intent, string json) =>
        "{\"studioRequest\":\"11111111111111111111111111111111\",\"kedLaunch\":\"" + intent + "\"," + json.Substring(1);

    [TestCase("{\"previewLine\":null}")]
    [TestCase("{\"previewLine\":123}")]
    [TestCase("{\"previewLine\":\"  \"}")]
    [TestCase("{\"previewLine\":\"x\",\"line\":\"x\"}")]
    [TestCase("{\"previewLine\":\"x\",\"story\":\"y\"}")]
    [TestCase("{\"previewLine\":\"x\",\"stand\":{}}")]
    public void 잘못된_미리보기를_일반_회차로_처리하지_않는다(string json)
    {
        Assert.False(PlayerRequestFile.TryRead(Request("previewLine", json), out var request, out var error));
        Assert.That(request, Is.Null);
        Assert.That(error, Is.Not.Empty);
    }

    [Test]
    public void 시크는_같은_줄의_등장_순번을_세며_새_시크에_설정을_넘기지_않는다()
    {
        var seek = new SeekState();
        seek.Begin(new SeekTarget(SeekKind.Load, "x", 2, playsTargetPrelude: true));
        seek.ObserveLine("x");
        seek.ObserveLine("y");
        Assert.False(seek.LastObservedIsTarget);
        seek.ObserveLine("x");
        Assert.True(seek.LastObservedIsTarget && seek.TargetPlaysPrelude);
        seek.End(SeekEndReason.Arrived);
        Assert.False(seek.TargetPlaysPrelude || seek.IsSeeking);
        seek.Begin(new SeekTarget(SeekKind.Load, "x", 1));
        seek.ObserveLine("x");
        Assert.True(seek.LastObservedIsTarget && !seek.TargetPlaysPrelude);
    }
}
