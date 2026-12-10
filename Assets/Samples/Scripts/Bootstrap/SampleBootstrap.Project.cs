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
public partial class SampleBootstrap
{
    private const string ProjectTag = "[프로젝트]";

    private const string ProjectArgument = "--project";
    private const string GameFolderName = "game";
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
    private List<ChapterSource> ReadProjectChapters()
    {
        List<ChapterSource> chapters = new();

        foreach (string path in FindGameFiles(ProgressionFileSuffix))
        {
            string json = ReadGameFile(path);

            if (json != null)
                chapters.Add(new ChapterSource(GameFileLabel(path), json));
        }

        return chapters;
    }

    // 대본 — game 아래의 *.yarn 모두.
    private List<DialogueScriptAsset> ReadProjectScripts()
    {
        List<DialogueScriptAsset> scripts = new();

        foreach (string path in FindGameFiles(ScriptFileSuffix))
        {
            DialogueScriptAsset script = ReadProjectScript(path);

            if (script != null)
                scripts.Add(script);
        }

        return scripts;
    }

    // 대본 파일 하나를 대본 에셋으로 — 임포터가 Assets 안의 .yarn에 하는 일과 같다(DialogueScriptAsset.FromSource).
    // 굽지 못한 에피소드 · 원문 경고는 콘솔에 적는다. 읽지 못했으면 null.
    private DialogueScriptAsset ReadProjectScript(string path)
    {
        string source = ReadGameFile(path);

        if (source == null)
            return null;

        string file = GameFileLabel(path);
        List<string> notes = new();
        DialogueScriptAsset script;

        try
        {
            script = DialogueScriptAsset.FromSource(file, source, notes);
        }
        catch (Exception error)
        {
            Debug.LogError($"{ScriptTag} {file} — 굽다 예외: {error}");
            return null;
        }

        foreach (string note in notes)
            Debug.LogWarning($"{ScriptTag} {note}");

        script.name = Path.GetFileNameWithoutExtension(path);
        return script;
    }

    // 모션 — game/motions.json(어휘 몸짓)에 game 아래의 *.motions.json을 자리 순으로 더한다.
    // 같은 이름이 두 파일에 있으면 MotionLibrary.With가 소리 내고 앞의 것을 둔다.
    // 파일이 하나도 없으면 0개로 돈다(모션을 안 쓰는 프로젝트). 돌려주는 값은 TryLoadMotions와 같다 — 다 읽었는가.
    private bool TryReadProjectMotions(out MotionLibrary motions)
    {
        motions = MotionLibrary.Empty;

        List<string> paths = new();
        string first = Path.Combine(_gameFolder, MotionLibrary.BundleFileName);

        if (File.Exists(first))
            paths.Add(first);

        paths.AddRange(FindGameFiles(MoreMotionsFileSuffix));

        bool allRead = true;

        foreach (string path in paths)
        {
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

        string path = Path.Combine(_gameFolder, EmojiLibrary.BundleFileName);

        if (!File.Exists(path))
            return true;

        string json = ReadGameFile(path);

        if (json == null)
            return false;

        return TryParseEmojis(json, GameFileLabel(path), out emojis);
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

    // 파일의 글. 읽지 못하면(툴이 쓰는 도중 · 권한) 까닭을 남기고 null.
    private string ReadGameFile(string path)
    {
        try
        {
            return File.ReadAllText(path);
        }
        catch (Exception error)
        {
            Debug.LogError($"{ProjectTag} {GameFileLabel(path)}을 읽지 못했다 — {error.Message}");
            return null;
        }
    }

    // game 폴더 아래의 자리('/'로 잇는다 — story/realtest/a.yarn). 콘솔과 줄의 파일:행에 쓴다.
    private string GameFileLabel(string path)
        => path.Substring(_gameFolder.Length).TrimStart('\\', '/').Replace('\\', '/');

    #endregion
}
