using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 프로젝트의 그림 — <c>&lt;프로젝트&gt;/assets/</c>의 PNG를 읽어 스프라이트로 내준다(docs/PLAN_player.md §5 · P4).
///
///   자리       assets/&lt;종류&gt;/&lt;키&gt;.png — 종류는 아래 폴더 이름. 키는 종류 아래의 경로(확장자 없음 · 하위 폴더도 키의 일부).
///              대소문자를 가리지 않는다. PNG만 읽는다 — 다른 확장자는 없는 것으로 본다.
///   부르는 곳   배경 · 큰 카드 바탕(SetSpriteCommandCharR · CutInBigCardOpenCommand) · 이모지(SetEmojiCommand) ·
///              컷인 판(CutInOpenCommand · CutInPanelCommand) · 팝업(PopupCommands)은 Resolve로,
///              초상(PortraitResolver)은 파일 목록(Files)과 ResolveFile로.
///
///   읽고 놓기   켤 때(UseFolder) 폴더의 이름만 훑는다. 그림은 처음 쓰일 때 읽고, 이야기를 닫을 때(ReleaseAll) 놓는다.
///              파일에서 읽은 그림은 압축하지 않는다 — 큰 초상은 한 장에 12MB쯤이라 켤 때 모두 읽지 않는다.
///   다시 읽기   0.5초마다 Rescan — 이름 · 크기 · 고친 시각만 본다. 한 박자 동안 그대로인 변화만 받는다(저장하는 중인 파일을
///              읽지 않는다). 바뀐 파일은 그것 하나만 다시 읽고, 새 파일 · 지워진 파일은 목록에 더하고 뺀다.
///   없는 그림   화면과 player.log에 알리고 null — 부르는 쪽이 그림을 끈다. 키마다 한 번만 알린다.
///              assets/ 폴더가 아예 없으면 그림마다 알리지 않고 한 줄로 알린다.
///
/// 플레이어 안(Resources · 구운 DB)에서 그림을 읽는 길은 없다(D14) — 에디터의 재생도 이 길 하나다.
/// 플레이어가 하나의 프로젝트만 트니 상태는 정적 칸에 둔다(켤 때 SampleBootstrap이 자리를 알려 준다).
/// </summary>
public static class ProjectPictures
{
    // 종류마다의 폴더 — assets/ 바로 아래.
    public const string BackgroundsFolder = "backgrounds";
    public const string PortraitsFolder = "portraits";
    public const string EmojisFolder = "emojis";
    public const string CutInPanelsFolder = "cutin-panels";
    public const string PopupsFolder = "popups";

    public const string AssetsFolderName = "assets";
    public const string PictureExtension = ".png";

    // 화면의 그림과 같은 단위 — 100px가 1unit, 축은 가운데(유니티가 들이던 설정과 같다).
    private const float PixelsPerUnit = 100f;

    private const string Tag = "[그림]";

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

    // 읽어 쥐고 있는 그림 하나.
    private sealed class Loaded
    {
        public Sprite Sprite;
        public Texture2D Texture;
    }

    // assets/의 절대 경로. null이면 프로젝트를 읽지 않는다 — 그림을 하나도 내주지 않는다.
    private static string _assetsFolder;

    // assets/ 아래의 PNG 모두 — 상대 경로('/'로 잇고 소문자) → 표식. 켤 때와 Rescan이 채운다.
    private static readonly Dictionary<string, FileStamp> _files = new(StringComparer.Ordinal);

    // 상대 경로(소문자) → 원래 글자의 상대 경로. 파일을 열 때와 키를 보일 때 쓴다.
    private static readonly Dictionary<string, string> _originalNames = new(StringComparer.Ordinal);

    // 읽어 쥐고 있는 그림 — 상대 경로(소문자) → 그림.
    private static readonly Dictionary<string, Loaded> _loaded = new(StringComparer.Ordinal);

    // 바뀌었으나 아직 받지 않은 것 — 상대 경로 → 지난 박자에 본 표식(지워졌으면 null). 한 박자 동안 그대로면 받는다.
    private static readonly Dictionary<string, FileStamp?> _pending = new(StringComparer.Ordinal);

    // 이미 알린 것 — 같은 없는 그림을 줄마다 다시 알리지 않는다.
    private static readonly HashSet<string> _reported = new(StringComparer.Ordinal);

    // 다 쓴 그림 — 바꿔 넣거나 지워진 뒤, 화면이 새 그림을 받을 다음 박자에 치운다(바로 치우면 다시 돌기 전에 그림이 빈다).
    private static readonly List<Loaded> _retired = new();

    private static bool _reportedNoFolder;

    /// <summary>파일이 생기거나 지워질 때마다 1 오른다 — 파일 목록으로 표를 짓는 쪽(PortraitResolver)이 다시 지을 때를 안다.</summary>
    public static int Revision { get; private set; }

    /// <summary>assets/ 아래의 PNG — 상대 경로('/'로 잇고 소문자). 이름만이다(그림은 읽지 않았다).</summary>
    public static IEnumerable<string> Files => _files.Keys;

    #region 켜기와 끄기

