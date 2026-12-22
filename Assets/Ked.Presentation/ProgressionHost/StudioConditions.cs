using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using Ked.Progression;
using Newtonsoft.Json.Linq;

public static class StudioConditions
{
    // Director에는 조건 ID가 없다. 같은 의미의 조건은 같은 키를 사용한다.
    public static JObject Evaluate(ChapterDefinition chapter, ChapterState state, ScriptCatalog scripts)
    {
        var result = new JObject();
        var visited = new HashSet<string>(StringComparer.Ordinal);
        void Visit(string entry)
        {
            if (scripts == null || !visited.Add(entry) || !scripts.TryGetEpisode(entry, out var episode) || !episode.IsBaked) return;
            if (episode.Condition != null)
                result["yarn/" + episode.Name] = episode.Condition.IsMet(state.GetStat);
            foreach (var step in episode.Steps)
                if (step.Kind == EpisodeStepKind.Detour) Visit(step.DetourTarget);
        }
        void Add(string kind, IReadOnlyList<ProgressionCondition> group)
        {
            foreach (var condition in group)
                result[FormattableString.Invariant($"{kind}/{condition.Key}/{condition.Op}/{condition.Value}")] =
                    ConditionEvaluator.IsMet(condition, state);
        }
        foreach (var node in chapter.Nodes)
        {
            Visit(node.DialogueEntryId);
            foreach (var option in node.NextOptions)
            {
                Add("visible", option.VisibleConditions);
                Add("unlock", option.Conditions);
            }
        }
        return result;
    }
}
