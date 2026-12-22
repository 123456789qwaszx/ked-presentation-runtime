using System;
using System.Collections.Generic;
using System.Linq;
using Ked.Presentation.Core;
using Ked.Progression;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.UI;

// LateUpdate에서 읽기만 한다. StageRigRegistry.Get은 없는 무대를 만들 수 있으므로 사용하지 않는다.
public sealed class StudioSceneCapture
{
    private readonly List<KeyValuePair<string, CharacterRigRefs>> _rigs = new();
    private readonly List<CanvasGroup> _groups = new();
    private bool _warned;

    public JObject Capture(PresentationStage stage, StageRigRegistry stages, BgmPlayer audio,
        ChapterDefinition chapter, ChapterState state, ScriptCatalog scripts)
    {
        if (stage == null || stages == null || chapter == null || state == null) return null;
        try
        {
            var camera = stages.All.FirstOrDefault(s => s.StageKey == StageRoles.MainStageKey)?.Camera;
            if (camera == null) return null;
            var shot = Pose(camera.Root, camera.Mount);
            var slots = new JArray();
            string background = null;
            int front = -1;
            _rigs.Clear();
            stage.characterRigs.CollectAliveRigEntries(_rigs);
            _rigs.Sort((a,b) => string.CompareOrdinal(a.Key,b.Key));
            foreach (var pair in _rigs)
            {
                var rig = pair.Value;
                if (rig.Space == null || stage.characterRigs.IsOutsideFold(pair.Key)) continue;
                var image = rig.CharacterPortraitSprite_Image;
                var wipe = rig.CharacterPortraitSpriteOverlay_Image;
                if (wipe != null && wipe.sprite != null && Visible(wipe)) image = wipe;
                if (image == null || image.sprite == null) continue;
                bool visible = Visible(image);
                if (rig.IsBackground)
                {
                    // GE03에는 주 무대의 대표 배경 한 장만 들어간다.
                    int order = rig.RigRoot.GetSiblingIndex();
                    if (visible && rig.Space.Key == StageRoles.MainStageKey && order > front)
                    {
                        front = order;
                        background = Key(image.sprite.name, "backgrounds/", ".png");
                    }
                    continue;
                }
                if (!stage.castRegistry.TryPeekCharacter(pair.Key, out var character)) continue;
                var pose = Pose(rig.Space.Mount, image.rectTransform);
                slots.Add(new JObject {
                    ["slot"] = pair.Key, ["place"] = rig.Space.Key, ["character"] = character,
                    ["sprite"] = Key(image.sprite.name, "portraits/" + character + "/", ".png"),
                    ["depth"] = Number(rig.Depth), ["x"] = pose.x, ["y"] = pose.y,
                    ["scale"] = pose.scale, ["rotation"] = pose.angle, ["visible"] = visible
                });
            }
            var stats = new JObject();
            foreach (var pair in state.Stats) stats[pair.Key] = pair.Value;
            var conditions = StudioConditions.Evaluate(chapter, state, scripts);
            if (slots.Count > 64 || stats.Count > 256 || conditions.Count > 256)
                throw new InvalidOperationException("GE03 item limit");
            var result = new JObject {
                ["background"] = background, ["bgm"] = Key(audio?.AudibleClip?.name, "audio/", ".wav"),
                ["camera"] = new JObject { ["x"] = shot.x, ["y"] = shot.y, ["zoom"] = shot.scale, ["roll"] = shot.angle },
                ["slots"] = slots, ["stats"] = stats, ["conditions"] = conditions
            };
            foreach (var token in result.Descendants())
            {
                string key = token is JProperty property ? property.Name :
                    token.Type == JTokenType.String ? (string)token : null;
                if (key != null && (key.Length == 0 || key.Length > 256 || key.Any(char.IsControl)))
                    throw new InvalidOperationException("GE03 invalid key");
            }
            _warned = false;
            return result;
        }
        catch (Exception e)
        {
            if (!_warned) Debug.LogWarning("[Studio] 장면 보고 보류 · " + e.GetType().Name);
            _warned = true;
            return null;
        }
    }

    private bool Visible(Image image)
    {
        if (!image.isActiveAndEnabled || image.color.a <= 0 || image.canvasRenderer.GetAlpha() <= 0) return false;
        _groups.Clear();
        image.GetComponentsInParent(false, _groups);
        foreach (var group in _groups)
        {
            if (!group.enabled) continue;
            if (group.alpha <= 0) return false;
            if (group.ignoreParentGroups) break;
        }
        return true;
    }

    private static string Key(string name, string prefix, string extension)
    {
        if (string.IsNullOrEmpty(name)) return null;
        name = name.Replace('\\', '/');
        if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) name = name.Substring(prefix.Length);
        return name.EndsWith(extension, StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - extension.Length) : name;
    }

    private static double Number(float value)
    {
        if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidOperationException("Non-finite pose");
        return Math.Round(value, 5);
    }

    // 최종 피벗과 로컬 +Y 축. 좌우 반전이 180도 회전으로 보고되지 않도록 세로 축을 쓴다.
    private static (double x, double y, double scale, double angle) Pose(Transform space, Transform item)
    {
        var position = space.InverseTransformPoint(item.position);
        Vector2 up = space.InverseTransformVector(item.TransformVector(Vector3.up));
        return (Number(position.x), Number(position.y), Number(up.magnitude),
            Number(Mathf.Atan2(-up.x, up.y) * Mathf.Rad2Deg));
    }
}
