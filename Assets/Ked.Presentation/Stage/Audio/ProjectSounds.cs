using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 프로젝트의 소리 — <c>&lt;프로젝트&gt;/assets/audio/</c>의 WAV를 읽어 AudioClip으로 내준다(docs/PLAN_player.md §5 · §7.7 · P5).
/// 그림(ProjectPictures)과 같은 꼴이다.
///
///   자리       assets/&lt;키&gt;.wav — 키는 대본에 적는 그대로(audio/&lt;이름&gt; — 확장자 없음 · 하위 폴더도 키의 일부).
///              대소문자를 가리지 않는다. WAV만 읽는다(WavReader — 기다리지 않고 바로 푼다). 훑는 곳은 assets/audio/ 아래뿐이다.
///   부르는 곳   bgm · sfx · voice 커맨드(AudioCommandFactory)와 백로그의 다시 듣기(LineVoiceController.Replay) — Resolve 하나로.
///
///   읽고 놓기   켤 때(UseFolder) 이름만 훑는다. 소리는 처음 쓰일 때 읽고, 이야기를 닫을 때(ReleaseAll) 놓는다.
///   다시 읽기   0.5초마다 Rescan — 이름 · 크기 · 고친 시각만 본다. 한 박자 동안 그대로인 변화만 받는다.
///              바뀐 파일은 그것 하나만 다시 읽는다. 옛 소리는 지금 흐르고 있을 수 있어 이야기를 닫을 때까지 쥐고 있는다 —
///              흐르는 배경 음악은 다음에 부를 때부터 새 소리다(지금 줄을 다시 돌면 그 줄의 커맨드가 새 소리를 받는다).
///   없는 소리   화면과 player.log에 알리고 null — 부르는 쪽이 소리 없이 넘어간다. 키마다 한 번만 알린다.
///              assets/audio/ 폴더가 아예 없으면 소리마다 알리지 않고 한 줄로 알린다.
///
/// 플레이어 안(Resources)에서 소리를 읽는 길은 없다(D14와 같은 까닭) — 에디터의 재생도 이 길 하나다.
/// 플레이어가 하나의 프로젝트만 트니 상태는 정적 칸에 둔다(켤 때 SampleBootstrap이 자리를 알려 준다).
/// </summary>
public static class ProjectSounds
{
    /// <summary>소리가 드는 곳 — assets/ 바로 아래. 키의 첫 마디이기도 하다(audio/&lt;이름&gt;).</summary>
    public const string AudioFolder = "audio";

    public const string SoundExtension = ".wav";

    private const string Tag = "[소리]";

    // 파일 하나의 표식 — 크기와 고친 시각이 같으면 같은 파일로 본다.
    private readonly struct FileStamp : IEquatable<FileStamp>
    {
        public readonly long Size;
        public readonly DateTime WriteTime;

        public FileStamp(long size, DateTime writeTime)
        {
            Size = size;
            WriteTime = writeTime;
        }

        public bool Equals(FileStamp other) => Size == other.Size && WriteTime == other.WriteTime;
    }

    // assets/의 절대 경로. null이면 프로젝트를 읽지 않는다 — 소리를 하나도 내주지 않는다.
    private static string _assetsFolder;

    // assets/audio/ 아래의 WAV — assets/에서 본 상대 경로('/'로 잇고 소문자 · audio/…wav) → 표식.
    private static readonly Dictionary<string, FileStamp> _files = new(StringComparer.Ordinal);

    // 상대 경로(소문자) → 원래 글자의 상대 경로.
    private static readonly Dictionary<string, string> _originalNames = new(StringComparer.Ordinal);

    // 읽어 쥐고 있는 소리 — 상대 경로(소문자) → 소리.
    private static readonly Dictionary<string, AudioClip> _loaded = new(StringComparer.Ordinal);

    // 바뀌었으나 아직 받지 않은 것 — 한 박자 동안 그대로면 받는다.
    private static readonly Dictionary<string, FileStamp?> _pending = new(StringComparer.Ordinal);

