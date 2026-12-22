using System;
using System.Collections.Generic;
using Ked.Presentation.Core;
using UnityEngine;

/// <summary>
/// 대본 목록 — 대본 에셋(파일 = 장면) 여럿. 에피소드는 이름으로, 줄은 ID로 찾는다(docs/PLAN_runtime-owns-script.md 4단계).
///
///   파일은 처음 필요할 때 굽고 쥔다 — 장면 하나를 열면 그 파일 하나를 굽는다. 편수 · 줄 수가 늘어도 한 번에 굽는 양은 장면 하나다.
///   어느 파일을 구울지는 에셋이 든 이름 · 줄 ID 목록으로 안다 — 굽지 않고 찾는다.
///   파일이 바뀌면(재생 중 다시 굽기) 그 파일의 것만 다시 굽는다(Replace). 굽지 못한 것이 있으면 옛 표를 지킨다.
///   파일이 생기거나 없어지면 목록을 처음부터 다시 세운다(Reset).
///
/// 원문은 에셋에서 꺼내 쥔다 — 재생 중에 에셋을 다시 들여 옛 에셋 객체가 사라져도 표는 남는다.
/// 이름이 겹치면 만들 때 알린다(앞의 것이 이긴다). 파일을 넘는 줄 ID의 겹침은 모두 굽는 단추가 본다(CheckAll).
/// </summary>
public sealed class ScriptCatalog : IScriptLineLookup
{
    private const string Tag = "[대본]";

    private sealed class Entry
    {
        public string File;
        public string Source;
        public string[] EpisodeNames;
        public string[] LineIds;

        // 구운 것 — 처음 필요할 때. 없으면 null.
        public ScriptBook Book;
    }

    private readonly List<Entry> _entries = new();
    private readonly Dictionary<string, Entry> _byFile = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Entry> _byEpisode = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Entry> _byLine = new(StringComparer.Ordinal);

    public ScriptCatalog(IEnumerable<DialogueScriptAsset> assets)
    {
        Reset(assets);
    }

    /// <summary>
    /// 목록을 처음부터 다시 세운다 — 대본 파일이 생기거나 없어졌을 때 쓴다(플레이어의 다시 훑기 — docs/PLAN_player.md §5.2).
    /// 구워 둔 표는 모두 버린다 — 처음 필요할 때 다시 굽는다. 파일 하나의 내용만 바뀌었으면 Replace를 쓴다.
    /// </summary>
    public void Reset(IEnumerable<DialogueScriptAsset> assets)
    {
        _entries.Clear();
        _byFile.Clear();
        _byEpisode.Clear();
        _byLine.Clear();

        if (assets == null)
            return;

        foreach (DialogueScriptAsset asset in assets)
        {
            if (asset == null)
                continue;

            Entry entry = ToEntry(asset);

            if (_byFile.ContainsKey(entry.File))
            {
                Debug.LogError($"{Tag} 같은 자리의 대본이 목록에 둘 있다 — '{entry.File}'. 뒤의 것은 싣지 않는다.");
                continue;
            }

            _entries.Add(entry);
            _byFile.Add(entry.File, entry);
            Index(entry);
        }
    }

    public IEnumerable<string> LineIds => _byLine.Keys;
    public int FileCount => _entries.Count;
    public int EpisodeCount => _byEpisode.Count;

    /// <summary>에피소드를 찾는다 — 그 파일을 아직 굽지 않았으면 지금 굽는다.</summary>
    public bool TryGetEpisode(string name, out EpisodeScript episode)
    {
        episode = null;

        if (name == null || !_byEpisode.TryGetValue(name, out Entry entry))
            return false;

        return Baked(entry).TryGetEpisode(name, out episode);
    }

    /// <summary>줄 ID로 줄을 찾는다 — 그 파일을 아직 굽지 않았으면 지금 굽는다.</summary>
    public bool TryFindLine(string lineId, out EpisodeLine line)
    {
        line = null;

        if (string.IsNullOrEmpty(lineId) || !_byLine.TryGetValue(lineId, out Entry entry))
            return false;

        return Baked(entry).TryFindLine(lineId, out _, out line);
    }

    /// <summary>줄 ID로 그 줄이 든 에피소드를 찾는다 — 그 파일을 아직 굽지 않았으면 지금 굽는다. 줄로 가기가 쓴다.</summary>
    public bool TryFindEpisodeOfLine(string lineId, out EpisodeScript episode)
    {
        episode = null;

        if (string.IsNullOrEmpty(lineId) || !_byLine.TryGetValue(lineId, out Entry entry))
            return false;

        return Baked(entry).TryFindLine(lineId, out episode, out _);
    }

