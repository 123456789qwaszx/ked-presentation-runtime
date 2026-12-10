using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

// 프로젝트 폴더를 읽는 길 — 대본 · 진행 · 모션 · 이모지를 유니티 에셋이 아니라 디스크의 폴더에서 읽는다
// (docs/PLAN_player.md §4 · §5 · §7의 P1).
//
//   폴더는 시작할 때 한 번 정한다(TryResolveProjectFolder — Awake의 첫 일):
//     명령줄의 --project <폴더>가 있으면 그것, 없으면 씬의 칸(Project Folder).
//     둘 다 비면 지금의 길이다(Assets/Dialogue · 구워 둔 목록) — 이 파일의 읽는 함수는 아무도 부르지 않는다.
//   에디터의 재생과 빌드한 플레이어가 이 길 하나를 함께 쓴다 — 그래서 이 파일에는 에디터 전용 코드(UnityEditor)가 없다.
//
//   읽는 자리는 <프로젝트>/game 이다. 하위 폴더까지, 자리 순으로 읽는다:
//     *.progression.json   챕터(진행 JSON)                              → CollectStoryChapters
//     *.yarn               대본 — 파일 하나 = 장면 하나                  → CollectDialogueScripts
//     motions.json         어휘 몸짓(game 바로 아래의 것 하나)            → TryLoadMotions
//     *.motions.json       더 읽을 모션(이야기마다의 샷 모션) — 모두 더한다
//     emojis.json          이모지(game 바로 아래의 것 하나)               → TryLoadEmojis
//
//   읽은 글이 가는 곳은 지금의 길과 같다 — ProgressionContentLoader · ScriptCatalog · MotionLibrary · EmojiLibrary.
//   오른쪽의 함수 넷이 맨 위에서 ReadsProjectFolder를 보고 이 파일로 갈린다.
//
//   다시 읽기(아래 "다시 읽기" 구역): 읽은 모션 · 이모지 · 대본 파일의 고친 시각을 0.5초마다 보고, 바뀐 것만 다시 읽어 넘긴다.
//   살피기의 박자와 지금 줄 다시 틀기는 지금의 길과 함께 쓴다(WatchAuthorAssets — SampleBootstrap.Presentation.cs).
public partial class SampleBootstrap
{
    private const string ProjectTag = "[프로젝트]";

    private const string ProjectArgument = "--project";
    private const string GameFolderName = "game";
    private const string StoryFolderName = "story";
    private const string ScriptFileSuffix = ".yarn";
    private const string MoreMotionsFileSuffix = ".motions.json";

    // <프로젝트>/game 의 절대 경로. null이면 프로젝트 폴더를 읽지 않는다(지금의 길).
    private string _gameFolder;

    private bool ReadsProjectFolder => _gameFolder != null;

    #region 폴더 정하기

    /// <summary>
    /// 프로젝트 폴더를 정한다. 명령줄이 씬의 칸을 이긴다 — 켜는 쪽(런처 · 툴)이 그때 고른 것이다.
    /// 폴더를 받지 않았으면 true(지금의 길). 받았는데 읽을 수 없으면 false — 견본으로 넘어가지 않는다
    /// (자기 것을 보고 있다고 믿게 하지 않는다).
    /// </summary>
    private bool TryResolveProjectFolder()
    {
        string given = ReadCommandLineArgument(ProjectArgument);

        if (string.IsNullOrEmpty(given))
            given = (projectFolder ?? "").Trim();

        if (given.Length == 0)
            return true;

        string project;

        try
        {
            project = ToAbsolutePath(given);
        }
        catch (Exception error)
        {
            Debug.LogError($"{ProjectTag} 프로젝트 폴더 '{given}'은 경로로 읽을 수 없다 — 세우지 않는다. ({error.Message})");
            return false;
        }

        string game = Path.Combine(project, GameFolderName);

        if (!Directory.Exists(game))
        {
            Debug.LogError(
                $"{ProjectTag} 프로젝트 폴더 '{project}'에 {GameFolderName} 폴더가 없다 — 세우지 않는다. " +
                $"명령줄의 {ProjectArgument}나 SampleBootstrap의 Project Folder를 고친다.");
            return false;
        }

        _gameFolder = game;

        // 기록 파일은 프로젝트 폴더 바로 아래에 둔다 — 이 뒤의 로그가 모두 거기에도 적힌다(PlayerNotices).
        _notices.RecordTo(Path.Combine(project, PlayerNotices.RecordFileName));

        // 켤 때 이미 있던 요청 파일은 따르지 않는다(SampleBootstrap.Request.cs).
        IgnoreRequestFileAsOfNow();

        Debug.Log($"{ProjectTag} 프로젝트 폴더를 읽는다 — {project}");
        return true;
    }

