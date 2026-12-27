using Ked.AssetKeys;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;

// Only pass application arguments (without argv[0] or Unity engine options).
public sealed class TemplateLaunch
{
    public string Intent { get; private set; }
    public string ProjectId { get; private set; }
    public string Root { get; private set; }
    public ScriptIndex Script { get; private set; }
    public string PreviewLine { get; private set; }
    public long? AtUs { get; private set; }
    public StandRequest Stand { get; private set; }
    private byte[] _manifest;
    public bool Home => Intent == "studioHome" || Distribution;
    public bool Distribution => Intent == "distributionHome";
    public string StudioFolder => Distribution ? null : Path.Combine(Root, ".ked");
    private string _template, _saveVersion;
    private HashSet<string> _features;
    private readonly HashSet<string> _requests = new(StringComparer.Ordinal);
    private TemplateLaunch() { }

    public bool Supports(string feature) => _features.Contains(feature);

    // Preview callers must use transient state, including achievements and gallery.
    public string SaveRoot(string userRoot) => !Home ? null : Path.Combine(userRoot, "saves",
        Distribution ? "release" : "studio", ProjectId, _template, _saveVersion);

    internal static bool Id(string s) => Guid.TryParseExact(s, "N", out var id) &&
        id != Guid.Empty && id.ToString("N") == s;

    internal static bool Valid(string intent, string line, long? at, StandRequest stand)
    {
        if (stand != null)
        {
            bool Figure(StandFigure f)
            {
                if (f == null) return false;
                AssetKey.Parse(AssetKind.Portrait, $"{f.Character}/{f.Outfit ?? "a"}/{f.Expression ?? "01"}");
                return true;
            }
            try
            {
                if (stand.Background != null) AssetKey.Parse(AssetKind.Background, stand.Background);
                return intent == "stand" && line == null && at == null && Figure(stand.Figure) &&
                    (stand.Beside == null || Figure(stand.Beside));
            }
            catch (FormatException) { return false; }
        }
        if (intent is "studioHome" or "distributionHome" or "previewStart") return line == null && at == null;
        return line != null && Regex.IsMatch(line, @"\Aline:[\w-]+\z") &&
            (intent == "previewLine" && !at.HasValue || intent == "seek" && at >= 0);
    }