    /// <summary>
    /// 프로젝트의 그림 폴더를 정하고 이름을 훑는다 — 켤 때 한 번(SampleBootstrap.TryResolveProjectFolder).
    /// 폴더가 없어도 탈이 없다 — 그림이 없는 것이다(처음 부를 때 한 줄로 알린다).
    /// </summary>
    public static void UseFolder(string assetsFolder)
    {
        Close();

        _assetsFolder = assetsFolder;

        foreach (KeyValuePair<string, FileStamp> file in ScanFiles())
            _files[file.Key] = file.Value;

        Revision++;
    }

    /// <summary>그림을 모두 놓고 폴더를 잊는다 — 플레이어를 닫을 때 · 에디터의 재생을 멈출 때.</summary>
    public static void Close()
    {
        ReleaseAll();
        DestroyRetired();

        _assetsFolder = null;
        _files.Clear();
        _originalNames.Clear();
        _pending.Clear();
        _reported.Clear();
        _reportedNoFolder = false;
        Revision++;
    }

    /// <summary>
    /// 읽어 쥐고 있는 그림을 모두 놓는다 — 이야기를 닫을 때(타이틀로 갈 때). 폴더의 목록은 그대로 둔다.
    /// 화면에 그 그림이 남아 있으면 비어 보인다 — 이야기를 닫은 뒤에 부른다.
    /// </summary>
    public static void ReleaseAll()
    {
        foreach (Loaded loaded in _loaded.Values)
            DestroyPicture(loaded);

        _loaded.Clear();
    }

    #endregion

    #region 그림 내주기

    /// <summary>
    /// 종류와 키로 그림을 연다 — assets/&lt;folder&gt;/&lt;key&gt;.png. 없으면 알리고 null(부르는 쪽이 그림을 끈다).
    /// </summary>
    public static Sprite Resolve(string folder, string key)
    {
        if (string.IsNullOrEmpty(key))
        {
            Debug.LogWarning($"{Tag} 그림의 키가 비었다 — 종류 '{folder}'.");
            return null;
        }

        string relative = folder + "/" + key.Replace('\\', '/') + PictureExtension;

        if (!IsInsideAssets(relative))
        {
            ReportOnce(relative, $"{Tag} 키 '{key}'는 assets/ 밖을 가리킨다 — 읽지 않는다(종류 '{folder}').");
            return null;
        }

        return ResolveFile(relative);
    }

    /// <summary>
    /// assets/ 아래의 상대 경로로 그림을 연다(확장자 포함 · '/'로 잇는다 · 대소문자를 가리지 않는다).
    /// 초상처럼 목록(Files)에서 고른 파일을 열 때 쓴다. 없으면 알리고 null.
    /// </summary>
    public static Sprite ResolveFile(string relativePath)
    {
        string relative = relativePath.ToLowerInvariant();

        if (_loaded.TryGetValue(relative, out Loaded loaded))
            return loaded.Sprite;

        if (_assetsFolder == null)
        {
            // 프로젝트를 읽지 않는 것은 에디터의 재생에서 씬의 칸을 비웠을 때(와 시험)뿐이다 — 빌드한 플레이어는 프로젝트 없이 서지 않는다.
            // 그래서 경고로 한 번만 알린다(콘솔과 기록 파일에 남는다).
            ReportNoFolderOnce("프로젝트 폴더를 읽지 않아 그림을 열 수 없다 — 씬의 Project Folder를 채운다.", asError: false);
            return null;
        }

        if (!_files.ContainsKey(relative))
        {
            if (!Directory.Exists(_assetsFolder))
                ReportNoFolderOnce($"프로젝트에 {AssetsFolderName}/ 폴더가 없다 — 플레이어 0.2부터 그림은 프로젝트의 {AssetsFolderName}/에서 읽는다. ({_assetsFolder})", asError: true);
            else
                ReportOnce(relative, $"{Tag} 그림이 없다 — {AssetsFolderName}/{relativePath}. 그 그림을 끈다.");

            return null;
        }

        loaded = ReadPicture(relative);

        if (loaded == null)
            return null;

        _loaded[relative] = loaded;
        return loaded.Sprite;
    }