    // 명령줄에서 "이름 값" 꼴의 인자를 찾아 값을 돌려준다(--project C:\작품). 없으면 null.
    // 에디터의 재생에서는 유니티 에디터를 켠 명령줄을 본다 — 거기에 이 이름은 없다.
    private static string ReadCommandLineArgument(string name)
    {
        string[] arguments = Environment.GetCommandLineArgs();

        for (int i = 0; i < arguments.Length - 1; i++)
        {
            if (arguments[i] == name)
                return arguments[i + 1].Trim();
        }

        return null;
    }

    // 상대 경로는 Application.dataPath의 부모에서 잰다 —
    // 에디터에서는 유니티 프로젝트의 뿌리(Assets의 부모), 빌드에서는 실행 파일이 있는 폴더(<이름>_Data의 부모)다.
    private static string ToAbsolutePath(string path)
    {
        if (Path.IsPathRooted(path))
            return Path.GetFullPath(path);

        string root = Path.GetDirectoryName(Application.dataPath);
        return Path.GetFullPath(Path.Combine(root, path));
    }

    // 저장은 프로젝트마다 다른 폴더에 둔다 — 프로젝트끼리도, 견본의 저장(saves-story)과도 섞이지 않는다.
    //   <저장 뿌리>/saves-project/<폴더 이름>-<경로에서 만든 여덟 글자>
    // 폴더 이름만으로는 다른 자리의 같은 이름 폴더와 겹치므로, 경로 전체에서 만든 값을 붙인다.
    // 폴더를 옮기거나 이름을 바꾸면 다른 프로젝트로 본다 — 저장이 따라오지 않는다.
    private string ProjectSaveRoot()
    {
        string project = Path.GetDirectoryName(_gameFolder);
        string name = Path.GetFileName(project);

        // Windows의 경로는 대소문자를 가리지 않는다 — 같은 폴더를 다르게 적어도 같은 값이 나오게 한다.
        string pathKey = Hash128.Compute(project.ToLowerInvariant()).ToString().Substring(0, 8);

        return Path.Combine(Application.persistentDataPath, "saves-project", $"{name}-{pathKey}");
    }

    #endregion

    #region 읽기

    // 챕터 — game 아래의 *.progression.json 모두. 이름은 game 아래의 자리다.
    // 챕터마다 어느 이야기 폴더(game/story/<이야기>)의 것인지 적어 둔다 — 요청의 story가 그 이야기의 첫 챕터를 찾는다.
    private List<ChapterSource> ReadProjectChapters()
    {
        List<ChapterSource> chapters = new();

        _storyOfChapterId.Clear();

        foreach (string path in FindGameFiles(ProgressionFileSuffix))
        {
            string json = ReadGameFile(path);

            if (json == null)
                continue;

            string label = GameFileLabel(path);
            chapters.Add(new ChapterSource(label, json));

            string story = StoryOf(label);
            string chapterId = ReadChapterId(json);

            if (story != null && !string.IsNullOrEmpty(chapterId))
                _storyOfChapterId[chapterId] = story;
        }

        return chapters;
    }

    // 챕터 ID → 이야기 폴더의 이름.
    private readonly Dictionary<string, string> _storyOfChapterId = new(StringComparer.Ordinal);

    // game 아래의 자리에서 이야기 폴더의 이름을 뗀다 — story/<이야기>/… 이면 <이야기>, 그 밖의 자리면 null.
    private static string StoryOf(string label)
    {
        string[] parts = label.Split('/');

        return parts.Length >= 3 && string.Equals(parts[0], StoryFolderName, StringComparison.OrdinalIgnoreCase)
            ? parts[1]
            : null;
    }

    // 진행 JSON에서 ChapterId만 읽는다. 못 읽으면 null — 까닭은 챕터를 싣는 쪽(ProgressionContentLoader)이 알린다.
    [Serializable]
    private sealed class ChapterIdOnly
    {
        public string ChapterId;
    }

    private static string ReadChapterId(string json)
    {
        try
        {
            return JsonUtility.FromJson<ChapterIdOnly>(json)?.ChapterId;
        }
        catch (Exception)
        {
            return null;
        }
    }