    // 이미 알린 것 — 같은 없는 소리를 줄마다 다시 알리지 않는다.
    private static readonly HashSet<string> _reported = new(StringComparer.Ordinal);

    // 바꿔 넣거나 지워진 옛 소리 — 아직 흐르고 있을 수 있어 이야기를 닫을 때(ReleaseAll) 치운다.
    private static readonly List<AudioClip> _retired = new();

    private static bool _reportedNoFolder;

    /// <summary>assets/audio/ 아래의 WAV — assets/에서 본 상대 경로('/'로 잇고 소문자). 이름만이다(소리는 읽지 않았다).</summary>
    public static IEnumerable<string> Files => _files.Keys;

    #region 켜기와 끄기

    /// <summary>
    /// 프로젝트의 assets/ 폴더를 정하고 소리의 이름을 훑는다 — 켤 때 한 번(SampleBootstrap.TryResolveProjectFolder).
    /// 폴더가 없어도 탈이 없다 — 소리가 없는 것이다(처음 부를 때 한 줄로 알린다).
    /// </summary>
    public static void UseFolder(string assetsFolder)
    {
        Close();

        _assetsFolder = assetsFolder;

        foreach (KeyValuePair<string, FileStamp> file in ScanFiles())
            _files[file.Key] = file.Value;
    }

    /// <summary>소리를 모두 놓고 폴더를 잊는다 — 플레이어를 닫을 때 · 에디터의 재생을 멈출 때.</summary>
    public static void Close()
    {
        ReleaseAll();

        _assetsFolder = null;
        _files.Clear();
        _originalNames.Clear();
        _pending.Clear();
        _reported.Clear();
        _reportedNoFolder = false;
    }

    /// <summary>
    /// 읽어 쥐고 있는 소리를 모두 놓는다 — 이야기를 닫을 때(타이틀로 갈 때). 폴더의 목록은 그대로 둔다.
    /// 아직 흐르는 소리는 멈춘다(그 소리가 없어진다) — 이야기를 닫은 뒤에 부른다.
    /// </summary>
    public static void ReleaseAll()
    {
        foreach (AudioClip clip in _loaded.Values)
            DestroyObject(clip);

        foreach (AudioClip clip in _retired)
            DestroyObject(clip);

        _loaded.Clear();
        _retired.Clear();
    }

    #endregion

    #region 소리 내주기

