using System;
using System.Collections.Generic;

/// <summary>
/// 종류 → 표면. 조립이 채운다 — 기본 표면(대사창) 하나와, 종류마다 따로 서는 표면(메신저 …).
/// 따로 올리지 않은 종류의 줄은 기본 표면에 선다.
/// </summary>
public sealed class LineSurfaceTable
{
    private readonly Dictionary<DialogueBoxKind, IPresentationLineSurface> _byKind = new();
    private readonly List<IPresentationLineSurface> _all = new();

    /// <summary>기본 표면 — 따로 올리지 않은 종류가 모두 여기에 선다.</summary>
    public IPresentationLineSurface Default { get; }

    /// <summary>올린 표면 전부(기본 표면 포함, 겹치지 않게).</summary>
    public IReadOnlyList<IPresentationLineSurface> All => _all;

    public LineSurfaceTable(IPresentationLineSurface defaultSurface)
    {
        Default = defaultSurface ?? throw new ArgumentNullException(nameof(defaultSurface));
        _all.Add(Default);
    }

    /// <summary>그 종류의 줄을 이 표면에 세운다. 같은 종류를 다시 올리면 나중 것이 이긴다.</summary>
    public void Register(DialogueBoxKind kind, IPresentationLineSurface surface)
    {
        if (surface == null)
            throw new ArgumentNullException(nameof(surface));

        _byKind[kind] = surface;

        if (!_all.Contains(surface))
            _all.Add(surface);
    }

    /// <summary>그 종류에 따로 올린 표면이 있는가.</summary>
    public bool Has(DialogueBoxKind kind) => _byKind.ContainsKey(kind);

    public IPresentationLineSurface For(DialogueBoxKind kind)
        => _byKind.TryGetValue(kind, out IPresentationLineSurface surface) ? surface : Default;
}
