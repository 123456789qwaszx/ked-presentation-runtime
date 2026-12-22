using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using Ked.Progression;

/// <summary>줄이 있는 자리 — 그 줄에 서려면 어느 챕터의 어느 장면을 어떤 길로 열어야 하는가.</summary>
public sealed class LinePlace
{
    public ChapterDefinition Chapter;

    /// <summary>그 줄이 든 장면의 루트 에피소드 — 장면은 여기서부터 연다.</summary>
    public string SceneRootEpisodeId;

    /// <summary>장면 루트에서 그 줄의 에피소드까지의 길(장면 안의 간선). 루트의 줄이면 비어 있다.</summary>
    public List<ScenePathStep> Path;

    /// <summary>
    /// 그 줄에 닿는 길 위의 조건이 붙은 에피소드 — 그 줄의 에피소드와, 거기까지 들르는 에피소드 가운데 조건이 있는 것.
    /// 줄로 가기는 미리 보기라 이것들의 조건을 맞은 것으로 치고 연다(EpisodeScriptRunner.OpenConditions). 없으면 비어 있다.
    /// </summary>
    public List<EpisodeScript> ConditionedEpisodes;
}

/// <summary>
/// 줄 ID로 그 줄이 있는 자리를 찾는다 — 줄로 가기가 쓴다(docs/PLAN_player.md §5.3).
///
///   ① 대본 목록에서 그 줄이 든 에피소드를 찾는다
///   ② 진행에서 그 에피소드를 트는 노드를 찾는다 — 노드의 대본이 바로 그것이거나, 들름(detour)으로 닿는다
///   ③ 그 노드가 든 장면의 루트에서 노드까지, 장면 안의 간선을 따라가는 길을 찾는다
///
/// 재생은 모른다 — 대본 목록과 진행 정의만 읽는다. 같은 에피소드를 트는 노드가 여럿이면 앞의 것(챕터 순 · 노드 순)을 고른다.
/// </summary>
public static class LineLocator
{
    public static bool TryFind(
        ScenarioDefinition scenario,
        ScriptCatalog scripts,
        string lineId,
        out LinePlace place,
        out string why)
    {
        place = null;

        // ① 그 줄이 든 에피소드
        if (!scripts.TryFindEpisodeOfLine(lineId, out EpisodeScript owner))
        {
            why = "대본에 그런 줄이 없다";
            return false;
        }

        if (!owner.IsBaked)
        {
            why = $"그 줄의 에피소드 '{owner.Name}'을 굽지 못했다({owner.File})";
            return false;
        }

        // ② 그 에피소드를 트는 노드
        foreach (ChapterDefinition chapter in scenario.Chapters)
        {
            foreach (EpisodeNode node in chapter.Nodes)
            {
                List<EpisodeScript> conditioned = new();
                HashSet<string> visited = new(StringComparer.Ordinal);

                if (!Reaches(scripts, node.DialogueEntryId, owner.Name, visited, conditioned))
                    continue;

                // ③ 장면 루트에서 그 노드까지
                if (!TryFindScenePath(chapter, node, out string rootEpisodeId, out List<ScenePathStep> path))
                {
                    why = $"챕터 '{chapter.ChapterId}'의 에피소드 '{node.EpisodeId}'에 장면 루트에서 닿는 길이 없다";
                    return false;
                }

                place = new LinePlace
                {
                    Chapter = chapter,
                    SceneRootEpisodeId = rootEpisodeId,
                    Path = path,
                    ConditionedEpisodes = conditioned,
                };

                why = null;
                return true;
            }
        }

        why = $"그 줄의 에피소드 '{owner.Name}'을 트는 챕터가 없다(진행 JSON의 DialogueEntryId · 들름)";
        return false;
    }

    // 복원 전에 조건을 모두 충족해도 도달할 수 없는 반복 번호를 거른다.
    // 동일 대본을 여러 번 들르는 경우를 세되, 순환은 현재 호출 경로에서 끊는다.
    public static int CountPossibleVisits(ScriptCatalog scripts, string entry, string lineId)
    {
        if (!scripts.TryFindEpisodeOfLine(lineId, out var owner) || !owner.IsBaked) return 0;
        var counts = new Dictionary<string, int>(StringComparer.Ordinal);
        int Count(string name)
        {
            if (string.IsNullOrEmpty(name)) return 0;
            if (name == owner.Name) return 1;
            if (counts.TryGetValue(name, out int known)) return known;
            if (!scripts.TryGetEpisode(name, out var episode) || !episode.IsBaked) return 0;
            counts[name] = 0;
            long visits = 0;
            foreach (var step in episode.Steps)
                if (step.Kind == EpisodeStepKind.Detour)
                    visits += Count(step.DetourTarget);
            return counts[name] = (int)Math.Min(int.MaxValue, visits);
        }
        return Count(entry);
    }

