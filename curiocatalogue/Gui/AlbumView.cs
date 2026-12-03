using System;
using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Config;
using CurioCatalogue.Core;

namespace CurioCatalogue.Gui;

/// <summary>What the album window (<see cref="AlbumDialog"/>) shows: the collection laid out, or (with no level) nothing, and the
/// line above the page.</summary>
internal sealed record AlbumView(AlbumRefusal? Refused, DefinedCollection? Collection, CollectionLevel? Level,
    LayoutDef? Layout, AlbumPages? Pages, PageMetrics? Metrics, string? Line)
{
    /// <summary>The layout the player chose, by collection and level, for the game session (A2: presentation only, kept on the
    /// client; an album handed over opens in the receiver's own).</summary>
    private static readonly Dictionary<string, string> chosenLayouts = new();

    /// <summary>The album as the window shows it: in the layout <paramref name="keepLayout"/>, else the one chosen for the
    /// level, else the level's default. An album whose collection the game does not have (switched off, or gone with its mod)
    /// shows what it holds.</summary>
    public static AlbumView Read(Album album, AlbumRefusal? refusal, DefinedCollection? collection, CollectionLevel? level,
        string? keepLayout, Func<DefinedCollection, PageMetrics> metricsOf)
    {
        string? line = refusal switch
        {
            AlbumRefusal.Disabled => T("ledger-info-disabled"),
            AlbumRefusal.NoCollection => T("albumwindow-unknown"),
            AlbumRefusal.NoLevel => T("albumwindow-nolevel"),
            _ => null,
        };
        if (refusal is AlbumRefusal.Disabled or AlbumRefusal.NoCollection)
        {
            collection = album.CollectedOnly();
            level = collection == null ? null : album.LevelIn(collection);
        }
        if (collection == null || level == null) return new AlbumView(refusal, collection, null, null, null, null, line);

        string layoutKey = collection.Id + "/" + level.Id;
        var layout = level.Layouts.FirstOrDefault(l => l.Id == (keepLayout ?? chosenLayouts.GetValueOrDefault(layoutKey))) ?? level.DefaultLayout;
        var metrics = metricsOf(collection);
        return new AlbumView(refusal, collection, level, layout, AlbumPages.Build(collection, level, layout, metrics), metrics, line);
    }

    /// <summary>Remembers the layout chosen for the level shown, for the game session.</summary>
    public void Choose(string layout) => chosenLayouts[Collection!.Id + "/" + Level!.Id] = layout;

    /// <summary>The same laid out again <paramref name="width"/> wide.</summary>
    public AlbumView Wider(int width)
    {
        var wider = Metrics! with { Width = width };
        return this with { Metrics = wider, Pages = AlbumPages.Build(Collection!, Level!, Layout!, wider) };
    }

    private static string T(string key) => Lang.Get("curiocatalogue:" + key);
}