    /// <summary>
    /// 파일 하나를 새 에셋으로 바꾼다 — 재생 중 다시 굽기. 바로 굽는다.
    /// 굽지 못한 에피소드 · 파일의 문제가 있으면 옛 표를 지키고 false(까닭은 problems에). 목록에 없던 파일이면 더한다.
    /// </summary>
    public bool Replace(DialogueScriptAsset asset, List<string> problems)
    {
        if (asset == null)
            return false;

        Entry next = ToEntry(asset);
        List<string> found = new();
        next.Book = Bake(next, found);

        if (found.Count > 0)
        {
            problems?.AddRange(found);
            return false;
        }

        if (_byFile.TryGetValue(next.File, out Entry old))
        {
            Unindex(old);
            _entries[_entries.IndexOf(old)] = next;
            _byFile[next.File] = next;
        }
        else
        {
            _entries.Add(next);
            _byFile.Add(next.File, next);
        }

        Index(next);
        return true;
    }

    /// <summary>
    /// 모두 굽고 본다 — 빌드용 목록을 굽는 단추가 부른다. 굽지 못한 에피소드 · 파일의 문제 · 파일을 넘는 줄 ID의 겹침을
    /// 콘솔에 적고 돌려준다. 문제가 없으면 빈 목록.
    /// </summary>
    public List<string> CheckAll()
    {
        List<string> problems = new();

        foreach (Entry entry in _entries)
            Baked(entry, problems);

        Dictionary<string, string> fileOfLine = new(StringComparer.Ordinal);

        foreach (Entry entry in _entries)
        {
            foreach (string id in entry.LineIds)
            {
                if (fileOfLine.TryGetValue(id, out string first))
                {
                    if (first != entry.File)
                    {
                        string problem = $"줄 ID '{id}'가 파일을 넘어 겹친다 — {first}와 {entry.File}. 되감기 · 저장이 ID로 줄을 찾는다.";
                        problems.Add(problem);
                        Debug.LogWarning($"{Tag} {problem}");
                    }

                    continue;
                }

                fileOfLine.Add(id, entry.File);
            }
        }

        return problems;
    }

    private static Entry ToEntry(DialogueScriptAsset asset) => new()
    {
        File = string.IsNullOrEmpty(asset.File) ? asset.name : asset.File,
        Source = asset.Source ?? string.Empty,
        EpisodeNames = ToArray(asset.EpisodeNames),
        LineIds = ToArray(asset.LineIds),
    };

    private static string[] ToArray(IReadOnlyList<string> list)
    {
        if (list == null)
            return Array.Empty<string>();

        string[] array = new string[list.Count];

        for (int i = 0; i < array.Length; i++)
            array[i] = list[i];

        return array;
    }

    // 이름 · 줄 ID → 파일. 다른 파일과 이름이 겹치면 앞의 것이 이긴다 — 알린다.
    private void Index(Entry entry)
    {
        foreach (string name in entry.EpisodeNames)
        {
            if (string.IsNullOrEmpty(name))
                continue;

            if (_byEpisode.TryGetValue(name, out Entry other) && other != entry)
            {
                Debug.LogError($"{Tag} 에피소드 이름 '{name}'이 겹친다 — {other.File}와 {entry.File}. 뒤의 것은 부르지 않는다.");
                continue;
            }

            _byEpisode[name] = entry;
        }

        foreach (string id in entry.LineIds)
        {
            if (!string.IsNullOrEmpty(id) && !_byLine.ContainsKey(id))
                _byLine.Add(id, entry);
        }
    }

    private void Unindex(Entry entry)
    {
        foreach (string name in entry.EpisodeNames)
        {
            if (name != null && _byEpisode.TryGetValue(name, out Entry owner) && owner == entry)
                _byEpisode.Remove(name);
        }

        foreach (string id in entry.LineIds)
        {
            if (id != null && _byLine.TryGetValue(id, out Entry owner) && owner == entry)
                _byLine.Remove(id);
        }
    }

    private ScriptBook Baked(Entry entry, List<string> problems = null)
    {
        if (entry.Book != null)
            return entry.Book;

        List<string> found = new();
        entry.Book = Bake(entry, found);

        foreach (string problem in found)
        {
            problems?.Add(problem);
            Debug.LogWarning($"{Tag} {problem}");
        }

        return entry.Book;
    }

    // 파일 하나를 굽는다. 굽지 못한 에피소드 · 파일의 문제를 problems에. 들름은 목록 전체의 이름으로 본다(다른 파일로 들러도 된다).
    private ScriptBook Bake(Entry entry, List<string> problems)
    {
        ScriptBook book = new();
        List<string> warnings = new();

        try
        {
            book.Add(EpisodeScriptReader.Read(entry.Source, entry.File, warnings));
        }
        catch (Exception ex)
        {
            problems.Add($"{entry.File} — 굽다 예외: {ex.Message}");
            return book;
        }

        problems.AddRange(book.Problems);

        foreach (EpisodeScript episode in book.Episodes)
        {
            foreach (EpisodeStep step in episode.Steps)
            {
                if (step.Kind == EpisodeStepKind.Detour && !book.TryGetEpisode(step.DetourTarget, out _) && !_byEpisode.ContainsKey(step.DetourTarget))
                    episode.Refusals.Add($"{step.Source} <<detour {step.DetourTarget}>> — 그런 에피소드가 없다.");
            }

            if (!episode.IsBaked)
                problems.Add($"굽지 못한 에피소드 '{episode.Name}' ({episode.File}):\n  " + string.Join("\n  ", episode.Refusals));
        }

        return book;
    }
}
