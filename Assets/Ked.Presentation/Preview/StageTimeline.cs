using System;
using CurveKey = Ked.Animation.Core.CurveKey;
using System.Collections.Generic;
using System.Linq;
using Ked.Animation.Core;
using Ked.Presentation.Core;

namespace Ked.Presentation.Preview
{
    // Time is measured from the arrival of a line (including pre-dialogue beats).
    public readonly struct StageCue
    {
        public readonly StageCommand Command;
        public readonly float At, Duration;
        public readonly EaseKind Ease;
        public StageCue(StageCommand command, float at, float duration, EaseKind ease = EaseKind.Linear)
        {
            if (!(at >= 0 && duration >= 0 && at + duration < float.PositiveInfinity))
                throw new ArgumentOutOfRangeException(nameof(at));
            Command = command;
            At = at;
            Duration = duration;
            Ease = ease;
        }
    }

    /// <summary>
    /// The ordinary stage reducer owns command semantics, including aliases, slot lifetime and
    /// relative moves. Animation Core evaluates a local clock for each timed transition.
    /// Checkpoints retain only the latest writer of each channel, so a seek never plays events.
    /// </summary>
    public sealed class StageTimeline
    {
        // Yarn pauses are written to six decimal places. Use the same tolerance
        // when entering a cue and when reaching its exact final value.
        private const double TimeTolerance = 0.000001;

        private sealed class Checkpoint
        {
            public float At;
            public StageState Goal;
            public Dictionary<string, string> Images = new();
            public Dictionary<string, Action<StageState, Pose>> Writers = new();
        }

        private readonly List<Checkpoint> points = new();
        private readonly AnimationTimeline timeline;
        private readonly Pose basis = new();
        private readonly LayerProfileCurve profile;

        public StageTimeline(StageReducerTuning tuning, IEnumerable<StageCommand> history,
            IEnumerable<StageCue> commands, LayerProfileCurve layers = null)
            : this(tuning, Start(tuning, history), commands, layers, null) { }

        private static Checkpoint Start(StageReducerTuning tuning, IEnumerable<StageCommand> history)
        {
            var size = tuning.BaseResolution;
            var point = new Checkpoint { Goal = new StageState(RectSpace.Centered(size.X, size.Y)) };
            foreach (var cmd in history) Apply(point, cmd, tuning);
            return point;
        }

        // Inspecting consecutive dialogues reuses the same history reduction as seeking.
        // Timestamps reset for each dialogue. Never carry its active writers to the next.
        public sealed class Inspector
        {
            private readonly StageReducerTuning tuning;
            private readonly Checkpoint history;

            public Inspector(StageReducerTuning tuning)
            {
                this.tuning = tuning;
                history = Start(tuning, Array.Empty<StageCommand>());
            }

            public IReadOnlyList<Change> ReadLine(IReadOnlyList<StageCue> commands)
            {
                var changes = new List<Change>(commands.Count);
                _ = new StageTimeline(tuning, history, commands, null, changes);
                foreach (var cue in commands) Apply(history, cue.Command, tuning);
                return changes;
            }
        }

        // One record per cue, in stable time order. Simultaneous cues see earlier
        // writes on the same frame, unlike an ordinary seek to that timestamp.
        public sealed class Change
        {
            public StageState Before { get; }
            public StageState Goal { get; }
            public IReadOnlyList<string> Channels { get; }
            private readonly IReadOnlyDictionary<string, string> beforeImages, goalImages;

            internal Change(StageState before, StageState goal, List<string> channels,
                IReadOnlyDictionary<string, string> beforeImages, IReadOnlyDictionary<string, string> goalImages)
            {
                Before = before;
                Goal = goal.Clone();
                Channels = channels;
                this.beforeImages = beforeImages;
                this.goalImages = goalImages;
            }

            public string BeforeImage(string id) => beforeImages.TryGetValue(id, out var key) ? key : null;
            public string GoalImage(string id) => goalImages.TryGetValue(id, out var key) ? key : null;
        }

