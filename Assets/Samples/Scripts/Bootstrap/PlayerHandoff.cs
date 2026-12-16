using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

/// <summary>
/// 넘겨받기 — 폰 · 태블릿의 편집 앱(KED 모바일)이 작품과 요청을 플레이어에게 넘기는 길(docs/PLAN_player.md §5.6).
///
/// PC에서는 툴과 플레이어가 같은 프로젝트 폴더를 보고 요청은 <c>player-request.json</c>으로 간다(§5.3).
/// 폰에서는 앱이 서로의 폴더를 보지 못한다. 그래서 편집 앱이 플레이어가 읽는 것(<c>ked-project.json</c> · <c>game/</c> · <c>assets/</c>)을
/// 한 덩이로 묶어 주소를 넘기고, 요청은 같은 Intent에 싣는다.
///
/// <code>
/// 요청(ked.request)  { "v":1, "project":"sample-project", "revision":3, "story":"dune_bazaar",
///                      "previewLine":"line:db01_024", "atUs":400000, "pack":"0f3c…" }
/// 답(ked.reply)      { "v":1, "type":"applied", "revision":3, "line":"line:db01_024", "atUs":400000, "partial":false }
/// </code>
///
///   line · previewLine · atUs의 뜻은 요청 파일(<see cref="PlayerRequestFile"/>)과 같다.
///   story는 그 줄이 든 이야기를 알릴 뿐이다 — 넘겨받기에서는 story만으로 재생을 시작하지 않는다(이어하기 저장을 덮지 않는다).
///   답의 revision · line · atUs는 받은 것을 그대로 돌려준다 — 편집 앱은 셋이 보낸 것과 같을 때만 반영된 것으로 친다.
///
/// 이 파일은 유니티도 Android도 모른다 — tests/PlayerRuntime이 본다. Android와 닿는 곳은 SampleBootstrap.Handoff.cs다.
/// </summary>
public sealed class PlayerHandoff
{
    public const int Version = 1;
    public const string Action = "app.ked.player.action.OPEN";
    public const string MimeType = "application/zip";
    public const string RequestExtra = "ked.request";
    public const string ReplyExtra = "ked.reply";

    /// <summary>넘겨받은 작품을 푸는 자리 — 플레이어의 저장 뿌리 아래.</summary>
    public const string ProjectsFolderName = "projects";

    /// <summary>풀어 둔 묶음의 지문을 적는 파일 — 작품 폴더 바로 아래.</summary>
    public const string PackMarkName = "handoff-pack.txt";

    /// <summary>마지막으로 넘겨받은 작품의 폴더 이름을 적는 파일 — 푸는 자리 바로 아래.</summary>
    public const string LastProjectFileName = "last.txt";

    private const string ManifestName = "ked-project.json";
    private static readonly string[] PackedFolders = { "game", "assets" };

    public int V;
    public string Project;
    public int Revision;

    /// <summary>묶음의 지문. 편집 앱의 옛 판은 싣지 않는다 — 그때는 null이고 늘 다시 푼다.</summary>
    public string Pack;

    /// <summary>따를 요청. 줄을 받지 않았으면(작품만 넘기고 연다) null.</summary>
    public PlayerRequestFile Request;

    /// <summary>답에 돌려줄 줄 — 받은 글 그대로다.</summary>
    public string Line;

    public long? AtUs;

    /// <summary>작품을 풀 폴더의 이름. 글자 · 숫자 · <c>-</c> · <c>_</c>만 남긴다 — 경로를 벗어나지 못한다.</summary>
    public string FolderName => SafeName(Project);