    // 대본 — game 아래의 *.yarn 모두. 찾은 자리는 적어 둔다 — 다시 읽기가 그 파일들을 살핀다.
    private List<DialogueScriptAsset> ReadProjectScripts()
    {
        List<DialogueScriptAsset> scripts = new();

        _projectScriptPaths = FindGameFiles(ScriptFileSuffix);

        foreach (string path in _projectScriptPaths)
        {
            DialogueScriptAsset script = ReadProjectScript(path);

            if (script != null)
                scripts.Add(script);
        }

        return scripts;
    }

    // 대본 파일 하나를 대본 에셋으로 — 임포터가 Assets 안의 .yarn에 하는 일과 같다(DialogueScriptAsset.FromSource).
    // 굽지 못한 에피소드는 오류로(화면의 알림에도 뜬다 — 그 에피소드는 재생되지 않는다), 알아 둘 것은 경고로 적는다. 읽지 못했으면 null.
    private DialogueScriptAsset ReadProjectScript(string path)
    {
        string source = ReadGameFile(path);

        if (source == null)
            return null;

        string file = GameFileLabel(path);
        List<string> unbaked = new();
        List<string> notes = new();
        DialogueScriptAsset script;

        try
        {
            script = DialogueScriptAsset.FromSource(file, source, unbaked, notes);
        }
        catch (Exception error)
        {
            Debug.LogError($"{ScriptTag} {file} — 굽다 예외: {error}");
            return null;
        }

        foreach (string problem in unbaked)
            Debug.LogError($"{ScriptTag} {problem}");

        foreach (string note in notes)
            Debug.LogWarning($"{ScriptTag} {note}");

        script.name = Path.GetFileNameWithoutExtension(path);
        return script;
    }

    // 모션 — game/motions.json(어휘 몸짓)에 game 아래의 *.motions.json을 자리 순으로 더한다.
    // 같은 이름이 두 파일에 있으면 MotionLibrary.With가 소리 내고 앞의 것을 둔다.
    // 파일이 하나도 없으면 0개로 돈다(모션을 안 쓰는 프로젝트). 돌려주는 값은 TryLoadMotions와 같다 — 다 읽었는가.
    // 읽으려 한 자리는 적어 둔다 — 다시 읽기가 그 파일들을 살핀다. motions.json은 없어도 적는다(나중에 생기면 읽는다).
    private bool TryReadProjectMotions(out MotionLibrary motions)
    {
        motions = MotionLibrary.Empty;

        List<string> paths = new() { Path.Combine(_gameFolder, MotionLibrary.BundleFileName) };
        paths.AddRange(FindGameFiles(MoreMotionsFileSuffix));

        _projectMotionPaths = paths;

        bool allRead = true;

        foreach (string path in paths)
        {
            if (!File.Exists(path))
                continue;

            string label = GameFileLabel(path);
            string json = ReadGameFile(path);

            if (json == null || !TryParseMotions(json, label, out MotionLibrary parsed))
            {
                allRead = false;
                continue;
            }

            motions = motions.With(parsed, label);
        }

        return allRead;
    }

    // 이모지 — game/emojis.json 하나. 없으면 0개로 돈다. 돌려주는 값은 TryLoadEmojis와 같다 — 다 읽었는가.
    private bool TryReadProjectEmojis(out EmojiLibrary emojis)
    {
        emojis = EmojiLibrary.Empty;

        string path = ProjectEmojisPath();

        if (!File.Exists(path))
            return true;

        string json = ReadGameFile(path);

        if (json == null)
            return false;

        return TryParseEmojis(json, GameFileLabel(path), out emojis);
    }

    private string ProjectEmojisPath() => Path.Combine(_gameFolder, EmojiLibrary.BundleFileName);

    #endregion

    #region 다시 읽기

    // 다시 읽기가 살피는 파일 — 마지막으로 읽은 때에 찾은 자리.
    private List<string> _projectMotionPaths = new();
    private List<string> _projectScriptPaths = new();

    // 파일의 자리 → 마지막으로 읽은 때의 고친 시각. 읽을 때마다 적는다(ReadGameFile).
    private readonly Dictionary<string, DateTime> _gameFileWriteTimes = new(StringComparer.Ordinal);

