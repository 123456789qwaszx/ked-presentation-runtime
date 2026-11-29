using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

// ─────────────────────────────────────────────────────────────────────────────
// motions.json — 모션 저장소. 이징 곡선(curves.json)과 같은 결이다: 작가 자산이라 대본 번들 곁에
// 살고, 여기서는 읽기만 한다. 만드는 쪽은 에디터의 내보내기(AnimationClip → motions.json)다.
// 파일이 없으면 모션 0개로 조용히 동작한다 — 모션을 안 쓰는 프로젝트가 정상 경로다.
//
// 스키마 (motions/2) — 배열이다(JsonUtility가 딕셔너리를 못 읽는다):
// {
//   "schema": "motions/2",
//   "motions": [
//     { "name": "nod", "rig": "character", "duration": 0.6, "end": "restore",
//       "channels": [
//         { "node": "CharacterPortrait_Track_Move", "kind": "position",
//           "y": [ { "t": 0, "v": 0, "inTangent": 0, "outTangent": -120 }, … ] }
//       ] }
//   ]
// }
//
// end: restore | commit (필수 — 기본값 없음) · kind: position | scale | euler. 채널에 mode는 **없다** — relative/absolute는
// 재생하는 커맨드(motion slot name mode)가 정한다. motions/1의 "mode"는 읽을 때 무시된다(스키마 경고만).
// 성분 x·y·z는 생략 가능(= 건드리지 않는다). 키의 t는 **초**. 뜻은 docs/motion-contract.md가 규범이다.
//
// rig는 그 모션이 어느 리그의 것인가다(rig-schemas.json의 rigKind). 무대가 트는 리그는 둘이다(StageRigNodeIds):
//   character — motion 커맨드가 캐릭터 슬롯에 튼다
//   camera    — shot_shake가 본 무대의 카메라 리그에 튼다(화면 흔들림). Camera_Shake에만 키를 주고 end는 restore다
//
// 검증은 코어 MotionRules 한 곳이다(어긋난 모션은 로그 + 무시). 내보내기도 같은 규칙을 쓰므로
// "툴에서는 되는데 재생에서 사라지는" 모션이 안 생긴다.
// ─────────────────────────────────────────────────────────────────────────────
public sealed class MotionLibrary
{
    public const string BundleFileName = "motions.json";
    private const string ExpectedSchema = "motions/2";

    private readonly Dictionary<string, MotionClip> _clips;

    public static MotionLibrary Empty { get; } = new(new Dictionary<string, MotionClip>());

    /// <summary>
    /// 무대가 모션을 틀 수 있는 리그와 그 노드 — 리그 이름(rigKind) → 스키마 id.
    /// 호스트가 Parse에 그대로 넘긴다. 여기 없는 리그의 모션은 틀 데가 없으므로 읽을 때 걸러진다.
    /// </summary>
    public static IReadOnlyDictionary<string, string[]> StageRigNodeIds { get; } = new Dictionary<string, string[]>
    {
        [MotionRules.CharacterRig] = CharacterRigSchema.NodeIds(),
        [MotionRules.CameraRig] = CameraRigSchema.NodeIds(),
    };

    private MotionLibrary(Dictionary<string, MotionClip> clips)
    {
        _clips = clips;
    }

    public int Count => _clips.Count;

    /// <summary>리듀서 튜닝(StageReducerTuning.Motions)에 그대로 넘긴다 — 재생과 폴드가 같은 클립을 본다.</summary>
    public IReadOnlyDictionary<string, MotionClip> Clips => _clips;

    public bool TryGet(string name, out MotionClip clip)
        => _clips.TryGetValue(name ?? "", out clip);