    /// <summary>ked.request의 글을 읽는다. 읽지 못했으면 false와 까닭.</summary>
    public static bool TryRead(string json, out PlayerHandoff handoff, out string problem)
    {
        handoff = null;
        problem = null;

        JObject root;

        try
        {
            root = JToken.Parse(json ?? "") as JObject;
        }
        catch (JsonException error)
        {
            problem = $"요청이 JSON이 아니다. ({error.Message})";
            return false;
        }

        if (root == null)
        {
            problem = "요청이 비어 있다.";
            return false;
        }

        int version = root.Value<int?>("v") ?? Version;

        if (version != Version)
        {
            problem = $"요청의 판(v{version})을 이 플레이어(v{Version})는 모른다 — 플레이어와 편집 앱의 판을 맞춘다.";
            handoff = new PlayerHandoff { V = Version, Revision = root.Value<int?>("revision") ?? 0 };
            return false;
        }

        string project = (root.Value<string>("project") ?? "").Trim();

        if (SafeName(project).Length == 0)
        {
            problem = "요청에 project(작품의 이름)가 없다.";
            return false;
        }

        // story는 그 줄이 든 이야기를 알릴 뿐이다. 요청 파일의 규칙(previewLine은 story와 함께 쓰지 않는다 · story만 오면 첫 챕터를 새로 튼다)에
        // 걸리지 않게 빼고 읽는다 — 넘겨받기는 story만으로 재생을 시작하지 않는다.
        JObject playback = new JObject();

        foreach (string name in new[] { "line", "previewLine", "atUs" })
        {
            if (root.TryGetValue(name, out JToken value) && value.Type != JTokenType.Null)
                playback[name] = value;
        }

        PlayerRequestFile request = null;

        if (playback.Count > 0 && !PlayerRequestFile.TryRead(playback.ToString(Formatting.None), out request, out problem))
        {
            handoff = new PlayerHandoff { V = Version, Project = project, Revision = root.Value<int?>("revision") ?? 0 };
            return false;
        }

        handoff = new PlayerHandoff
        {
            V = Version,
            Project = project,
            Revision = root.Value<int?>("revision") ?? 0,
            Pack = Clean(root.Value<string>("pack")),
            Request = request,
            Line = root.Value<string>("previewLine") ?? root.Value<string>("line"),
            AtUs = request?.AtUs,
        };
        return true;
    }