    private static TemplateLaunch Parse(string[] args)
    {
        var options = new Dictionary<string,string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 >= args.Length || args[i] is not ("--project" or "--ked-launch" or "--preview-line"
                or "--at-us" or "--stand" or "--beside" or "--background") || options.ContainsKey(args[i]) ||
                string.IsNullOrWhiteSpace(args[i+1]) || args[i+1].StartsWith("--", StringComparison.Ordinal))
                throw new InvalidDataException("잘못된 실행 인수: " + args[i]);
            options.Add(args[i], args[i+1]);
        }
        string Get(string key) => options.TryGetValue(key, out var value) ? value : null;
        string folder = Get("--project");
        string actor = Get("--stand"), beside = Get("--beside"), bg = Get("--background");
        StandRequest stand = actor == null && beside == null && bg == null ? null : new StandRequest {
            Figure = new StandFigure { Character = actor }, Background = bg,
            Beside = beside == null ? null : new StandFigure { Character = beside }
        };
        if (folder == null || !Path.IsPathFullyQualified(folder) ||
            !PlayerRequestFile.TryReadTimeArgument(args, out var at) ||
            !Valid(Get("--ked-launch"), Get("--preview-line"), at, stand))
            throw new InvalidDataException("실행 의도와 인수가 맞지 않습니다.");
        return new TemplateLaunch {
            Root = Path.GetFullPath(folder), Intent = Get("--ked-launch"),
            PreviewLine = Get("--preview-line"), AtUs = at, Stand = stand
        };
    }

    // Environment.GetCommandLineArgs includes the executable and the packaging probe's Unity options.
    public static string[] ApplicationArguments(string[] processArgs)
    {
        var args = new List<string>();
        var engine = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 1; i < processArgs.Length; i++)
        {
            string key = processArgs[i];
            if (key is not ("-logFile" or "-screen-fullscreen" or "-screen-width" or "-screen-height"))
            {
                args.Add(key);
                continue;
            }
            if (!engine.Add(key) || ++i >= processArgs.Length || string.IsNullOrWhiteSpace(processArgs[i]) ||
                processArgs[i].StartsWith("--", StringComparison.Ordinal))
                throw new InvalidDataException(key);
        }
        return args.ToArray();
    }

    public static TemplateLaunch Resolve(string[] args, string template, string version,
        IEnumerable<string> features, int contentVersion = 1, int saveVersion = 1)
    {
        var launch = Parse(args);
        string root = launch.Root;
        launch._template = template;
        launch._features = new HashSet<string>(features, StringComparer.Ordinal);
        launch._saveVersion = saveVersion.ToString(CultureInfo.InvariantCulture);
        launch._manifest = File.ReadAllBytes(ScriptIndex.Child(root, "ked-project.json"));
        var info = ScriptIndex.Parse(new UTF8Encoding(false,true).GetString(launch._manifest)) as JObject;
        if (info == null) throw new InvalidDataException("ked-project.json");
        ScriptIndex.Text(info,"name");
        if (info.Count != (launch.Distribution ? 5 : 4) ||
            !JToken.DeepEquals(info["distribution"], launch.Distribution ? new JValue(true) : null) ||
            !JToken.DeepEquals(info["format"], new JValue("ked-project/2")) ||
            !Id(ScriptIndex.Text(info,"projectId")) ||
            info["template"] is not JObject t || t.Count != 5 || !launch.Supports(launch.Intent) ||
            !launch.Supports("studioHome") || !launch.Supports("distributionHome") ||
            ScriptIndex.Text(t,"id") != template || !ScriptIndex.SafeId(template) ||
            ScriptIndex.Text(t,"version") != version || !Regex.IsMatch(version, @"\A[0-9]+\.[0-9]+\.[0-9]+\z") ||
            !Regex.IsMatch(ScriptIndex.Text(t,"fingerprint"), @"\A[0-9a-f]{64}\z") ||
            contentVersion < 1 || saveVersion < 1 ||
            !JToken.DeepEquals(t["contentVersion"], new JValue(contentVersion)) ||
            !JToken.DeepEquals(t["saveVersion"], new JValue(saveVersion)))
            throw new InvalidDataException("ked-project.json: 작품, 템플릿 버전 또는 실행 기능이 맞지 않습니다.");
        launch.ProjectId = (string)info["projectId"];
        launch.Script = ScriptIndex.Load(root, launch.Supports("schedule"));
        if (launch.PreviewLine != null && !launch.Script.HasLine(launch.PreviewLine))
            throw new InvalidDataException("없는 대사: " + launch.PreviewLine);
        if (!launch.Distribution)
        {
            ScriptIndex.Child(launch.StudioFolder, "player.lock");
            ScriptIndex.Child(launch.StudioFolder, "player-request.json");
        }
        return launch;
    }

    internal bool Current()
    {
        try { return _manifest.SequenceEqual(File.ReadAllBytes(ScriptIndex.Child(Root,"ked-project.json"))); }
        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException)
        { return false; }
    }

    internal bool First(string request) => !Distribution && Id(request) && Current() && _requests.Add(request);

    public bool Accept(PlayerRequestFile request)
    {
        if (Distribution || request == null || request.KedLaunch is "studioHome" or "distributionHome" ||
            !Supports(request.KedLaunch) || !Valid(request.KedLaunch, request.PreviewLine, request.AtUs, request.Stand) ||
            request.PreviewLine != null && !Script.HasLine(request.PreviewLine) || !First(request.StudioRequest))
            return false;
        Intent = request.KedLaunch;
        PreviewLine = request.PreviewLine;
        AtUs = request.AtUs;
        Stand = request.Stand;
        return true;
    }
}