    // from 에피소드를 틀면 target 에피소드가 도는가 — 같은 것이거나 들름으로 닿는다.
    // 닿는 길 위의 에피소드 가운데 조건이 붙은 것을 conditioned에 모은다.
    private static bool Reaches(
        ScriptCatalog scripts,
        string from,
        string target,
        HashSet<string> visited,
        List<EpisodeScript> conditioned)
    {
        // 이미 본 에피소드는 다시 보지 않는다 — 들름이 고리를 이뤄도 끝난다.
        if (!visited.Add(from) || !scripts.TryGetEpisode(from, out EpisodeScript episode))
            return false;

        if (from == target)
        {
            if (episode.Condition != null)
                conditioned.Add(episode);

            return true;
        }

        foreach (EpisodeStep step in episode.Steps)
        {
            if (step.Kind != EpisodeStepKind.Detour)
                continue;

            if (Reaches(scripts, step.DetourTarget, target, visited, conditioned))
            {
                if (episode.Condition != null)
                    conditioned.Add(episode);

                return true;
            }
        }

        return false;
    }

    // 그 노드가 든 장면의 루트와, 루트에서 노드까지의 길. 장면에 루트가 여럿이면 닿는 첫 루트를 고른다.
    private static bool TryFindScenePath(
        ChapterDefinition chapter,
        EpisodeNode goal,
        out string rootEpisodeId,
        out List<ScenePathStep> path)
    {
        foreach (EpisodeNode root in chapter.Nodes)
        {
            if (!chapter.IsSceneRoot(root.EpisodeId) || !chapter.IsSameScene(root.EpisodeId, goal.EpisodeId))
                continue;

            if (TryWalk(chapter, root, goal, out path))
            {
                rootEpisodeId = root.EpisodeId;
                return true;
            }
        }

        rootEpisodeId = null;
        path = null;
        return false;
    }

    // 루트에서 goal까지 같은 장면 안의 간선만 따라간다 — 가까운 것부터 넓혀 가므로 찾은 길이 가장 짧다.
    private static bool TryWalk(
        ChapterDefinition chapter,
        EpisodeNode root,
        EpisodeNode goal,
        out List<ScenePathStep> path)
    {
        // 에피소드 → 거기로 들어온 걸음(어디서 · 몇 번째 간선으로). 루트에는 들어온 걸음이 없다.
        Dictionary<string, ScenePathStep> cameBy = new(StringComparer.Ordinal);
        HashSet<string> seen = new(StringComparer.Ordinal) { root.EpisodeId };

        Queue<EpisodeNode> queue = new();
        queue.Enqueue(root);

        while (queue.Count > 0)
        {
            EpisodeNode current = queue.Dequeue();

            if (current.EpisodeId == goal.EpisodeId)
            {
                path = PathTo(goal.EpisodeId, root.EpisodeId, cameBy);
                return true;
            }

            for (int i = 0; i < current.NextOptions.Count; i++)
            {
                string next = current.NextOptions[i].TargetEpisodeId;

                // 장면 밖으로 나가는 간선은 따라가지 않는다.
                if (!chapter.IsSameScene(current.EpisodeId, next) || !seen.Add(next))
                    continue;

                if (!chapter.TryGetNode(next, out EpisodeNode nextNode))
                    continue;

                cameBy[next] = new ScenePathStep(current.EpisodeId, i);
                queue.Enqueue(nextNode);
            }
        }

        path = null;
        return false;
    }

    // 들어온 걸음을 goal에서 루트까지 거슬러 모은 뒤 뒤집는다.
    private static List<ScenePathStep> PathTo(
        string goalEpisodeId,
        string rootEpisodeId,
        Dictionary<string, ScenePathStep> cameBy)
    {
        List<ScenePathStep> path = new();
        string cursor = goalEpisodeId;

        while (cursor != rootEpisodeId)
        {
            ScenePathStep step = cameBy[cursor];
            path.Add(step);
            cursor = step.FromEpisodeId;
        }

        path.Reverse();
        return path;
    }
}
