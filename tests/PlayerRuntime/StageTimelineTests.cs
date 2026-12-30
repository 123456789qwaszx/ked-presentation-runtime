using System.IO;
using System.Linq;
using Ked.Presentation.Core;
using Ked.Presentation.Preview;
using Newtonsoft.Json;
using NUnit.Framework;

public class StageTimelineTests
{
    static StageReducerTuning Tuning()
    {
        using var reader = new StreamReader(typeof(StageTimelineTests).Assembly.GetManifestResourceStream("rigs.json"));
        return new StageReducerTuning {
            ReferenceStageWidth = 1920, BaseResolution = new Vec2(1920,1080),
            RigSchemas = JsonConvert.DeserializeObject<RigSchemasFileDto>(reader.ReadToEnd()),
            RoleAnchors = new RoleAnchorTuningBodyDto(),
            DepthLevel = new DepthLevelTuningDto(),
            BackgroundDimensions = new BackgroundDimensionsFileDto { entries = new() {
                new BackgroundDimensionDto { key = "booth", width = 1920, height = 1080 }
            } },
            PortraitDimensions = new PortraitDimensionsFileDto { entries = new() {
                new PortraitDimensionDto { character="hana", variant="a", emotion="01", width=800, height=1200 }
            } }
        };
    }

    static StageCommand Cmd(string tokens)
    {
        var words = tokens.Split(' ');
        return new StageCommand(words[0], words.Skip(1).ToArray());
    }

    [Test]
    public void InspectionCapturesOverlappingWritersInOrderWithoutChangingSubsequentLines()
    {
        var reader = new StageTimeline.Inspector(Tuning());
        var changes = reader.ReadLine(new[] {
            new StageCue(Cmd("shot_zoom 8"), 1, 1),
            new StageCue(Cmd("shot_zoom 2"), 0, 0),
            new StageCue(Cmd("shot_zoom 6"), 0, 2),
            new StageCue(Cmd("shot_pan 1u 2u"), 1, 1)
        });
        Assert.AreEqual(2, changes[1].Before.Shot.Zoom);
        Assert.AreEqual(4, changes[2].Before.Shot.Zoom, 0.001);
        Assert.AreEqual(8, changes[2].Goal.Shot.Zoom);
        CollectionAssert.AreEqual(new[] { "zoom" }, changes[2].Channels);
        CollectionAssert.AreEqual(new[] { "pan" }, changes[3].Channels);
        var following = reader.ReadLine(new[] { new StageCue(Cmd("shot_reset"), 0, 0) });
        // Prior dialogues are reduced in authored order, just like the preview constructor.
        Assert.AreEqual(6, following[0].Before.Shot.Zoom);
        var image = reader.ReadLine(new[] { new StageCue(Cmd("bg_spawn bg booth stage00"), 0, 0) });
        reader.ReadLine(new[] { new StageCue(Cmd("slot bg"), 0, 0) });
        Assert.IsNull(image[0].BeforeImage("bg"));
        Assert.AreEqual("booth", image[0].GoalImage("bg"));
    }

    [Test]
    public void SeekIsIndependentAndOverlappingCameraTracksKeepTheirOwnOrigins()
    {
        var timeline = new StageTimeline(Tuning(), new[]{ Cmd("shot_zoom 2") }, new[] {
            new StageCue(Cmd("shot_zoom 6"), 0, 2),
            new StageCue(Cmd("shot_pan 4u -2u"), 0, 2),
            new StageCue(Cmd("shot_zoom 0"), 1, 1),
            new StageCue(Cmd("shot_reset_all"), 3, 0)
        });
        Assert.AreEqual(2, timeline.Sample(1.5).State.Shot.Zoom, 0.001);
        Assert.AreEqual(120, timeline.Sample(1.5).State.Shot.PanInRigSpace.X, 0.001);
        Assert.AreEqual(0, timeline.Sample(4).State.Shot.Zoom);
        Assert.AreEqual(3, timeline.Sample(0.5).State.Shot.Zoom, 0.001);
        Assert.AreEqual(40, timeline.Sample(0.5).State.Shot.PanInRigSpace.X, 0.001);
    }