    /// <summary>
    /// 다른 파일의 모션을 더한 새 저장소 — 모션 파일이 여럿일 때 호스트가 차례로 부른다
    /// (몸짓은 모션 툴이 쓰는 파일, 잰 클립은 다른 도구가 쓰는 파일 — ked-story-tools docs/PLAN.md §2.6 Q4).
    /// 같은 이름이 양쪽에 있으면 오류를 남기고 **앞의 것을 둔다** — 어느 쪽이 이긴다고 정하지 않는다. 겹치지 않게 고칠 일이다.
    /// </summary>
    public MotionLibrary With(MotionLibrary more, string moreLabel)
    {
        if (more == null || more.Count == 0)
            return this;

        Dictionary<string, MotionClip> clips = new(_clips);

        foreach (KeyValuePair<string, MotionClip> pair in more._clips)
        {
            if (clips.ContainsKey(pair.Key))
            {
                Debug.LogError(
                    $"[MotionLibrary] {moreLabel}: 모션 '{pair.Key}'이 앞서 읽은 파일에도 있다 — 뒤의 것을 무시한다. 이름이 겹치지 않게 한다.");
                continue;
            }

            clips.Add(pair.Key, pair.Value);
        }

        return new MotionLibrary(clips);
    }

    /// <summary>
    /// 본문을 읽는다. 파일을 어디서 가져오는지(Resources · TextAsset · 경로)는 호스트가 정한다 —
    /// 무대는 Application.dataPath를 열지 않는다.
    /// nodeIdsByRig를 주면 모션마다 제 리그(rig)의 스키마로 채널 노드를 검증하고, 모르는 리그의 모션은 거른다 —
    /// 런타임은 StageRigNodeIds를 넘긴다. 안 주면 리그와 노드는 보지 않는다(스키마가 없는 자리 — 내보내기의 되읽기 · 단위 테스트).
    /// </summary>
    public static MotionLibrary Parse(
        string json, string sourceLabel, IReadOnlyDictionary<string, string[]> nodeIdsByRig = null)
    {
        if (TryParse(json, sourceLabel, nodeIdsByRig, out MotionLibrary library, out string why))
            return library;

        Debug.LogError($"[MotionLibrary] {sourceLabel}: {why}. 모션 0개로 동작한다.");
        return Empty;
    }

    /// <summary>
    /// Parse와 같되, 문서를 못 읽은 것(깨진 JSON · 빈 문서)을 "모션이 0개인 문서"와 가려 알린다 — 못 읽었으면 false와 까닭(why).
    /// 오류를 남기지 않는다: 어떻게 할지는 부른 쪽이 정한다(재생 중 다시 읽기는 옛 목록을 지킨다 — docs/PLAN_author-asset-reload.md).
    /// 어긋난 모션 하나하나는 Parse와 똑같이 경고하고 거른다 — 그것은 못 읽은 것이 아니다.
    /// </summary>
    public static bool TryParse(
        string json,
        string sourceLabel,
        IReadOnlyDictionary<string, string[]> nodeIdsByRig,
        out MotionLibrary library,
        out string why)
    {
        library = null;
        why = null;

        FileDto file;

        try
        {
            file = JsonUtility.FromJson<FileDto>(json);
        }
        catch (Exception e)
        {
            why = $"JSON을 읽지 못했다 — {e.Message}";
            return false;
        }

        if (file == null)
        {
            why = "빈 문서다";
            return false;
        }

        if (file.schema != ExpectedSchema)
        {
            Debug.LogWarning(
                $"[MotionLibrary] {sourceLabel}: schema '{file.schema}' (기대 '{ExpectedSchema}'). " +
                "읽기는 시도한다 — 어긋나면 모션 단위 검증이 거른다.");
        }

        Dictionary<string, MotionClip> clips = new();

        if (file.motions != null)
        {
            foreach (MotionDto dto in file.motions)
            {
                if (!TryConvert(dto, sourceLabel, out MotionClip clip))
                    continue;

                string[] rigNodeIds = null;

                if (nodeIdsByRig != null && !nodeIdsByRig.TryGetValue(clip.Rig ?? "", out rigNodeIds))
                {
                    Warn(sourceLabel, clip.Name, $"모르는 리그다 ('{clip.Rig}') — 무대가 트는 리그는 {string.Join(" · ", nodeIdsByRig.Keys)}");
                    continue;
                }

                if (!MotionRules.TryValidate(clip, rigNodeIds, out string invalidWhy))
                {
                    Warn(sourceLabel, clip.Name, invalidWhy);
                    continue;
                }

                if (clips.ContainsKey(clip.Name))
                {
                    Warn(sourceLabel, clip.Name, "같은 이름이 둘이다 — 뒤의 것을 무시한다");
                    continue;
                }

                clips[clip.Name] = clip;
            }
        }

        library = new MotionLibrary(clips);
        return true;
    }