    /// <summary>
    /// 키로 소리를 연다 — assets/&lt;key&gt;.wav(키는 대본에 적는 그대로 — audio/&lt;이름&gt;). 없으면 알리고 null(부르는 쪽이 소리 없이 넘어간다).
    /// </summary>
    public static AudioClip Resolve(string key)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            Debug.LogWarning($"{Tag} 소리의 키가 비었다 — 소리 없이 넘어간다.");
            return null;
        }

        string original = key.Trim().Replace('\\', '/') + SoundExtension;
        string relative = original.ToLowerInvariant();

        if (_loaded.TryGetValue(relative, out AudioClip loaded))
            return loaded;

        if (!IsInsideAssets(relative))
        {
            ReportOnce(relative, $"{Tag} 키 '{key}'는 assets/ 밖을 가리킨다 — 읽지 않는다.");
            return null;
        }

        if (_assetsFolder == null)
        {
            // 프로젝트를 읽지 않는 것은 에디터의 재생에서 씬의 칸을 비웠을 때(와 시험)뿐이다 — 경고로 한 번만 알린다.
            ReportNoFolderOnce("프로젝트 폴더를 읽지 않아 소리를 낼 수 없다 — 씬의 Project Folder를 채운다.", asError: false);
            return null;
        }

        if (!_files.ContainsKey(relative))
        {
            if (!Directory.Exists(AudioFolderPath))
                ReportNoFolderOnce($"프로젝트에 {ProjectPictures.AssetsFolderName}/{AudioFolder}/ 폴더가 없다 — 플레이어 0.3부터 소리는 프로젝트의 {ProjectPictures.AssetsFolderName}/{AudioFolder}/에서 읽는다. ({AudioFolderPath})", asError: true);
            else if (!relative.StartsWith(AudioFolder + "/", StringComparison.Ordinal))
                ReportOnce(relative, $"{Tag} 소리가 없다 — 키 '{key}'는 {AudioFolder}/로 시작해야 한다(소리는 {ProjectPictures.AssetsFolderName}/{AudioFolder}/ 아래에 둔다). 소리 없이 넘어간다.");
            else
                ReportOnce(relative, $"{Tag} 소리가 없다 — {ProjectPictures.AssetsFolderName}/{original}. 소리 없이 넘어간다(WAV만 읽는다).");

            return null;
        }

        loaded = ReadSound(relative);

        if (loaded == null)
            return null;

        _loaded[relative] = loaded;
        return loaded;
    }

    // 파일을 읽어 소리를 짓는다. 읽지 못하면 알리고 null.
    private static AudioClip ReadSound(string relative)
    {
        string name = OriginalName(relative);
        byte[] bytes;

        try
        {
            bytes = File.ReadAllBytes(FullPathOf(relative));
        }
        catch (Exception error)
        {
            ReportOnce(relative, $"{Tag} 소리를 읽지 못했다 — {ProjectPictures.AssetsFolderName}/{name} ({error.Message})");
            return null;
        }

        if (!WavReader.TryRead(bytes, out WavReader.Wav wav, out string problem))
        {
            ReportOnce(relative, $"{Tag} WAV로 읽을 수 없다 — {ProjectPictures.AssetsFolderName}/{name} ({problem})");
            return null;
        }

        AudioClip clip = AudioClip.Create(name, wav.Frames, wav.Channels, wav.SampleRate, stream: false);
        clip.SetData(wav.Samples, 0);
        return clip;
    }

    #endregion

    #region 다시 읽기

    /// <summary>
    /// 폴더를 다시 훑는다 — 0.5초마다(SampleBootstrap.WatchProjectFolder). 받은 변화가 있으면 true(지금 줄을 다시 돈다).
    ///   이름 · 크기 · 고친 시각만 본다. 바뀐 것은 한 박자 동안 그대로일 때 받는다(저장하는 중인 파일을 읽지 않는다).
    ///   읽어 쥔 소리가 바뀌었으면 그것 하나만 다시 읽는다 — 읽지 못하면 전의 소리를 둔 채 알린다.
    /// </summary>
    public static bool Rescan()
    {
        if (_assetsFolder == null)
            return false;

        Dictionary<string, FileStamp> now = ScanFiles();

        HashSet<string> paths = new(_files.Keys, StringComparer.Ordinal);
        paths.UnionWith(now.Keys);

        bool changed = false;

        foreach (string relative in paths)
        {
            bool had = _files.TryGetValue(relative, out FileStamp before);
            bool has = now.TryGetValue(relative, out FileStamp stamp);

            if (had == has && (!has || before.Equals(stamp)))
            {
                _pending.Remove(relative);
                continue;
            }

            FileStamp? seen = has ? stamp : null;

            // 처음 본 변화 — 다음 박자에도 그대로인지 본다.
            if (!_pending.TryGetValue(relative, out FileStamp? last) || !Nullable.Equals(last, seen))
            {
                _pending[relative] = seen;
                continue;
            }

            _pending.Remove(relative);
            changed = true;
            _reported.Remove(relative);

            if (!has)
            {
                _files.Remove(relative);

                if (_loaded.TryGetValue(relative, out AudioClip gone))
                {
                    _loaded.Remove(relative);
                    _retired.Add(gone);
                }

                continue;
            }

            _files[relative] = stamp;

            if (had && _loaded.TryGetValue(relative, out AudioClip old))
            {
                AudioClip fresh = ReadSound(relative);

                // 읽지 못했으면 전의 소리를 둔다(까닭은 ReadSound가 알렸다).
                if (fresh == null)
                    continue;

                _loaded[relative] = fresh;
                _retired.Add(old);
            }
        }

        if (changed)
            Debug.Log($"{Tag} {ProjectPictures.AssetsFolderName}/{AudioFolder}/의 소리가 바뀌었다 — 다시 읽는다.");

        return changed;
    }

    #endregion

    #region 파일

    private static string AudioFolderPath => Path.Combine(_assetsFolder, AudioFolder);

    // assets/audio/ 아래의 WAV 모두 — assets/에서 본 상대 경로(소문자) → 표식. 폴더가 없으면 비어 있다.
    private static Dictionary<string, FileStamp> ScanFiles()
    {
        Dictionary<string, FileStamp> found = new(StringComparer.Ordinal);

        if (_assetsFolder == null || !Directory.Exists(AudioFolderPath))
            return found;

        string[] paths;

        try
        {
            paths = Directory.GetFiles(AudioFolderPath, "*" + SoundExtension, SearchOption.AllDirectories);
        }
        catch (Exception error)
        {
            Debug.LogWarning($"{Tag} {ProjectPictures.AssetsFolderName}/{AudioFolder}/를 훑지 못했다 — {error.Message}");
            return found;
        }

        foreach (string path in paths)
        {
            // 운영체제의 패턴은 느슨하게 잡을 때가 있다 — 끝을 한 번 더 본다.
            if (!path.EndsWith(SoundExtension, StringComparison.OrdinalIgnoreCase))
                continue;

            string original = path.Substring(_assetsFolder.Length).TrimStart('\\', '/').Replace('\\', '/');
            string relative = original.ToLowerInvariant();

            try
            {
                FileInfo info = new(path);
                found[relative] = new FileStamp(info.Length, info.LastWriteTimeUtc);
                _originalNames[relative] = original;
            }
            catch (Exception)
            {
                // 그 사이에 지워졌다 — 다음 박자에 다시 본다.
            }
        }

        return found;
    }

    // 키가 assets/ 안에 머무는가 — '..'로 밖을 가리키거나 드라이브 · 뿌리로 시작하면 받지 않는다.
    private static bool IsInsideAssets(string relative)
    {
        if (relative.StartsWith("/", StringComparison.Ordinal) || relative.Contains(":"))
            return false;

        foreach (string part in relative.Split('/'))
        {
            if (part == "..")
                return false;
        }

        return true;
    }

    private static string FullPathOf(string relative)
        => Path.Combine(_assetsFolder, OriginalName(relative).Replace('/', Path.DirectorySeparatorChar));

    private static string OriginalName(string relative)
        => _originalNames.TryGetValue(relative, out string original) ? original : relative;

    #endregion

    #region 알리기 · 놓기

    // 없는 소리는 오류로 알린다 — 화면의 알림(오류만 띄운다)과 player.log에 함께 남는다. 키마다 한 번.
    private static void ReportOnce(string relative, string message)
    {
        if (_reported.Add(relative))
            Debug.LogError(message);
    }

    private static void ReportNoFolderOnce(string message, bool asError)
    {
        if (_reportedNoFolder)
            return;

        _reportedNoFolder = true;

        if (asError)
            Debug.LogError($"{Tag} {message}");
        else
            Debug.LogWarning($"{Tag} {message}");
    }

    // 에디트 모드(EditMode 시험)에서는 Object.Destroy가 동작하지 않고 오류만 남긴다 — 그때는 바로 지운다.
    private static void DestroyObject(UnityEngine.Object target)
    {
        if (target == null)
            return;

        if (Application.isPlaying)
            UnityEngine.Object.Destroy(target);
        else
            UnityEngine.Object.DestroyImmediate(target);
    }

    #endregion
}
