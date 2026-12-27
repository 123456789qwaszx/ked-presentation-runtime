using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Ked.AssetKeys;
using UnityEngine;

// A snapshot owns both the spelling on disk and the index used to open it.
// Do not update either while waiting for a writer to finish replacing files.
internal sealed class ProjectAssetStore<T> where T : class
{
    private sealed class Snapshot
    {
        public readonly Dictionary<string, (long Size, DateTime Written)> Stamps = new(StringComparer.Ordinal);
        public readonly AssetIndex Index;

        public Snapshot(string root, bool audio)
        {
            var entries = new List<(AssetKind, string)>();
            if (root != null && Directory.Exists(root))
            {
                RejectLink(root);
                foreach (string folder in Directory.EnumerateDirectories(root))
                {
                    string name = Path.GetFileName(folder);
                    if (Kinds.TryGetValue(name, out var kind))
                    {
                        if (audio == (kind == AssetKind.Audio))
                            Collect(folder, name, kind, audio ? ".wav" : ".png", entries);
                    }
                    else if (!audio && !Kinds.Keys.Contains(name, StringComparer.OrdinalIgnoreCase))
                    {
                        // Template UI (title, music, etc.) has explicit file paths, never command keys.
                        Collect(folder, name, null, ".png", entries);
                    }
                }
            }
            Index = new AssetIndex(entries);
        }

        private static void RejectLink(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new IOException("링크 경로: " + path);
        }

        private void Collect(string folder, string relative, AssetKind? kind, string extension,
            List<(AssetKind, string)> entries)
        {
            RejectLink(folder);
            foreach (string child in Directory.EnumerateDirectories(folder))
                Collect(child, relative + "/" + Path.GetFileName(child), kind, extension, entries);
            foreach (string path in Directory.EnumerateFiles(folder))
            {
                if (!path.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) continue;
                RejectLink(path);
                var info = new FileInfo(path);
                string name = relative + "/" + info.Name;
                if (kind.HasValue) entries.Add((kind.Value, "assets/" + name));
                Stamps.Add(name, (info.Length, info.LastWriteTimeUtc));
            }
        }

        public bool Matches(Snapshot other) => other != null && Stamps.Count == other.Stamps.Count &&
            Stamps.All(p => other.Stamps.TryGetValue(p.Key, out var stamp) && stamp == p.Value);
    }

    internal static readonly Dictionary<string, AssetKind> Kinds = new(StringComparer.Ordinal)
    {
        [ProjectPictures.BackgroundsFolder] = AssetKind.Background,
        [ProjectPictures.PortraitsFolder] = AssetKind.Portrait,
        [ProjectPictures.CutInPanelsFolder] = AssetKind.CutInPanel,
        [ProjectPictures.PopupsFolder] = AssetKind.Popup,
        [ProjectPictures.EmojisFolder] = AssetKind.EmojiImage,
        [ProjectSounds.AudioFolder] = AssetKind.Audio
    };

    private readonly bool _audio;
    private readonly Func<string,string,T> _load;
    private readonly Action<T> _destroy;
    private readonly Dictionary<string,T> _cache = new(StringComparer.Ordinal);
    private readonly List<T> _retired = new();
    private readonly HashSet<string> _reported = new(StringComparer.Ordinal);
    private string _root;
    private Snapshot _active, _pending;
    public IEnumerable<string> Files => _active == null ? Array.Empty<string>() : _active.Stamps.Keys;
    public int Revision { get; private set; }

    public ProjectAssetStore(bool audio, Func<string,string,T> load, Action<T> destroy)
    {
        _audio = audio;
        _load = load;
        _destroy = destroy;
    }

    public void UseFolder(string root)
    {
        Close();
        _root = root;
        if (root != null) _active = Scan();
    }

    public void Close()
    {
        ReleaseAll();
        _root = null;
        _active = _pending = null;
        _reported.Clear();
        Revision++;
    }

    public void ReleaseAll()
    {
        foreach (var item in _cache.Values) _destroy(item);
        _cache.Clear();
        DestroyRetired();
    }

    private void DestroyRetired()
    {
        foreach (var item in _retired) _destroy(item);
        _retired.Clear();
    }

    public void ReportOnce(string message)
    {
        if (_reported.Add(message)) Debug.LogError(message);
    }

    private Snapshot Scan()
    {
        try { return new Snapshot(_root, _audio); }
        catch (Exception e) when (e is FormatException || e is IOException || e is UnauthorizedAccessException)
        {
            ReportOnce($"[KED] 에셋 인덱스 생성 실패 — {e.Message}");
            return null;
        }
    }

    public bool Rescan()
    {
        // A previous sound can still be playing. Keep it until ReleaseAll.
        if (!_audio) DestroyRetired();
        if (_root == null) return false;
        var next = Scan();
        if (next == null || next.Matches(_active))
        {
            _pending = null;
            if (next != null || _active == null) return false;
            // Never continue serving an ambiguous index, even for one scan.
        }
        else if (!next.Matches(_pending))
        {
            _pending = next;
            return false;
        }

        foreach (string name in _cache.Keys.ToArray())
        {
            if (next != null && next.Stamps.TryGetValue(name, out var stamp) &&
                _active.Stamps[name] == stamp) continue;
            _retired.Add(_cache[name]);
            _cache.Remove(name);
        }
        _active = next;
        _pending = null;
        if (next != null) _reported.Clear();
        Revision++;
        return true;
    }

    public string Find(AssetKind kind, string value)
    {
        if (_active == null) return null;
        try { return _active.Index.Resolve(AssetKey.Parse(kind, value ?? "")); }
        catch (FormatException) { return null; }
    }

    public T Resolve(AssetKind kind, string value, string missingPath)
    {
        AssetKey key;
        try { key = AssetKey.Parse(kind, value ?? ""); }
        catch (FormatException e) { ReportOnce($"{missingPath}: {e.Message}"); return null; }
        if (_active == null) return null;
        string path = _active.Index.Resolve(key);
        if (path == null)
        {
            string folder = _audio ? "assets/audio/" : "assets/";
            if (!Directory.Exists(_audio ? Path.Combine(_root,"audio") : _root))
                ReportOnce($"프로젝트에 {folder} 폴더가 없다.");
            else
                ReportOnce((_audio ? "소리가 없다" : "그림이 없다") + " — assets/" + missingPath);
            return null;
        }
        return LoadExact(path.Substring("assets/".Length));
    }

    public T LoadExact(string name)
    {
        if (_active == null || !_active.Stamps.ContainsKey(name)) return null;
        if (_cache.TryGetValue(name, out var item)) return item;
        item = _load(Path.Combine(_root, name), name);
        if (item != null) _cache.Add(name, item);
        return item;
    }
}