        private StageTimeline(StageReducerTuning tuning, Checkpoint initial, IEnumerable<StageCue> commands,
            LayerProfileCurve layers, List<Change> changes)
        {
            profile = layers ?? LayerProfileCurve.DefaultByLevel;
            var point = initial;
            if (changes != null)
                point = new Checkpoint { Goal = initial.Goal, Images = new Dictionary<string,string>(initial.Images) };
            points.Add(point);

            // Stable ordering matters for commands sharing a frame (spawn before cast/fade).
            var cues = commands.OrderBy(c => c.At).ToArray();
            var clips = new List<ClipInstance>();
            var channels = new ChannelId[cues.Length];
            for (int i = 0; i < cues.Length; ++i)
            {
                var cue = cues[i];
                if (cue.Duration == 0) continue;
                var id = channels[i] = new ChannelId("cue" + i, "phase");
                basis[id] = 0f;
                var track = new Track(id, new FloatCurve(new[] {
                    new CurveKey(0, 0), new CurveKey(cue.Duration, 1)
                }));
                clips.Add(new ClipInstance(new AnimationClip(cue.Command.Name, cue.Duration, new[] { track }),
                    cue.At, holdEnd: true));
            }
            timeline = new AnimationTimeline(new[] { new TimelineLayer("stage", clips) });

            for (int i = 0; i < cues.Length; i++)
            {
                var cue = cues[i];
                var source = Evaluate(point, cue.At);
                var next = new Checkpoint
                {
                    At = cue.At, Goal = point.Goal,
                    Images = new Dictionary<string, string>(point.Images),
                    Writers = new Dictionary<string, Action<StageState, Pose>>(point.Writers)
                };
                // Relative moves begin at the visible position, even when a previous move is still running.
                if (cue.Command.Name == "bg_move" && source.TryResolveSlot(cue.Command.Arg(0), out var moving))
                {
                    var key = StageState.NodeKeyOf(moving, NodeTargets.SlotTrackNodeId);
                    if (source.Nodes.TryGetState(key, out var position))
                    {
                        next.Goal = next.Goal.Clone();
                        next.Goal.Nodes.SetState(key, position);
                    }
                }
                Apply(next, cue.Command, tuning);
                var writes = changes == null ? null : new List<string>();
                Bind(point.Goal, source, next, cue, channels[i], writes);
                changes?.Add(new Change(source, next.Goal, writes, point.Images, next.Images));
                points.Add(point = next);
            }
        }

        private static void Apply(Checkpoint point, StageCommand command, StageReducerTuning tuning)
        {
            // Sounds and waits have no visual state and must never fire while scrubbing.
            switch (command.Name)
            {
                case "bgm": case "sfx": case "stop_bgm": case "stop_all_sfx":
                case "stop_sfx": case "voice": case "pause": return;
            }
            var state = point.Goal = StageReducer.Apply(point.Goal, command, tuning);
            var key = command.Arg(0);
            if (key == null) return;
            if (!state.TryResolveSlot(key, out string slot)) slot = key;
            if (!state.HasSlot(slot)) return;
            switch (command.Name)
            {
                case "bg_spawn": case "bg_sprite": point.Images[slot] = command.Arg(1); break;
                case "cast": point.Images[slot] = PortraitKeyNormalizer.EmotionCode(command.Arg(3, "1")); break;
                case "face": case "face_swap": point.Images[slot] = PortraitKeyNormalizer.EmotionCode(command.Arg(1, "1")); break;
                case "slot": point.Images.Remove(slot); break;
            }
        }