    /// <summary>
    /// 읽은 뒤로 바뀐 모션 · 이모지 · 대본 파일을 다시 읽어 넘긴다 — 살피기(WatchAuthorAssets)가 0.5초마다 부른다.
    /// 에디터의 재생과 빌드한 플레이어가 함께 쓴다. 하나라도 넘겼으면 true — 부른 쪽이 지금 줄을 다시 튼다.
    /// 못 읽었거나 굽지 못했으면 옛것을 지킨다(까닭은 콘솔에) — 파일이 다시 바뀌면 다시 읽는다.
    /// 재생 중에 새로 생긴 대본 · *.motions.json과 진행 JSON의 변화는 아직 보지 않는다(docs/PLAN_player.md §7.1의 6번).
    /// </summary>
    private bool ReloadChangedProjectFiles()
    {
        // 파일마다 다 본다 — 하나가 바뀌었다고 나머지의 시각을 건너뛰지 않는다.
        bool motionsChanged = false;

        foreach (string path in _projectMotionPaths)
        {
            if (HasGameFileChanged(path))
                motionsChanged = true;
        }

        bool emojisChanged = HasGameFileChanged(ProjectEmojisPath());

        bool reloaded = false;

        // 모션은 파일 하나가 바뀌어도 모두 다시 읽어 한 목록으로 합친다(시작할 때와 같은 함수 — TryLoadMotions).
        if (motionsChanged && ReloadMotions())
            reloaded = true;

        if (emojisChanged && ReloadEmojis())
            reloaded = true;

        if (ReloadChangedProjectScripts())
            reloaded = true;

        return reloaded;
    }

    // 대본 — 바뀐 파일만 다시 읽어 그 파일만 다시 굽는다. 하나라도 바꿨으면 true.
    private bool ReloadChangedProjectScripts()
    {
        bool replaced = false;

        foreach (string path in _projectScriptPaths)
        {
            if (!HasGameFileChanged(path))
                continue;

            DialogueScriptAsset script = ReadProjectScript(path);

            // 읽지 못한 까닭은 ReadProjectScript가 남겼다 — 옛 표를 그대로 쓴다.
            if (script == null)
                continue;

            if (ReplaceDialogueScript(script))
                replaced = true;

            // 대본 목록은 에셋에서 글을 꺼내 쥔다 — 넘기고 난 에셋은 치운다(저장할 때마다 하나씩 쌓이지 않게).
            Destroy(script);
        }

        return replaced;
    }

    // 파일이 마지막으로 읽은 뒤로 바뀌었는가 — 고친 시각을 견준다. 읽은 적 없는 파일이 생긴 것도 바뀐 것이다. 없는 파일은 false.
    // 바뀐 것을 보면 그 시각을 적는다 — 같은 변화를 두 번 알리지 않는다.
    private bool HasGameFileChanged(string path)
    {
        if (!File.Exists(path))
            return false;

        DateTime writeTime = File.GetLastWriteTimeUtc(path);

        if (_gameFileWriteTimes.TryGetValue(path, out DateTime seen) && seen == writeTime)
            return false;

        _gameFileWriteTimes[path] = writeTime;
        return true;
    }

    #endregion

    #region 파일

    // game 폴더(하위 폴더까지)에서 이름이 suffix로 끝나는 파일의 경로 — 자리 순.
    private List<string> FindGameFiles(string suffix)
    {
        List<string> paths = new();

        foreach (string path in Directory.GetFiles(_gameFolder, "*" + suffix, SearchOption.AllDirectories))
        {
            // 운영체제의 패턴은 느슨하게 잡을 때가 있다(끝에 글자가 더 붙은 이름) — 끝을 한 번 더 본다.
            if (path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                paths.Add(path);
        }

        paths.Sort(StringComparer.Ordinal);
        return paths;
    }

    // 파일의 글. 읽을 때의 고친 시각을 적어 둔다 — 다시 읽기가 그 뒤의 변화를 안다(HasGameFileChanged).
    // 읽지 못하면(툴이 쓰는 도중 · 권한) 까닭을 남기고 null. 그때는 적어 둔 시각을 지운다 — 다음 살피기가 다시 읽어 본다.
    private string ReadGameFile(string path)
    {
        try
        {
            _gameFileWriteTimes[path] = File.GetLastWriteTimeUtc(path);
            return File.ReadAllText(path);
        }
        catch (Exception error)
        {
            _gameFileWriteTimes.Remove(path);
            Debug.LogError($"{ProjectTag} {GameFileLabel(path)}을 읽지 못했다 — {error.Message}");
            return null;
        }
    }

    // game 폴더 아래의 자리('/'로 잇는다 — story/realtest/a.yarn). 콘솔과 줄의 파일:행에 쓴다.
    private string GameFileLabel(string path)
        => path.Substring(_gameFolder.Length).TrimStart('\\', '/').Replace('\\', '/');

    #endregion
}