    private static string Clean(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    public static string SafeName(string project)
    {
        if (string.IsNullOrEmpty(project))
            return "";

        var name = new System.Text.StringBuilder(project.Length);

        foreach (char c in project)
        {
            if (char.IsLetterOrDigit(c) || c == '-' || c == '_')
                name.Append(c);
        }

        return name.ToString();
    }

    // ── 답 ───────────────────────────────────────────────────────────────

    /// <summary>반영했다는 답. 그 줄을 찾지 못해 작품만 받았으면 <paramref name="partial"/>.</summary>
    public string Applied(bool partial = false, string note = null) => Reply("applied", partial, note);

    /// <summary>못 했다는 답과 까닭.</summary>
    public string Failed(string error) => Reply("error", false, error ?? "까닭을 알 수 없다");

    private string Reply(string type, bool partial, string error)
    {
        JObject reply = new JObject
        {
            ["v"] = Version,
            ["type"] = type,
            ["revision"] = Revision,
        };

        if (Line != null)
            reply["line"] = Line;

        if (AtUs.HasValue)
            reply["atUs"] = AtUs.Value;

        reply["partial"] = partial;

        if (!string.IsNullOrEmpty(error))
            reply["error"] = error;

        return reply.ToString(Formatting.None);
    }

    /// <summary>요청을 읽지도 못했을 때의 답 — 번호만 알면 번호를 돌려준다.</summary>
    public static string FailedWithoutRequest(PlayerHandoff partlyRead, string error)
        => (partlyRead ?? new PlayerHandoff { V = Version }).Failed(error);

    // ── 묶음 풀기 ────────────────────────────────────────────────────────

    public readonly struct SyncResult
    {
        public readonly bool Skipped;
        public readonly int Written;
        public readonly int Kept;
        public readonly int Removed;

        public SyncResult(bool skipped, int written, int kept, int removed)
        {
            Skipped = skipped;
            Written = written;
            Kept = kept;
            Removed = removed;
        }

        public override string ToString() => Skipped
            ? "묶음이 앞의 것과 같다 — 풀지 않았다"
            : $"쓴 파일 {Written} · 그대로 둔 파일 {Kept} · 지운 파일 {Removed}";
    }

    /// <summary>
    /// 묶음을 작품 폴더에 맞춘다. 내용이 같은 파일은 건드리지 않는다 — 플레이어의 살피기는 고친 시각으로 바뀐 파일을 가리므로,
    /// 바뀐 파일만 다시 읽게 된다. 묶음에 없는 <c>game/</c> · <c>assets/</c>의 파일은 지운다(지운 줄의 대본 · 뺀 그림).
    /// 그 밖의 것(세이브가 아닌 기록 · 잠금 · 요청 파일)은 건드리지 않는다.
    /// 지문이 앞에 푼 것과 같으면 열어 보지도 않는다.
    /// </summary>
    /// <exception cref="InvalidDataException">묶음이 zip이 아니거나, 폴더 밖을 가리키는 이름이 들어 있다.</exception>
    public static SyncResult Sync(string zipPath, string projectFolder, string pack)
    {
        string mark = Path.Combine(projectFolder, PackMarkName);

        if (IsUnpacked(projectFolder, pack))
            return new SyncResult(true, 0, 0, 0);

        Directory.CreateDirectory(projectFolder);

        // 풀다 멈추면 지문이 옛것으로 남지 않게 먼저 지운다 — 다음에는 처음부터 다시 맞춘다.
        if (File.Exists(mark))
            File.Delete(mark);

        string root = Path.GetFullPath(projectFolder);
        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        int written = 0, kept = 0, removed = 0;

        using (FileStream file = File.OpenRead(zipPath))
        using (ZipArchive zip = new ZipArchive(file, ZipArchiveMode.Read))
        {
            foreach (ZipArchiveEntry entry in zip.Entries)
            {
                string name = entry.FullName.Replace('\\', '/');

                if (name.Length == 0 || name.EndsWith("/", StringComparison.Ordinal))
                    continue;

                if (!IsPacked(name))
                    continue;

                string target = Path.GetFullPath(Path.Combine(root, name.Replace('/', Path.DirectorySeparatorChar)));

                if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                    throw new InvalidDataException($"묶음에 작품 폴더 밖을 가리키는 이름이 있다 — '{entry.FullName}'");

                seen.Add(target);

                byte[] bytes;

                using (Stream stream = entry.Open())
                using (MemoryStream memory = new MemoryStream(entry.Length > 0 && entry.Length < int.MaxValue ? (int)entry.Length : 0))
                {
                    stream.CopyTo(memory);
                    bytes = memory.ToArray();
                }

                if (SameContent(target, bytes))
                {
                    kept++;
                    continue;
                }

                Directory.CreateDirectory(Path.GetDirectoryName(target));
                File.WriteAllBytes(target, bytes);
                written++;
            }
        }

        foreach (string folder in PackedFolders)
        {
            string path = Path.Combine(root, folder);

            if (!Directory.Exists(path))
                continue;

            foreach (string existing in Directory.GetFiles(path, "*", SearchOption.AllDirectories))
            {
                if (seen.Contains(Path.GetFullPath(existing)))
                    continue;

                File.Delete(existing);
                removed++;
            }
        }

        if (pack != null)
            File.WriteAllText(mark, pack);

        return new SyncResult(false, written, kept, removed);
    }

    /// <summary>그 지문의 묶음이 이미 풀려 있는가 — 그렇다면 묶음을 받아 올 것도 없다.</summary>
    public static bool IsUnpacked(string projectFolder, string pack)
    {
        string mark = Path.Combine(projectFolder, PackMarkName);

        return pack != null && File.Exists(mark) && File.ReadAllText(mark).Trim() == pack
            && Directory.Exists(Path.Combine(projectFolder, PackedFolders[0]));
    }

    private static bool IsPacked(string name)
    {
        if (name == ManifestName)
            return true;

        foreach (string folder in PackedFolders)
        {
            if (name.StartsWith(folder + "/", StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private static bool SameContent(string path, byte[] bytes)
    {
        FileInfo info = new FileInfo(path);

        if (!info.Exists || info.Length != bytes.Length)
            return false;

        byte[] existing = File.ReadAllBytes(path);

        for (int i = 0; i < bytes.Length; i++)
        {
            if (existing[i] != bytes[i])
                return false;
        }

        return true;
    }
}