        private void Bind(StageState old, StageState from, Checkpoint next, StageCue cue, ChannelId clock,
            List<string> writes)
        {
            var end = next.Goal;
            var command = cue.Command;
            void Write(string key, Action<StageState, float> apply)
            {
                writes?.Add(key);
                if (cue.Duration == 0) next.Writers.Remove(key);
                else next.Writers[key] = (s, phases) =>
                {
                    float phase = phases[clock].Number;
                    apply(s, (1 - phase) * cue.Duration <= TimeTolerance
                        ? 1f : EaseFunctions.Evaluate(cue.Ease, phase));
                };
            }
            // Shot axes are independent. Pan may run concurrently with zoom, roll and a dolly.
            var a = from.Shot;
            var b = end.Shot;
            bool reset = command.Name == "shot_reset_all";
            bool lens = reset || command.Name == "shot_reset";
            if (lens || command.Name == "shot_zoom")
                Write("zoom", (s,t) => s.Shot = s.Shot.WithLens(Mix(a.Zoom,b.Zoom,t), s.Shot.PanInRigSpace, s.Shot.FocusPointInRigSpace));
            if (lens || command.Name == "shot_pan")
                Write("pan", (s,t) => s.Shot = s.Shot.WithLens(s.Shot.Zoom, Mix(a.PanInRigSpace,b.PanInRigSpace,t), s.Shot.FocusPointInRigSpace));
            if (lens || command.Name == "shot_focus")
                Write("focus", (s,t) => s.Shot = s.Shot.WithLens(s.Shot.Zoom, s.Shot.PanInRigSpace, Mix(a.FocusPointInRigSpace,b.FocusPointInRigSpace,t)));
            if (reset || command.Name == "shot_track")
                Write("track", (s,t) => s.Shot = Body(s.Shot, Mix(a.Track,b.Track,t), s.Shot.Dolly, s.Shot.Roll));
            if (reset || command.Name == "shot_dolly")
                Write("dolly", (s,t) => s.Shot = Body(s.Shot, s.Shot.Track, Mix(a.Dolly,b.Dolly,t), s.Shot.Roll));
            if (reset || command.Name == "shot_roll")
                Write("roll", (s,t) => s.Shot = Body(s.Shot, s.Shot.Track, s.Shot.Dolly, Mix(a.Roll,b.Roll,t)));

            string target = null, alpha = null;
            if (command.Arg(0) != null && end.TryResolveSlot(command.Arg(0), out var id))
            {
                switch (command.Name)
                {
                    case "place": case "bg_move": target = StageState.NodeKeyOf(id, NodeTargets.SlotTrackNodeId); break;
                    case "char_scale_to": case "bg_scale": target = StageState.NodeKeyOf(id, "CharacterPortrait_ActingScale"); break;
                    case "char_rotate_to": target = StageState.NodeKeyOf(id, "CharacterPortrait_SwayPivot"); break;
                    case "fade": case "fade_in": case "fade_out": case "bg_fade_in": case "bg_fade_out":
                        alpha = StageState.NodeKeyOf(id, NodeTargets.PortraitParentNodeId); break;
                }
            }
            foreach (var key in end.Nodes.Keys)
            {
                if (!old.Nodes.TryGetState(key, out var prev)) continue;
                bool respawn = (command.Name == "slot" || command.Name == "bg_spawn") &&
                    key.StartsWith(command.Arg(0) + "/", StringComparison.Ordinal);
                var x = from.Nodes.GetState(key);
                var y = end.Nodes.GetState(key);
                if (respawn || key == target || !prev.Equals(y))
                    Write(key, (s,t) => s.Nodes.SetState(key, new RectNodeState(
                        Mix(x.AnchoredPosition,y.AnchoredPosition,t), Mix(x.AnchorMin,y.AnchorMin,t),
                        Mix(x.AnchorMax,y.AnchorMax,t), Mix(x.Pivot,y.Pivot,t), Mix(x.SizeDelta,y.SizeDelta,t),
                        x.LocalScale + (y.LocalScale - x.LocalScale) * t,
                        x.LocalEulerAngles + (y.LocalEulerAngles - x.LocalEulerAngles) * t)));
                if (respawn || key == alpha || old.GetAlpha(key) != end.GetAlpha(key))
                {
                    float start = from.GetAlpha(key), stop = end.GetAlpha(key);
                    Write(key + ":alpha", (s,t) => s.SetAlpha(key, Mix(start, stop, t)));
                }
            }
        }

        private static ShotIntentState Body(ShotIntentState s, Vec2 track, float dolly, float roll)
            => new(s.Zoom, s.PanInRigSpace, s.FocusPointInRigSpace, track, dolly, roll);
        private static float Mix(float a, float b, float t) => a + (b - a) * t;
        private static Vec2 Mix(Vec2 a, Vec2 b, float t) => a + (b - a) * t;

        private StageState Evaluate(Checkpoint point, double time)
        {
            var state = point.Goal.Clone();
            if (point.Writers.Count == 0) return state;
            var phases = new Pose();
            AnimationMixer.Evaluate(basis, timeline, time, phases);
            foreach (var apply in point.Writers.Values) apply(state, phases);
            return state;
        }

        public PreviewFrame Sample(double seconds)
        {
            if (!(seconds >= 0 && seconds < double.PositiveInfinity)) throw new ArgumentOutOfRangeException(nameof(seconds));
            int lo = 0, hi = points.Count;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) / 2;
                if (points[mid].At <= seconds + TimeTolerance) lo = mid;
                else hi = mid;
            }
            var point = points[lo];
            return new PreviewFrame(Evaluate(point, Math.Max(seconds, point.At)), point.Images, profile);
        }
    }
}
