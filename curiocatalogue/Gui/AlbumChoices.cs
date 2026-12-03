using System;
using System.Linq;
using Vintagestory.API.Config;
using CurioCatalogue.Core;

namespace CurioCatalogue.Gui;

/// <summary>What the rows of the album window (<see cref="AlbumDialog"/>) offer and show: the choices of the row of controls
/// (the level, the tab, the layout; the rows themselves are <see cref="AlbumControls"/>) and the facts of the album's own row
/// (<see cref="AlbumHeader"/>).</summary>
internal static class AlbumChoices
{
    /// <summary>Marks a complete tab in the dropdown. Vanilla's texts never use "✓" (A3b), so whether the font has the glyph is
    /// for the in-game check of A4.</summary>
    private const string CompleteMark = "✓";

    /// <summary>What the row of controls holds now. <paramref name="tabsComplete"/>: the tabs' ✓ when a dropdown shows them,
    /// else null.</summary>
    public static AlbumControls.Content Content(Album album, AlbumView shown, int page, bool[]? tabsComplete, AlbumNaming naming)
    {
        AlbumControls.Choice? level = Levels(album, shown);
        AlbumControls.Choice? tab = null, layoutChoice = null;
        if (tabsComplete != null && shown.Pages is { } pages)
        {
            // The tabs as a dropdown: the tab's icon and name, ✓ when all its groups are complete.
            string[] ids = pages.Tabs.Select((_, i) => i.ToString()).ToArray();
            string[] names = pages.Tabs.Select((t, i) => naming.TabName(shown.Collection!, pages, t) + (tabsComplete[i] ? " " + CompleteMark : "")).ToArray();
            tab = new(ids, names, AlbumNaming.TabIcons(pages), pages.TabAt(page) ?? 0);
        }
        if (shown is { Refused: null, Level.Layouts.Count: > 1 } && shown.Layout is { } layout)
        {
            var all = shown.Level.Layouts;
            string[] ids = all.Select(l => l.Id).ToArray();
            string[] names = all.Select(l => l.NameKey is { } k ? Lang.Get(k) : l.Id).ToArray();
            // The icon alone, as the level's: the name on hover and in the open list (the author, 10.11.2026).
            layoutChoice = new(ids, names, all.Select(l => l.Icon).ToArray(), Array.IndexOf(ids, layout.Id), IconOnly: true);
        }
        return new AlbumControls.Content(level, tab, layoutChoice, Search: shown.Pages is { Pages.Count: > 0 },
            WantList: shown.Refused == null, CanStartOver: !album.IsEmpty);
    }

    /// <summary>The levels to choose from (codes, names, icons, the chosen one), as the ledger window chose them before 0.2, or
    /// null when there is no choice: an album that has collected something, or a collection of one level. With none chosen,
    /// the first entry asks for one (it has no icon).</summary>
    private static AlbumControls.Choice? Levels(Album album, AlbumView shown)
    {
        if (!album.IsEmpty || shown.Refused is not (null or AlbumRefusal.NoLevel)
            || shown.Collection is not { Levels.Count: > 1 } collection) return null;
        var levels = collection.Levels;
        string[] codes = [.. (album.LevelIn(collection) == null ? [""] : Array.Empty<string>()), .. levels.Select(l => l.Id)];
        string[] names = codes.Select(c => c.Length == 0 ? Lang.Get("curiocatalogue:ledgerwindow-level-none")
            : collection.Level(c)!.Definition.NameKey is { } key ? Lang.Get(key) : c).ToArray();
        string?[] icons = codes.Select(c => c.Length == 0 ? null : collection.Level(c)!.Definition.Icon).ToArray();
        // A level chosen: the icon alone, the name is on hover (the author, after A30's first look, 10.11.2026).
        bool chosen = album.LevelIn(collection) != null;
        return new(codes, names, icons, Math.Max(0, Array.IndexOf(codes, album.LevelIn(collection)?.Id ?? "")), IconOnly: chosen);
    }

    /// <summary>Whether each tab is complete: all its groups collected.</summary>
    public static bool[] TabsComplete(Album album, AlbumView shown)
    {
        if (shown.Pages is not { } pages) return [];
        var collected = album.Collected.Keys.ToHashSet();
        return pages.Tabs.Select(t => t.IsComplete(collected)).ToArray();
    }

    /// <summary>What the album's own row shows: the progress only at a level of a collection the game has.</summary>
    public static AlbumHeader.Facts Facts(Album album, AlbumView shown, int maxSheets)
    {
        LevelProgress? progress = null;
        string? tooltip = null;
        if (shown is { Refused: null, Level: { } level })
        {
            progress = album.Progress(level);
            // The level is named here, being fixed once something is collected (A2, "Levels").
            string text = ItemLedger.ProgressText(level, progress);
            tooltip = shown.Collection!.Levels.Count > 1 && level.Definition.NameKey is { } key ? Lang.Get(key) + "\n" + text : text;
        }
        return new AlbumHeader.Facts(album.Name, album.Sheets, maxSheets, progress, tooltip);
    }
}