    // 파일을 읽어 텍스처와 스프라이트를 짓는다. 읽지 못하면 알리고 null.
    private static Loaded ReadPicture(string relative)
    {
        string path = FullPathOf(relative);
        byte[] bytes;

        try
        {
            bytes = File.ReadAllBytes(path);
        }
        catch (Exception error)
        {
            ReportOnce(relative, $"{Tag} 그림을 읽지 못했다 — {AssetsFolderName}/{OriginalName(relative)} ({error.Message})");
            return null;
        }

        // 종류마다 설정은 하나다 — 유니티가 들이던 것과 같게.
        //   초상 · 배경: 줄인 판(밉맵)을 만들고 부드럽게 거른다(화면보다 크게 그려 줄여 보이는 그림이다).
        //   이모지 · 컷인 판 · 팝업: 줄인 판 없이 그대로 거른다.
        bool smooth = relative.StartsWith(PortraitsFolder + "/", StringComparison.Ordinal)
            || relative.StartsWith(BackgroundsFolder + "/", StringComparison.Ordinal);

        Texture2D texture = new(2, 2, TextureFormat.RGBA32, mipChain: smooth)
        {
            name = OriginalName(relative),
            wrapMode = TextureWrapMode.Clamp,
            filterMode = smooth ? FilterMode.Trilinear : FilterMode.Bilinear,
        };

        // 읽은 뒤 CPU 쪽의 사본은 버린다(markNonReadable) — 그림은 그리기만 한다.
        if (!texture.LoadImage(bytes, markNonReadable: true))
        {
            DestroyObject(texture);
            ReportOnce(relative, $"{Tag} PNG로 읽을 수 없다 — {AssetsFolderName}/{OriginalName(relative)}");
            return null;
        }

        Sprite sprite = Sprite.Create(
            texture,
            new Rect(0, 0, texture.width, texture.height),
            new Vector2(0.5f, 0.5f),
            PixelsPerUnit,
            0,
            SpriteMeshType.FullRect);

        sprite.name = texture.name;

        return new Loaded { Sprite = sprite, Texture = texture };
    }

    #endregion

    #region 다시 읽기

    /// <summary>
    /// 폴더를 다시 훑는다 — 0.5초마다(SampleBootstrap.WatchProjectFolder). 받은 변화가 있으면 true(지금 줄을 다시 돈다).
    ///   이름 · 크기 · 고친 시각만 본다. 바뀐 것은 한 박자 동안 그대로일 때 받는다(저장하는 중인 파일을 읽지 않는다).
    ///   읽어 쥔 그림이 바뀌었으면 그것 하나만 다시 읽는다 — 읽지 못하면 전의 그림을 둔 채 알린다.
    ///   새 파일은 목록에 더하고, 지워진 파일은 목록과 쥔 그림에서 뺀다.
    /// </summary>
    public static bool Rescan()
    {
        // 앞 박자에 바꿔 넣은 그림의 옛것 — 화면은 이미 새 그림을 받았다.
        DestroyRetired();

        if (_assetsFolder == null)
            return false;

        Dictionary<string, FileStamp> now = ScanFiles();

        HashSet<string> paths = new(_files.Keys, StringComparer.Ordinal);
        paths.UnionWith(now.Keys);

        bool changed = false;
        bool addedOrRemoved = false;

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

            if (!has)
            {
                _files.Remove(relative);
                Forget(relative);
                addedOrRemoved = true;
                continue;
            }

            _files[relative] = stamp;
            _reported.Remove(relative);

            if (!had)
            {
                addedOrRemoved = true;
                continue;
            }

            if (_loaded.TryGetValue(relative, out Loaded old))
            {
                Loaded fresh = ReadPicture(relative);

                // 읽지 못했으면 전의 그림을 둔다(까닭은 ReadPicture가 알렸다).
                if (fresh == null)
                    continue;

                _loaded[relative] = fresh;
                Retire(old);
            }
        }

        if (addedOrRemoved)
            Revision++;

        if (changed)
            Debug.Log($"{Tag} {AssetsFolderName}/의 그림이 바뀌었다 — 다시 읽는다.");

        return changed;
    }

    // 지워진 파일의 그림을 놓는다.
    private static void Forget(string relative)
    {
        _reported.Remove(relative);

        if (_loaded.TryGetValue(relative, out Loaded loaded))
        {
            _loaded.Remove(relative);
            Retire(loaded);
        }
    }

    #endregion

    #region 파일

    // assets/ 아래의 PNG 모두 — 상대 경로(소문자) → 표식. 폴더가 없으면 비어 있다.
    private static Dictionary<string, FileStamp> ScanFiles()
    {
        Dictionary<string, FileStamp> found = new(StringComparer.Ordinal);

        if (_assetsFolder == null || !Directory.Exists(_assetsFolder))
            return found;

        string[] paths;

        try
        {
            paths = Directory.GetFiles(_assetsFolder, "*" + PictureExtension, SearchOption.AllDirectories);
        }
        catch (Exception error)
        {
            Debug.LogWarning($"{Tag} {AssetsFolderName}/를 훑지 못했다 — {error.Message}");
            return found;
        }

        foreach (string path in paths)
        {
            // 운영체제의 패턴은 느슨하게 잡을 때가 있다(.png1 같은 이름) — 끝을 한 번 더 본다.
            if (!path.EndsWith(PictureExtension, StringComparison.OrdinalIgnoreCase))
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

    #region 놓기 · 알리기

    private static void Retire(Loaded loaded) => _retired.Add(loaded);

    private static void DestroyRetired()
    {
        foreach (Loaded loaded in _retired)
            DestroyPicture(loaded);

        _retired.Clear();
    }

    private static void DestroyPicture(Loaded loaded)
    {
        DestroyObject(loaded.Sprite);
        DestroyObject(loaded.Texture);
    }

    // 없는 그림은 오류로 알린다 — 화면의 알림(오류만 띄운다)과 player.log에 함께 남는다. 키마다 한 번.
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

    // 에디트 모드(EditMode 시험 · 익스포터)에서는 Object.Destroy가 동작하지 않고 오류만 남긴다 — 그때는 바로 지운다.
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
