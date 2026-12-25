using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Ked.Presentation.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

// Only published data participates in playback. Enumeration detects orphans, never order.
public sealed class ScriptIndex
{
    public string Folder { get; private set; }
    public string StartChapterId { get; private set; }
    public IReadOnlyList<string> Chapters { get; private set; }
    private readonly ScriptBook _book = new();
    public ScriptBook Book => _book;
    public bool HasLine(string line) => _book.TryFindLine(line, out _, out _);
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private ScriptIndex() { }

    internal static string Child(string parent, string name)
    {
        string path = Path.Combine(parent, name);
        foreach (var p in new[] { parent, path })
            if ((Directory.Exists(p) || File.Exists(p)) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("링크 경로: " + p);
        return path;
    }

    internal static JToken Read(string path) => Parse(Utf8.GetString(File.ReadAllBytes(path)));

    internal static JToken Parse(string json)
    {
        using var reader = new JsonTextReader(new StringReader(json))
            { DateParseHandling = DateParseHandling.None };
        var token = JToken.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
        if (reader.Read()) throw new InvalidDataException("JSON 뒤의 추가 데이터");
        return token;
    }

    internal static string Text(JToken obj, string key)
    {
        if (obj is not JObject || obj[key]?.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)obj[key]))
            throw new InvalidDataException("잘못된 필드: " + key);
        return (string)obj[key];
    }

    internal static bool SafeId(string id) => Regex.IsMatch(id, @"\A[A-Za-z0-9_-]+\z") &&
        !Regex.IsMatch(id, @"\A(?:con|prn|aux|nul|com[0-9]|lpt[0-9])\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static ScriptIndex Load(string root, bool schedule)
    {
        string game = Child(root,"game"), folder = Child(game,"script");
        if (Read(Child(folder,"index.json")) is not JObject index || index.Count != 3 ||
            Text(index,"format") != "ked-script/1" || index["chapters"] is not JArray files || files.Count == 0)
            throw new InvalidDataException("game/script/index.json");
        var result = new ScriptIndex { Folder = folder, StartChapterId = Text(index,"startChapterId") };
        var order = new List<string>();
        var graphs = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string path in Directory.GetFiles(folder))
        {
            string name = Path.GetFileName(path);
            Child(folder,name);
            if (!names.Add(name)) throw new InvalidDataException(name);
            if (name.EndsWith(".progression.json", StringComparison.OrdinalIgnoreCase)) graphs.Add(name);
            if (!name.EndsWith(".yarn", StringComparison.Ordinal)) continue;
            result._book.Add(EpisodeScriptReader.Read(File.ReadAllText(path, Utf8), name));
        }
        result._book.CheckDetours();
        if (result._book.Problems.Count > 0) throw new InvalidDataException(string.Join("\n",result._book.Problems));
        foreach (var episode in result._book.Episodes)
            if (!episode.IsBaked) throw new InvalidDataException(string.Join("\n",episode.Refusals));
        var allEpisodes = new HashSet<string>();
        foreach (var item in files)
        {
            string name = item.Type == JTokenType.String ? (string)item : "";
            const string suffix = ".progression.json";
            if (!name.EndsWith(suffix, StringComparison.Ordinal) || !graphs.Remove(name))
                throw new InvalidDataException("목차: " + name);
            string id = name.Substring(0, name.Length - suffix.Length);
            if (!SafeId(id)) throw new InvalidDataException(name);
            var graph = Read(Child(folder,name));
            if (Text(graph,"ChapterId") != id || graph["Nodes"] is not JArray nodes) throw new InvalidDataException(name);
            order.Add(id);
            var episodes = new HashSet<string>();
            foreach (var node in nodes)
            {
                string ep = Text(node,"EpisodeId");
                if (!allEpisodes.Add(ep) || !result._book.TryGetEpisode(Text(node,"DialogueEntryId"), out _))
                    throw new InvalidDataException(name + ": " + ep);
                episodes.Add(ep);
            }
            if (!episodes.Contains(Text(graph,"StartEpisodeId"))) throw new InvalidDataException(name);
            foreach (var node in nodes)
            {
                if (node["NextOptions"] is not JArray edges) throw new InvalidDataException(name);
                foreach (var edge in edges)
                    if (!episodes.Contains(Text(edge,"TargetEpisodeId"))) throw new InvalidDataException(name);
            }
        }
        if (graphs.Count > 0 || !order.Contains(result.StartChapterId))
            throw new InvalidDataException("목차 밖의 챕터: " + (graphs.FirstOrDefault() ?? result.StartChapterId));
        if (schedule)
        {
            if (Read(Child(Child(game,"cycle"),"schedule.json")) is not JArray rows || rows.Count == 0)
                throw new InvalidDataException("schedule.json");
            var ids = new HashSet<string>();
            foreach (var row in rows)
                if (!ids.Add(Text(row,"Id")) || !order.Contains(Text(row,"ChapterId")))
                    throw new InvalidDataException("schedule.json: " + row);
        }
        result.Chapters = order.AsReadOnly();
        return result;
    }
}
