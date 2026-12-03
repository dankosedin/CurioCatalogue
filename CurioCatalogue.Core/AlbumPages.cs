using System;
using System.Collections.Generic;
using System.Linq;

namespace CurioCatalogue.Core;

/// <summary>A tab: a value of the layout's outermost grouping dimension, its groups and its pages (one tab, one page; more when
/// its groups do not fit on one).</summary>
public sealed record AlbumTab(string Value, int FirstPage, int PageCount, IReadOnlyList<MemberGroup> Groups)
{
    /// <summary>Every member of every group collected: the tab gets its ✓.</summary>
    public bool IsComplete(IReadOnlySet<string> collectedIds) => Groups.All(g => g.IsComplete(collectedIds));
}

/// <summary>The pages of a level in a layout.</summary>
public sealed class AlbumPages
{
    public IReadOnlyList<AlbumPage> Pages { get; }

    /// <summary>Empty when the window shows no tabs: the outermost grouping dimension has no names, or everything fits on one page.</summary>
    public IReadOnlyList<AlbumTab> Tabs { get; }

    /// <summary>The page's width: the metrics' one, or wider for a table that does not fit it.</summary>
    public int Width { get; }

    /// <summary>What the groups take of the width on the widest page; less than <see cref="Width"/> when they leave room on the
    /// right (the window centres such a page, L6).</summary>
    public int UsedWidth { get; }

    /// <summary>The tallest page, at most the metrics' height unless a single row does not fit.</summary>
    public int Height { get; }

    /// <summary>The dimension the tabs show; null with no tabs.</summary>
    public DimensionDef? TabDimension { get; }

    /// <summary>The first of the layout's grouping dimensions a group's heading names: 1 inside tabs when the group is named by
    /// more (the tab names the first: a butterfly species' frame says the species, not "family · species", L4a), else 0.</summary>
    public int HeadingFrom { get; }

    /// <param name="pages">As the groups were placed, before their frames are stretched (<see cref="Paginator.Stretched"/>).</param>
    private AlbumPages(IReadOnlyList<AlbumPage> pages, IReadOnlyList<AlbumTab> tabs, int width, DimensionDef? tabDimension,
        int? centre, int headingFrom = 0)
    {
        HeadingFrom = headingFrom;
        Tabs = tabs;
        Width = width;
        Height = pages.SelectMany(p => p.Groups).Select(g => g.Y + g.Height).DefaultIfEmpty(0).Max();
        UsedWidth = pages.SelectMany(p => p.Groups).Select(g => g.X + g.Width).DefaultIfEmpty(0).Max();
        // Never none: a level with no members (the config's Exclude: ["*"]) has one empty page, so a page index always reads (R1, G2.3).
        Pages = pages.Count == 0 ? [new AlbumPage([])] : pages.Select(p => Paginator.Stretched(p, width, Height, centre)).ToList();
        TabDimension = tabDimension;
    }

    /// <summary>
    /// Lays out the groups of <paramref name="layout"/> on pages. A page holds whole groups in order, side by side while they fit
    /// its width, then on the next line; a group larger than a page goes on over the next pages by whole lines of cells, a table
    /// repeating its column headings. With tabs, a tab's groups start a page of their own (A4, the author: one tab, one page;
    /// several groups of different tabs on a page surprised). The groups' frames are then stretched over the page
    /// (<see cref="Paginator.Stretched"/>); a picture (<see cref="Arrangement.Shape"/>) stands in the middle of its frame (L11, the author).
    /// </summary>
    public static AlbumPages Build(DefinedCollection collection, CollectionLevel level, LayoutDef layout, PageMetrics metrics)
    {
        var groups = level.Groups(layout);
        var dims = collection.Definition.Dimensions.ToDictionary(d => d.Code);
        var boxes = groups.Select(g => GroupMeasure.Measure(collection, dims, layout, g, metrics)).ToList();
        // Stryker disable once Linq : the largest of the same numbers, whichever end the metrics' width is put at
        int width = boxes.Select(b => b.Width).Append(metrics.Width).Max();
        // A picture in the middle of its frame; members in order and tables at its top left, by their headings (L11, the author:
        // the butterflies' species looked right so).
        int? centre = layout.Arrange is Arrangement.Shape ? metrics.Cell : null;

        DimensionDef? tabDim = layout.GroupBy.Count > 0 && dims[layout.GroupBy[0]] is { NameKey: not null } or { Tabs: true } ? dims[layout.GroupBy[0]] : null;
        // Tabs only when everything does not fit one page as it is.
        var together = Paginator.Paginate(boxes, width, metrics, _ => null);
        if (tabDim == null || together.Count < 2) return new AlbumPages(together, [], width, null, centre);

        static string TabOf(MemberGroup g) => g.Values[0];
        var pages = Paginator.Paginate(boxes, width, metrics, TabOf);
        var tabs = groups
            .GroupBy(TabOf)
            .Select(t =>
            {
                // A page holds the groups of one tab (Paginate starts a page when the tab changes), and never none.
                bool Has(AlbumPage p) => TabOf(p.Groups[0].Group) == t.Key;
                return new AlbumTab(t.Key, pages.FindIndex(Has), pages.Count(Has), t.ToList());
            })
            .ToList();
        return new AlbumPages(pages, tabs, width, tabDim, centre, layout.GroupBy.Count > 1 ? 1 : 0);
    }

    /// <summary>The tab a page belongs to (its index); null with no tabs.</summary>
    public int? TabAt(int page)
    {
        int i = Tabs.ToList().FindIndex(t => page >= t.FirstPage && page < t.FirstPage + t.PageCount);
        return i < 0 ? null : i;
    }

    /// <summary>The pages the page buttons turn from <paramref name="page"/>: its tab's (A4, the author: ◀ ▶ turn the pages of
    /// the tab, "N / M" counts them), or all with no tabs.</summary>
    public (int First, int Count) PagerAt(int page) =>
        TabAt(page) is { } tab ? (Tabs[tab].FirstPage, Tabs[tab].PageCount) : (0, Pages.Count);

    /// <summary>The page with this member; null when no page has it.</summary>
    public int? PageOf(string memberId)
    {
        int i = Pages.ToList().FindIndex(p => p.Members.Any(m => m.Id == memberId));
        return i < 0 ? null : i;
    }

    /// <summary>The first page after <paramref name="page"/> with a member that matches, going round to the start and ending with
    /// <paramref name="page"/> itself (Enter in the search box); null when no page has one.</summary>
    public int? NextPageWith(Func<Member, bool> matches, int page)
    {
        for (int step = 1; step <= Pages.Count; step++)
        {
            int i = (page + step) % Pages.Count;
            if (Pages[i].Members.Any(matches)) return i;
        }
        return null;
    }
}
