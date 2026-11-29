using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;
using Yarn.Markup;
using Yarn.Unity;

/// <summary>
/// Yarn이 내준 줄 → 구운 줄(EpisodeLine). Yarn의 길에서 CustomLinePresenter가 줄마다 부른다.
/// 글의 자리 표지 [beat=…/]는 Yarn의 마크업에서, 줄의 명령은 Yarn이 모아 둔 &lt;&lt;at&gt;&gt; · &lt;&lt;gap&gt;&gt;에서 읽어
/// 앵커를 짓는다 — 굽기 · 접힘 · 툴과 같은 함수(LineBeatSchedule.BuildAnchors)다.
/// 4단계에서 Yarn의 실행기와 함께 걷는다(docs/PLAN_runtime-owns-script.md).
/// </summary>
public static class YarnLineReader
{
    public static EpisodeLine Read(LocalizedLine line, YarnPlaybackDriver playbackDriver)
    {
        MarkupParseResult text = line.TextWithoutCharacterName;

        List<BeatMarker> markers = new();
        List<string> problems = new();

        CollectMarkers(text, markers);

        List<LineAnchor> anchors = LineBeatSchedule.BuildAnchors(
            markers,
            playbackDriver.TakeCollectedAt(),
            playbackDriver.TakeCollectedGaps(),
            problems);

        // 번역문이 표지를 빠뜨렸거나(AR9) 짝이 맞지 않는다(AR7) — 명령은 사라지지 않게 줄 끝에 남았다.
        foreach (string problem in problems)
            Debug.LogWarning($"[줄의 자리] {problem}");

        return new EpisodeLine
        {
            Id = line.TextID,
            HasAuthoredId = true,
            Speaker = line.CharacterName ?? string.Empty,
            Body = text.Text ?? string.Empty,
            Text = line.Text.Text ?? string.Empty,
            Tags = TagsOf(line.Metadata),
            Anchors = anchors,
            Source = line.TextID,
        };
    }

    // Yarn의 꼬리표 — #line:은 줄 ID라 뺀다(구운 줄의 Tags와 같은 규칙).
    private static IReadOnlyList<string> TagsOf(string[] metadata)
    {
        if (metadata == null || metadata.Length == 0)
            return Array.Empty<string>();

        List<string> tags = new(metadata.Length);

        foreach (string tag in metadata)
        {
            if (!tag.StartsWith("line:", StringComparison.Ordinal))
                tags.Add(tag);
        }

        return tags;
    }

    // 글 순서의 자리 표지 [beat=a/]. Yarn이 마커를 글 순서로 준다. 자리는 화자 이름을 뺀 글의 것이다 — 자리 0이 첫 글자 앞이다.
    private static void CollectMarkers(MarkupParseResult text, List<BeatMarker> markers)
    {
        List<MarkupAttribute> attributes = text.Attributes;

        if (attributes == null)
            return;

        for (int i = 0; i < attributes.Count; i++)
        {
            MarkupAttribute attribute = attributes[i];

            if (attribute.Name != LineBeatSchedule.MarkerName)
                continue;

            if (TryReadName(attribute, out string beat))
                markers.Add(new BeatMarker(beat, attribute.Position));
            else
                Debug.LogWarning("[줄의 자리] [beat=이름/]에 이름이 없다 — 무시한다.");
        }
    }

    // 따옴표 없는 이름은 Yarn이 숫자 · 참거짓으로 읽기도 한다 — 글로 돌려 받는다(표지 이름 12 · a).
    private static bool TryReadName(MarkupAttribute attribute, out string name)
    {
        name = null;

        if (attribute.Properties == null || !attribute.Properties.TryGetValue(LineBeatSchedule.MarkerName, out MarkupValue value))
            return false;

        name = value.Type == MarkupValueType.String ? value.StringValue : value.ToString();
        return !string.IsNullOrWhiteSpace(name);
    }
}