    [Test]
    public void FadeEndsAtExactlyZeroOnTheRequestedFrameAfterARoundedPause()
    {
        var timeline = new StageTimeline(Tuning(), new[] { Cmd("bg_spawn room booth"), Cmd("bg_fade_in room") }, new[] {
            new StageCue(Cmd("bg_fade_out room"), 0.066667f, 12f/30)
        });
        Assert.AreEqual(0f, timeline.Sample(14d/30).Slots.Single().Alpha);
        Assert.Greater(timeline.Sample(13d/30).Slots.Single().Alpha, 0f);
    }

    [Test]
    public void ImmediatePartialFadeSupersedesAnInFlightFadeToTheSameOpacity()
    {
        var timeline = new StageTimeline(Tuning(), new[] { Cmd("bg_spawn room booth"), Cmd("bg_fade_in room") }, new[] {
            new StageCue(Cmd("fade room 0.2"), 0, 2),
            new StageCue(Cmd("fade room 0.2"), 1, 0)
        });
        Assert.AreEqual(0.2f, timeline.Sample(1).Slots.Single().Alpha, 0.001);
        Assert.AreEqual(0.8f, timeline.Sample(0.5).Slots.Single().Alpha, 0.001);
        Assert.AreEqual(0.2f, timeline.Sample(1.5).Slots.Single().Alpha, 0.001);
    }

    [Test]
    public void BackgroundAndCastCanBeScrubbedBeforeAndAfterTheirCreation()
    {
        var timeline = new StageTimeline(Tuning(), new[]{ Cmd("bg_spawn room booth"), Cmd("bg_fade_in room") }, new[] {
            new StageCue(Cmd("bg_move room 2u 0u"), 0, 2),
            new StageCue(Cmd("slot s"), 1, 0),
            new StageCue(Cmd("cast s hana a 01"), 1, 0),
            new StageCue(Cmd("fade_in s"), 1, 1),
            new StageCue(Cmd("place s -4u 0u"), 1, 1),
        });
        var frame = timeline.Sample(1.5);
        Assert.AreEqual(2, frame.Slots.Count);
        var actor = frame.Slots.Single(s=>s.Id=="s");
        Assert.AreEqual("hana", actor.Character);
        Assert.AreEqual("01", actor.Sprite);
        Assert.AreEqual(0.5f, actor.Alpha, 0.001);
        Assert.AreEqual(-80, actor.Position.X, 0.01);
        var earlier = timeline.Sample(0.5).Slots.Single();
        Assert.IsTrue(earlier.Background);
        Assert.AreEqual("booth", earlier.Sprite);
        Assert.AreEqual(20, earlier.Position.X, 0.001);
        Assert.AreEqual(1920, earlier.TopRight.X - earlier.TopLeft.X, 0.01);
    }

    [Test]
    public void InterruptedBackgroundStartsAtTheVisiblePoseAndCanRetargetTheSameGoal()
    {
        var timeline = new StageTimeline(Tuning(), new[] { Cmd("bg_spawn room booth") }, new[] {
            new StageCue(Cmd("bg_move room 4u 0u"), 0, 2),
            new StageCue(Cmd("bg_scale room 2"), 0, 2),
            new StageCue(Cmd("bg_move room -1u 0u"), 1, 1),
            new StageCue(Cmd("bg_scale room 2"), 1, 0)
        });
        Assert.AreEqual(40, timeline.Sample(2).Slots.Single().Position.X, 0.001);
        Assert.AreEqual(60, timeline.Sample(1.5).Slots.Single().Position.X, 0.001);
        Assert.AreEqual(2, timeline.Sample(1).Slots.Single().Scale, 0.001);
        Assert.AreEqual(40, timeline.Sample(0.5).Slots.Single().Position.X, 0.001);
    }
}
