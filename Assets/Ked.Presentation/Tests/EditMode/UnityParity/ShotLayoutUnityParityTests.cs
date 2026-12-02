using System.Collections.Generic;
using NUnit.Framework;
using Ked.Presentation.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ked.Presentation.Tests.UnityParity
{
    /// <summary>
    /// 무대 리그 리팩터의 오라클 — 런타임 샷 시스템이 무대에 쓰는 트랜스폼 전부(무대마다 카메라 노드 5 + 그 무대에 선 리그의 루트)가
    /// 코어 ShotLayoutMath의 출력과 같아야 한다. 본 무대는 Solve(intent), 덮는 무대는 Solve(Default)다(2026-11-06 역할).
    /// 깊이에 따른 차이는 리그 루트에 쓴다 — 리그의 깊이(level 눈금)로 푼다. 층 노드는 항등으로 남는다(docs/PLAN_slot-depth.md).
    ///
    /// P1에서는 종전 런타임 식(PresentationResponseMath)과 코어 식이 같음을 고정했고,
    /// P2/P3(런타임이 코어 식을 쓰고 무대를 스키마가 세운 뒤)에도 같은 판정이 그대로 통과한다 — 동작 불변의 증명이다.
    ///
    /// 무대는 StageRigBuilder가 세운다(씬과 같은 경로). 세 무대 × 층 다섯, 무대마다 깊이가 다른 리그 넷.
    /// </summary>
    public sealed class ShotLayoutUnityParityTests
    {
        private const float Eps = 1e-4f;

        private static readonly string[] StageKeys = { "stage00", "stage01", "stage02" };

        private readonly List<GameObject> _spawned = new();

        // 깊이의 반응 곡선 — 조립이 쓰는 것과 같다(level 눈금).
        private static readonly LayerProfileCurve Curve = LayerProfileCurve.DefaultByLevel;

        // 무대마다 세우는 리그의 깊이 — 배경 쪽 끝 · 그 사이(보간) · 인물 범위의 둘.
        private static readonly float[] RigLevels = { DepthLevelLabels.Far, 5f, DepthLevelLabels.Mid, DepthLevelLabels.Close };

        private RectTransform _mount;
        private StageRigRegistry _stages;
        private CharacterRigRegistry _rigs;
        private PresentationShotResponseSystem _system;

        // 무대 키 → 그 무대에 세운 리그(RigLevels와 같은 순서).
        private readonly Dictionary<string, List<CharacterRigRefs>> _rigsByStage = new();

        [SetUp]
        public void SetUp()
        {
            _mount = NewRoot("__StageViewportLayer");

            _stages = new StageRigRegistry(new StageRigBuilder());

            foreach (string key in StageKeys)
                _stages.Build(_mount, key, StageLayerLabels.Depths);

            _rigs = new CharacterRigRegistry();
            _system = new PresentationShotResponseSystem(_stages, _rigs, Curve);

            _rigsByStage.Clear();

            foreach (StageRigRefs stage in _stages.All)
            {
                List<CharacterRigRefs> rigs = new();

                foreach (float level in RigLevels)
                    rigs.Add(BuildRigOn(stage, level));

                _rigsByStage[stage.StageKey] = rigs;
            }
        }

        // SetupCharRigCommand와 같은 배선 — 층의 Content 아래에 세우고, 무대 · 층 · 깊이를 적고, 장부에 올린다.
        private CharacterRigRefs BuildRigOn(StageRigRefs stage, float level)
        {
            StageLayerRefs layer = stage.GetLayer(StageLayerLabels.Mid);

            CharacterRigBuilder builder = new();
            RectTransform rigRoot = builder.BuildCharacterRigRoot();
            rigRoot.SetParent(layer.Content, false);

            builder.BindRefsFromRoot(rigRoot, "", out CharacterRigRefs refs);
            refs.StandOn(stage, layer);
            refs.Depth = level;

            _rigs.Register($"{stage.StageKey}_rig_{_rigCount++}", refs);
            return refs;
        }

        private int _rigCount;

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in _spawned)
            {
                if (go != null)
                    Object.DestroyImmediate(go);
            }

            _spawned.Clear();
        }

        private RectTransform NewRoot(string name)
        {
            GameObject go = new(name, typeof(RectTransform));
            _spawned.Add(go);

            RectTransform rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(1920f, 1080f);
            rect.anchoredPosition = Vector2.zero;
            return rect;
        }

        private static readonly ShotIntentState[] Intents =
        {
            ShotIntentState.Default,
            new(6f, Vec2.Zero, Vec2.Zero),                               // 줌만
            new(0f, new Vec2(250f, -30f), Vec2.Zero),                    // 팬만
            new(6f, Vec2.Zero, new Vec2(100f, 0f)),                      // 줌 + 초점 오른쪽
            new(6f, new Vec2(250f, -30f), new Vec2(-100f, 40f)),         // 전부 + 초점 왼쪽 위
            new(-4f, new Vec2(-120f, 60f), new Vec2(0f, -200f)),         // 줌 아웃 + 초점 아래
            new(0f, Vec2.Zero, Vec2.Zero, new Vec2(240f, -60f), 0f, 0f), // 트랙만
            new(0f, Vec2.Zero, Vec2.Zero, Vec2.Zero, 5f, 0f),            // 달리만
            new(0f, Vec2.Zero, Vec2.Zero, Vec2.Zero, 0f, 12f),           // 롤만
            new(3f, new Vec2(80f, -20f), new Vec2(100f, 0f), new Vec2(240f, 60f), 4f, -8f),   // 전부
        };

        [Test]
        public void 런타임이_무대에_쓰는_트랜스폼_전부가_코어_Solve와_같다()
        {
            foreach (ShotIntentState intent in Intents)
            {
                _system.Snap(intent.ToUnity());

                string tag = $"intent={{{intent}}}";

                foreach (StageRigRefs stage in _stages.All)
                {
                    ShotIntentState followed = stage.Role == StageRole.Main ? intent : ShotIntentState.Default;
                    CameraRigRefs camera = stage.Camera;
                    CameraPose pose = ShotLayoutMath.SolveCamera(in followed);

                    Assert.That(camera.Pan.anchoredPosition.x, Is.EqualTo(pose.Pan.X).Within(Eps), $"{tag} {stage.StageKey} 팬 x");
                    Assert.That(camera.Pan.anchoredPosition.y, Is.EqualTo(pose.Pan.Y).Within(Eps), $"{tag} {stage.StageKey} 팬 y");
                    Assert.That(camera.Zoom.localScale.x, Is.EqualTo(pose.ZoomScale).Within(Eps), $"{tag} {stage.StageKey} 줌 배율 x");
                    Assert.That(camera.Zoom.localScale.y, Is.EqualTo(pose.ZoomScale).Within(Eps), $"{tag} {stage.StageKey} 줌 배율 y");
                    Assert.That(Mathf.DeltaAngle(camera.Roll.localEulerAngles.z, pose.Roll), Is.EqualTo(0f).Within(Eps), $"{tag} {stage.StageKey} 롤");
                    Assert.That(camera.Dolly.localScale.x, Is.EqualTo(pose.DollyScale).Within(Eps), $"{tag} {stage.StageKey} 달리 배율");
                    Assert.That(camera.Track.anchoredPosition.x, Is.EqualTo(pose.TrackPosition.X).Within(Eps), $"{tag} {stage.StageKey} 트랙 x");
                    Assert.That(camera.Track.anchoredPosition.y, Is.EqualTo(pose.TrackPosition.Y).Within(Eps), $"{tag} {stage.StageKey} 트랙 y");

                    // 흔들림 노드는 의도가 쓰지 않는다 — 항등 그대로다.
                    Assert.That(camera.Shake.anchoredPosition, Is.EqualTo(Vector2.zero), $"{tag} {stage.StageKey} 흔들림");

                    // 리그 루트에 쓰는 값은 코어가 그 리그의 깊이로 낸 노드 로컬 값 그대로다.
                    foreach (CharacterRigRefs rig in _rigsByStage[stage.StageKey])
                    {
                        LayerResponse expected = ShotLayoutMath.SolveLayer(in followed, rig.Depth, Curve);
                        string where = $"{tag} {stage.StageKey}/깊이 {rig.Depth}";

                        Assert.That(rig.RigRoot.anchoredPosition.x, Is.EqualTo(expected.LocalPosition.X).Within(Eps), $"{where} 위치 x");
                        Assert.That(rig.RigRoot.anchoredPosition.y, Is.EqualTo(expected.LocalPosition.Y).Within(Eps), $"{where} 위치 y");
                        Assert.That(rig.RigRoot.localScale.x, Is.EqualTo(expected.Scale.X).Within(Eps), $"{where} 배율 x");
                        Assert.That(rig.RigRoot.localScale.y, Is.EqualTo(expected.Scale.Y).Within(Eps), $"{where} 배율 y");
                    }

                    // 층 노드에는 쓰지 않는다 — 항등 그대로다.
                    foreach (StageLayerRefs layer in stage.Layers)
                    {
                        Assert.That(layer.Rect.anchoredPosition, Is.EqualTo(Vector2.zero), $"{tag} {stage.StageKey}/{StageLayerLabels.NameOf(layer.Depth)} 층 위치");
                        Assert.That(layer.Rect.localScale, Is.EqualTo(Vector3.one), $"{tag} {stage.StageKey}/{StageLayerLabels.NameOf(layer.Depth)} 층 배율");
                    }
                }
            }
        }

        [Test]
        public void 샷은_본_무대만_움직이고_덮는_무대는_중립에_고정이다()
        {
            _system.Snap(Intents[4].ToUnity());

            Assert.That(_stages.Get(StageRoles.MainStageKey).Camera.Zoom.localScale.x, Is.Not.EqualTo(1f), "본 무대는 따른다");

            foreach (StageRigRefs stage in _stages.All)
            {
                if (stage.Role == StageRole.Main)
                    continue;

                foreach (CameraRigSchema.NodeDef node in CameraRigSchema.Nodes)
                {
                    RectTransform rect = stage.Camera.Get(node.Id);

                    Assert.That(rect.anchoredPosition, Is.EqualTo(Vector2.zero), $"{stage.StageKey} {node.Id} 위치");
                    Assert.That(rect.localScale, Is.EqualTo(Vector3.one), $"{stage.StageKey} {node.Id} 배율");
                    Assert.That(rect.localEulerAngles, Is.EqualTo(Vector3.zero), $"{stage.StageKey} {node.Id} 회전");
                }

                foreach (StageLayerRefs layer in stage.Layers)
                {
                    Assert.That(layer.Rect.anchoredPosition, Is.EqualTo(Vector2.zero), $"{stage.StageKey}/{StageLayerLabels.NameOf(layer.Depth)} 위치");
                    Assert.That(layer.Rect.localScale, Is.EqualTo(Vector3.one), $"{stage.StageKey}/{StageLayerLabels.NameOf(layer.Depth)} 배율");
                }
            }
        }

        [Test]
        public void 역할은_무대_키로_정한다()
        {
            Assert.That(_stages.Get("stage00").Role, Is.EqualTo(StageRole.Main));
            Assert.That(_stages.Get("stage01").Role, Is.EqualTo(StageRole.Overlay));
            Assert.That(_stages.Get("stage02").Role, Is.EqualTo(StageRole.Overlay));
        }

        [Test]
        public void 중립은_Solve_Default다()
        {
            // 샷을 한 번 움직인 뒤에도 중립은 Default의 값이어야 한다.
            _system.Snap(Intents[4].ToUnity());

            StageRigRefs stage = _stages.Get("stage01");
            ShotLayout neutral = ShotLayoutMath.Solve(ShotIntentState.Default, stage.LayerDepths, LayerProfileCurve.Default);

            // 카메라 노드의 중립은 전부 항등이다 — 본 무대의 것도(지금 샷이 움직여 놓았다).
            foreach (StageRigRefs each in _stages.All)
            foreach (CameraRigSchema.NodeDef node in CameraRigSchema.Nodes)
            {
                Assert.That(_system.TryGetNeutral(each.Camera.Get(node.Id), out Vector2 cameraPos, out Vector3 cameraScale), Is.True, $"{each.StageKey} {node.Id}");
                Assert.That(cameraPos, Is.EqualTo(Vector2.zero), $"{each.StageKey} {node.Id} 위치");
                Assert.That(cameraScale, Is.EqualTo(Vector3.one), $"{each.StageKey} {node.Id} 배율");
            }

            for (int l = 0; l < stage.Layers.Count; l++)
            {
                StageLayerRefs layer = stage.Layers[l];

                Assert.That(_system.TryGetNeutral(layer.Rect, out Vector2 pos, out Vector3 scale), Is.True, StageLayerLabels.NameOf(layer.Depth));
                Assert.That(pos.x, Is.EqualTo(neutral.Layers[l].LocalPosition.X).Within(Eps));
                Assert.That(scale.x, Is.EqualTo(neutral.Layers[l].Scale.X).Within(Eps));
            }

            // 리그 루트의 중립은 항등이다 — 본 무대의 것도(지금 샷이 깊이만큼의 반응을 써 놓았다).
            foreach (StageRigRefs each in _stages.All)
            foreach (CharacterRigRefs rig in _rigsByStage[each.StageKey])
            {
                Assert.That(_system.TryGetNeutral(rig.RigRoot, out Vector2 rootPos, out Vector3 rootScale), Is.True, $"{each.StageKey} 깊이 {rig.Depth}");
                Assert.That(rootPos, Is.EqualTo(Vector2.zero), $"{each.StageKey} 깊이 {rig.Depth} 위치");
                Assert.That(rootScale, Is.EqualTo(Vector3.one), $"{each.StageKey} 깊이 {rig.Depth} 배율");
            }

            // 무대 루트 · 마스크 · Content · 무대 밖은 샷 소유가 아니다.
            Assert.That(_system.TryGetNeutral(stage.Root, out _, out _), Is.False);
            Assert.That(_system.TryGetNeutral(stage.MaskRoot, out _, out _), Is.False);
            Assert.That(_system.TryGetNeutral(stage.Layers[0].Content, out _, out _), Is.False);
            Assert.That(_system.TryGetNeutral(_mount, out _, out _), Is.False);
        }

        // ── 축마다 전환 — 커맨드는 제가 적은 축만 다시 조준한다 ─────────

        [Test]
        public void 적은_축만_바뀌고_나머지_축은_그대로다()
        {
            ShotIntentState a = Intents[9];
            ShotIntentState b = new(-2f, new Vec2(-300f, 10f), new Vec2(-50f, 5f), new Vec2(-90f, 30f), -3f, 20f);

            foreach (ShotAxes axes in new[] { ShotAxes.Zoom, ShotAxes.Pan, ShotAxes.Roll, ShotAxes.Dolly, ShotAxes.Track, ShotAxes.Lens, ShotAxes.Body })
            {
                _system.Snap(a.ToUnity());
                _system.Snap(b.ToUnity(), axes);

                ShotIntentState now = _system.Intent.ToCore();

                bool zoom = (axes & ShotAxes.Zoom) != 0;
                bool pan = (axes & ShotAxes.Pan) != 0;
                bool roll = (axes & ShotAxes.Roll) != 0;
                bool dolly = (axes & ShotAxes.Dolly) != 0;
                bool track = (axes & ShotAxes.Track) != 0;

                Assert.That(now.Zoom, Is.EqualTo(zoom ? b.Zoom : a.Zoom), $"{axes} 줌");
                Assert.That(now.FocusPointInRigSpace, Is.EqualTo(zoom ? b.FocusPointInRigSpace : a.FocusPointInRigSpace), $"{axes} 초점은 줌에 실린다");
                Assert.That(now.PanInRigSpace, Is.EqualTo(pan ? b.PanInRigSpace : a.PanInRigSpace), $"{axes} 팬");
                Assert.That(now.Roll, Is.EqualTo(roll ? b.Roll : a.Roll), $"{axes} 롤");
                Assert.That(now.Dolly, Is.EqualTo(dolly ? b.Dolly : a.Dolly), $"{axes} 달리");
                Assert.That(now.Track, Is.EqualTo(track ? b.Track : a.Track), $"{axes} 트랙");

                // 화면도 같은 한 벌이다 — 압축은 전환을 남기지 않는다.
                Assert.That(_system.Presented.ToCore().ToString(), Is.EqualTo(now.ToString()), $"{axes} 화면 = 의도");
                Assert.That(_system.IsTransitioning(ShotAxes.All), Is.False, $"{axes}");
            }
        }

        [Test]
        public void 길이_0의_전환은_그_축을_바로_쓰고_전환을_남기지_않는다()
        {
            ShotIntentState target = Intents[9];

            _system.Follow(target.ToUnity(), ShotAxes.Body, 0f, EaseKind.Linear);

            ShotIntentState now = _system.Presented.ToCore();

            Assert.That(now.Track, Is.EqualTo(target.Track));
            Assert.That(now.Dolly, Is.EqualTo(target.Dolly));
            Assert.That(now.Zoom, Is.EqualTo(0f), "렌즈는 건드리지 않았다");
            Assert.That(now.Roll, Is.EqualTo(0f), "롤도");
            Assert.That(_system.IsTransitioning(ShotAxes.All), Is.False);

            StageRigRefs main = _stages.Get(StageRoles.MainStageKey);
            Assert.That(main.Camera.Track.anchoredPosition.x, Is.EqualTo(-target.Track.X).Within(Eps), "트랙 노드 = −track");
            Assert.That(main.Camera.Zoom.localScale.x, Is.EqualTo(1f).Within(Eps));
        }

        [Test]
        public void 장면_경계는_모든_축을_기본으로_돌린다()
        {
            _system.Snap(Intents[9].ToUnity());
            _system.Clear();

            Assert.That(_system.Intent.ToCore().ToString(), Is.EqualTo(ShotIntentState.Default.ToString()));

            foreach (CameraRigSchema.NodeDef node in CameraRigSchema.Nodes)
            {
                RectTransform rect = _stages.Get(StageRoles.MainStageKey).Camera.Get(node.Id);

                Assert.That(rect.anchoredPosition, Is.EqualTo(Vector2.zero), node.Id.ToString());
                Assert.That(rect.localScale, Is.EqualTo(Vector3.one), node.Id.ToString());
            }
        }

        // ── 흔들림 — 의도가 아니다. 얹혔다가 항등으로 돌아온다 ───────────

        private static MotionClip ShakeClip()
            => new()
            {
                Name = "hit", Rig = MotionRules.CameraRig, Duration = 0.3f, End = MotionEnd.Restore,
                Channels = new[]
                {
                    new MotionChannel
                    {
                        Node = MotionRules.CameraShakeNode,
                        Kind = MotionChannelKind.Position,
                        X = new[] { new CurveKey(0f, 0f, 0f, 0f), new CurveKey(0.1f, 14f, 0f, 0f), new CurveKey(0.3f, 0f, 0f, 0f) },
                    },
                },
            };

        [Test]
        public void 흔들림을_끊으면_노드가_항등으로_돌아오고_샷_의도는_그대로다()
        {
            ShotIntentState intent = Intents[9];
            _system.Snap(intent.ToUnity());

            RectTransform shake = _stages.Get(StageRoles.MainStageKey).Camera.Shake;

            _system.Shake.Play(ShakeClip(), 1.5f);
            Assert.That(_system.Shake.IsPlaying, Is.True);

            // 도는 중의 값을 손으로 흉내 낸다 — 끊으면 무엇이 남아 있든 항등이다.
            shake.anchoredPosition = new Vector2(9f, -4f);
            shake.localEulerAngles = new Vector3(0f, 0f, 0.7f);

            _system.Shake.Stop();

            Assert.That(_system.Shake.IsPlaying, Is.False);
            Assert.That(shake.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(shake.localScale, Is.EqualTo(Vector3.one));
            Assert.That(shake.localEulerAngles, Is.EqualTo(Vector3.zero));
            Assert.That(_system.Intent.ToCore().ToString(), Is.EqualTo(intent.ToString()), "흔들림은 의도를 건드리지 않는다");
        }

        [Test]
        public void 장면_경계는_흔들림도_끊는다()
        {
            _system.Shake.Play(ShakeClip(), 1f);
            _system.Clear();

            Assert.That(_system.Shake.IsPlaying, Is.False);
            Assert.That(_stages.Get(StageRoles.MainStageKey).Camera.Shake.anchoredPosition, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void 흔들리는_중에_재도_무대는_중립이고_하네스는_남은_흔들림을_잡는다()
        {
            ShotIntentState intent = Intents[4];
            _system.Snap(intent.ToUnity());

            RectTransform shake = _stages.Get(StageRoles.MainStageKey).Camera.Shake;
            shake.anchoredPosition = new Vector2(9f, 0f);

            // 측정은 흔들림 노드를 항등으로 본다.
            Assert.That(_system.TryGetNeutral(shake, out Vector2 pos, out Vector3 scale), Is.True);
            Assert.That(pos, Is.EqualTo(Vector2.zero));
            Assert.That(scale, Is.EqualTo(Vector3.one));

            // 정착한 프레임에 흔들림이 남아 있으면 불일치다.
            StageStateComparer.Result result = new();
            StageStateComparer.CompareStageView(in intent, StageStateCapture.CaptureStageView(_stages, _rigs), Curve, result);

            Assert.That(result.IsEquivalent, Is.False);
            Assert.That(result.Mismatches.Exists(m => m.StartsWith("stage:stage00.cameraShake")), Is.True, string.Join("\n", result.Mismatches));
        }

        // ── 하네스 경로 — 캡처한 무대 뷰가 접힌 샷과 등가다 ─────────────

        [Test]
        public void 캡처한_무대_뷰는_같은_의도를_코어로_푼_값과_등가다()
        {
            foreach (ShotIntentState intent in Intents)
            {
                _system.Snap(intent.ToUnity());

                StageViewSnapshot view = StageStateCapture.CaptureStageView(_stages, _rigs);

                StageStateComparer.Result result = new();
                StageStateComparer.CompareStageView(in intent, view, Curve, result);

                Assert.That(result.IsEquivalent, Is.True, $"{intent}\n" + string.Join("\n", result.Mismatches));

                // 무대마다, 리그가 선 깊이마다 하나씩 견준다.
                Assert.That(result.ComparedLayers, Is.EqualTo(StageKeys.Length * RigLevels.Length));
            }
        }

        [Test]
        public void 리그_루트를_손으로_흔들면_하네스가_잡는다()
        {
            ShotIntentState intent = Intents[4];
            _system.Snap(intent.ToUnity());

            // 덮는 무대의 close(20)에 선 리그 — RigLevels의 마지막.
            CharacterRigRefs rig = _rigsByStage["stage01"][RigLevels.Length - 1];
            rig.RigRoot.anchoredPosition += new Vector2(5f, 0f);

            StageStateComparer.Result result = new();
            StageStateComparer.CompareStageView(in intent, StageStateCapture.CaptureStageView(_stages, _rigs), Curve, result);

            Assert.That(result.IsEquivalent, Is.False);
            Assert.That(result.Mismatches.Count, Is.EqualTo(1), string.Join("\n", result.Mismatches));
            Assert.That(result.Mismatches[0], Does.StartWith("stage:stage01/layer:20.center"));
        }

        [Test]
        public void 리그_안의_점이_보이는_자리는_코어_합성식과_같다()
        {
            // 리그 루트 안의 점이 무대 루트의 어디에 보이는가 — 툴 프리뷰가 쓰는 식. 깊이는 그 리그의 것이다.
            ShotIntentState intent = Intents[4];
            _system.Snap(intent.ToUnity());

            StageRigRefs stage = _stages.Get("stage00");

            foreach (CharacterRigRefs rig in _rigsByStage["stage00"])
            {
                Vector3 p = new(120f, -260f, 0f);
                Vector3 seen = stage.Root.InverseTransformPoint(rig.RigRoot.TransformPoint(p));

                LayerResponse response = ShotLayoutMath.SolveLayer(in intent, rig.Depth, Curve);
                CameraPose camera = ShotLayoutMath.SolveCamera(in intent);
                Vec2 expected = ShotLayoutMath.ProjectToRigSpace(new Vec2(p.x, p.y), in camera, in response);

                Assert.That(seen.x, Is.EqualTo(expected.X).Within(1e-3f), $"깊이 {rig.Depth}");
                Assert.That(seen.y, Is.EqualTo(expected.Y).Within(1e-3f), $"깊이 {rig.Depth}");
            }
        }

        [Test]
        public void 나중에_선_리그는_제_깊이의_반응을_받아_선다()
        {
            ShotIntentState intent = Intents[4];
            _system.Snap(intent.ToUnity());

            // slot이 하는 일 — 세우고, 지금 샷으로 그 리그의 반응을 쓴다.
            CharacterRigRefs late = BuildRigOn(_stages.Get("stage00"), 2f);

            Assert.That(late.RigRoot.localScale.x, Is.EqualTo(1f).Within(Eps), "선 직후는 항등");

            _system.ApplyResponseTo(late);

            LayerResponse expected = ShotLayoutMath.SolveLayer(in intent, 2f, Curve);
            Assert.That(late.RigRoot.localScale.x, Is.EqualTo(expected.Scale.X).Within(Eps));
            Assert.That(late.RigRoot.anchoredPosition.x, Is.EqualTo(expected.LocalPosition.X).Within(Eps));
            Assert.That(_system.TryGetNeutral(late.RigRoot, out _, out _), Is.True, "샷이 쓰는 노드로 안다");

            // 깊이를 바꾸면(SlotDepthSystem이 하는 일) 다시 쓴 값이 새 깊이의 것이다.
            late.Depth = DepthLevelLabels.Mid;
            _system.ApplyResponseTo(late);

            Assert.That(late.RigRoot.localScale.x, Is.EqualTo(1f).Within(Eps), "인물 범위는 평평하다");
            Assert.That(late.RigRoot.anchoredPosition, Is.EqualTo(Vector2.zero));
        }
    }
}
