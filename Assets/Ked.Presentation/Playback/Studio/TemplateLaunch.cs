using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json;

// /1 직접 실행과 /2 고정 작품을 구분한다. 실제 패키지 지문 검증과 작품 ID 발급은 Launcher 소유다.
public sealed class TemplateLaunch
{
    public const string Selection = "ked-player-selection/2";
    public string Intent { get; private set; }
    public string Story { get; private set; }
    public bool Home => Intent == "studioHome" || Distribution;
    public bool Distribution => Intent == "distributionHome";
    private string _template, _project, _target;
    private readonly HashSet<string> _requests = new(StringComparer.Ordinal);

    public string SaveRoot(string userRoot) => Path.Combine(userRoot, "saves", _template, _project, _target);

    // 설치본의 파일 목록을 바꾸지 않는다. 더블클릭으로 여는 견본은 사용자별 복사본을 사용한다.
    public static string SampleCopy(string player, string userRoot, string game, string version)
    {
        string source = Path.GetFullPath(Path.Combine(player, "..", "sample-project"));
        string dest = Path.Combine(userRoot, "samples", game, version);
        if (Directory.Exists(dest)) return dest;
        string stage = dest + "." + Guid.NewGuid().ToString("N");
        void Copy(string from, string to)
        {
            if ((File.GetAttributes(from) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("견본에 링크가 포함되어 있습니다.");
            if (!Directory.Exists(from)) { File.Copy(from, to); return; }
            Directory.CreateDirectory(to);
            foreach (var file in Directory.GetFileSystemEntries(from))
                Copy(file, Path.Combine(to, Path.GetFileName(file)));
        }
        try
        {
            Copy(source, stage);
            Directory.Move(stage, dest);
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, recursive:true); }
        return dest;
    }

    private static bool Id(string s) => Guid.TryParseExact(s, "N", out var id) && id != Guid.Empty && id.ToString("N") == s;

    private static void Require(bool ok)
    {
        if (!ok) throw new InvalidDataException("작품의 게임 선택, 실행 인수 또는 저장 세대가 맞지 않습니다. 원본을 보존한 채 Studio에서 선택 백업과 게임 판을 확인하세요.");
    }

    private static JObject Read(string json) => JObject.Parse(json,
        new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });

    public static bool HasBindingArgs(string[] args) => Array.Exists(args, arg =>
        arg is "--ked-launch" or "--project-id" or "--target-id" or "--template-id" or "--template-version"
            or "--target-story" or "--content-version" or "--save-version");

    public static TemplateLaunch Resolve(string[] args, string folder, string template, string version)
    {
        string selection = Path.Combine(folder, "ked-player.json");
        string required = Path.Combine(folder, "ked-template.required");
        if (!HasBindingArgs(args))
        {
            Require(!File.Exists(required) && (!File.Exists(selection) || (string)Read(File.ReadAllText(selection))["format"] != Selection));
            return null;
        }
        string Arg(string key)
        {
            int i = Array.IndexOf(args, "--" + key);
            Require(i >= 0 && i == Array.LastIndexOf(args, "--" + key) && i + 1 < args.Length &&
                !string.IsNullOrWhiteSpace(args[i+1]) && !args[i+1].StartsWith("--", StringComparison.Ordinal));
            return args[i+1];
        }
        var launch = new TemplateLaunch
        {
            Intent = Arg("ked-launch"), Story = Arg("target-story"), _template = Arg("template-id"),
            _project = Arg("project-id"), _target = Arg("target-id")
        };
        Require(Path.IsPathFullyQualified(Arg("project")) && Path.GetFullPath(Arg("project")) == Path.GetFullPath(folder));
        Require(template == launch._template && Arg("template-version") == version &&
            Arg("content-version") == "1" && Arg("save-version") == "1" &&
            Id(launch._project) && Id(launch._target) && launch._project != launch._target);
        Require(!launch.Story.StartsWith(".", StringComparison.Ordinal) &&
            launch.Story.IndexOfAny(new[] {'/', '\\', ':'}) < 0 && !launch.Story.Any(char.IsControl) &&
            Directory.Exists(Path.Combine(folder, "game", "story", launch.Story)));
        var info = Read(File.ReadAllText(Path.Combine(folder,"ked-project.json")));
        Require((string)info["format"] == "ked-project/1" && info["player"]?.Type == JTokenType.String && (string)info["player"] == "0.6");
        if (!launch.Distribution)
        {
            Require(File.Exists(selection) && (!File.Exists(required) || File.ReadAllText(required).Trim() == Selection));
            Require(new FileInfo(selection).Length <= 4096);
            var b = Read(File.ReadAllText(selection));
            Require(b.Count == 9 && (string)b["format"] == Selection &&
                (string)b["templateId"] == template && (string)b["version"] == version &&
                b["projectId"]?.Type == JTokenType.String && (string)b["projectId"] == launch._project &&
                b["targetId"]?.Type == JTokenType.String && (string)b["targetId"] == launch._target &&
                b["story"]?.Type == JTokenType.String && (string)b["story"] == launch.Story &&
                b["contentVersion"]?.Type == JTokenType.Integer && (int)b["contentVersion"] == 1 &&
                b["saveVersion"]?.Type == JTokenType.Integer && (int)b["saveVersion"] == 1 &&
                b["fingerprint"]?.Type == JTokenType.String && Regex.IsMatch((string)b["fingerprint"], @"\A[0-9a-f]{64}\z"));
        }
        else Require(!File.Exists(selection) && !File.Exists(required));
        return launch;
    }

    // 지원하지 않는 요청이 이야기 시작이나 새 회차 쓰기로 떨어지지 않도록 실행 직전에 확인한다.
    public bool AcceptStart(string[] args)
    {
        var allowed = new HashSet<string>(StringComparer.Ordinal);
        switch (Intent)
        {
            case "studioHome": case "distributionHome": break;
            case "seek": case "previewLine":
                allowed.Add("--preview-line");
                if (Intent == "seek") allowed.Add("--at-us");
                break;
            case "stand":
                allowed.Add("--stand");
                if (args.Contains("--beside")) allowed.Add("--beside");
                if (args.Contains("--background")) allowed.Add("--background");
                break;
            default: return false;
        }
        foreach (string key in new[] {"--story","--line","--stand","--background","--beside","--at-us","--trace-line","--preview-line"})
        {
            int i = Array.IndexOf(args, key);
            if (allowed.Contains(key) != (i >= 0)) return false;
            if (i >= 0 && (i != Array.LastIndexOf(args,key) || i+1 >= args.Length || string.IsNullOrWhiteSpace(args[i+1])
                || args[i+1].StartsWith("--", StringComparison.Ordinal) ||
                (key == "--preview-line" && !Line(args[i+1])))) return false;
        }
        return PlayerRequestFile.TryReadTimeArgument(args, out _);
    }

    private static bool Line(string line) => line != null && line.StartsWith("line:", StringComparison.Ordinal)
        && line.Length > 5 && line.Length <= 512 && !line.Any(char.IsControl);

    public bool First(string request) => !Distribution && Id(request) && _requests.Add(request);

    public bool Accept(PlayerRequestFile request)
    {
        if (Distribution || request.Trace || request.Story != null || request.Line != null) return false;
        switch (request.KedLaunch)
        {
            case "seek": case "previewLine":
                if (!Line(request.PreviewLine) || request.AtUs.HasValue != (request.KedLaunch == "seek")) return false;
                break;
            case "stand": if (request.Stand == null) return false; break;
            default: return false;
        }
        Intent = request.KedLaunch;
        return true;
    }
}