    private static bool TryConvert(MotionDto dto, string sourceLabel, out MotionClip clip)
    {
        clip = null;

        if (dto == null)
        {
            Warn(sourceLabel, "(null)", "항목이 비어 있다");
            return false;
        }

        string name = string.IsNullOrEmpty(dto.name) ? "(이름 없음)" : dto.name;

        if (!TryParseEnd(dto.end, out MotionEnd end))
        {
            Warn(sourceLabel, name, $"end는 restore|commit 이어야 한다 ('{dto.end}') — 기본값은 없다");
            return false;
        }

        MotionChannel[] channels = new MotionChannel[dto.channels?.Count ?? 0];

        for (int i = 0; i < channels.Length; i++)
        {
            ChannelDto c = dto.channels[i];

            if (c == null)
            {
                Warn(sourceLabel, name, $"채널 {i}가 비어 있다");
                return false;
            }

            if (!TryParseKind(c.kind, out MotionChannelKind kind))
            {
                Warn(sourceLabel, name, $"채널 {i}: kind는 position|scale|euler 여야 한다 ('{c.kind}')");
                return false;
            }

            channels[i] = new MotionChannel
            {
                Node = c.node,
                Kind = kind,
                X = ToKeys(c.x),
                Y = ToKeys(c.y),
                Z = ToKeys(c.z),
            };
        }

        clip = new MotionClip { Name = dto.name, Rig = dto.rig, Duration = dto.duration, End = end, Channels = channels };
        return true;
    }

    // JsonUtility는 없는 배열을 빈 리스트로 채운다 — 빈 것은 "성분 없음"(null)으로 읽는다.
    private static CurveKey[] ToKeys(List<KeyDto> keys)
    {
        if (keys == null || keys.Count == 0)
            return null;

        CurveKey[] result = new CurveKey[keys.Count];

        for (int i = 0; i < keys.Count; i++)
            result[i] = new CurveKey(keys[i].t, keys[i].v, keys[i].inTangent, keys[i].outTangent);

        return result;
    }

    private static bool TryParseKind(string token, out MotionChannelKind kind)
    {
        switch ((token ?? "").Trim().ToLowerInvariant())
        {
            case "position": kind = MotionChannelKind.Position; return true;
            case "scale": kind = MotionChannelKind.Scale; return true;
            case "euler": kind = MotionChannelKind.Euler; return true;
            default: kind = default; return false;
        }
    }

    private static bool TryParseEnd(string token, out MotionEnd end)
    {
        switch ((token ?? "").Trim().ToLowerInvariant())
        {
            case "restore": end = MotionEnd.Restore; return true;
            case "commit": end = MotionEnd.Commit; return true;
            default: end = default; return false;
        }
    }

    private static void Warn(string sourceLabel, string motionName, string why)
        => Debug.LogWarning($"[MotionLibrary] {sourceLabel}: 모션 '{motionName}' 무시 — {why}.");

    // ── DTO (JsonUtility 직렬화 대상 — 필드명이 곧 스키마다) ─────────

    [Serializable]
    private sealed class FileDto
    {
        public string schema = "";
        public List<MotionDto> motions = new();
    }

    [Serializable]
    private sealed class MotionDto
    {
        public string name = "";
        public string rig = "";
        public float duration = 0f;
        public string end = "";
        public List<ChannelDto> channels = new();
    }

    [Serializable]
    private sealed class ChannelDto
    {
        public string node = "";
        public string kind = "";
        public List<KeyDto> x = new();
        public List<KeyDto> y = new();
        public List<KeyDto> z = new();
    }

    [Serializable]
    private sealed class KeyDto
    {
        public float t = 0f;
        public float v = 0f;
        public float inTangent = 0f;
        public float outTangent = 0f;
    }
}
