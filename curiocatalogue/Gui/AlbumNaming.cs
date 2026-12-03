using System.Linq;
using Vintagestory.API.Config;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Gui;

/// <summary>The names in the album window (<see cref="AlbumDialog"/>): the page's look (groups, values, members, marks), the
/// tabs and the title bar.</summary>
internal sealed class AlbumNaming(CurioCatalogueModSystem mod)
{
    /// <summary>The look of the page <paramref name="shown"/> lays out. An album whose collection the game does not have names
    /// no member and marks none.</summary>
    public AlbumPageLook Look(AlbumView shown)
    {
        var collection = shown.Collection!;
        var level = shown.Level!;
        bool known = shown.Refused == null;
        var dims = collection.Definition.Dimensions.ToDictionary(d => d.Code);
        var groupBy = shown.Layout!.GroupBy;
        // Inside tabs, the tab names the first dimension (L4a).
        int from = shown.Pages?.HeadingFrom ?? 0;
        return new AlbumPageLook(
            GroupName: g => string.Join(" · ", groupBy.Select((d, i) => (d, i)).Skip(from)
                .Select(p => ValueName(collection, dims[p.d], g.Values[p.i]))),
            GroupHint: g =>
            {
                var parts = groupBy.Select((d, i) => (Dimension: dims[d], Value: g.Values[i])).Skip(from).ToList();
                if (!parts.Any(p => SharesName(collection, p.Dimension, p.Value))) return null;
                return string.Join(" · ", parts.Select(p => ValueName(collection, p.Dimension, p.Value)
                    + (SharesName(collection, p.Dimension, p.Value) ? $" ({p.Value})" : "")));
            },
            ValueName: (dimension, value) => ValueName(collection, dimension, value),
            Name: m => known ? MemberNames.Name(collection, level, m, mod.Collections.SourceOf(collection.Id)) : null,
            Freedom: m => known ? MemberNames.Freedom(collection, level, m) : null,
            Mark: m => known ? Mark(collection.Definition.MarkOf(m)) : null);
    }

    /// <summary>A mark's corner colour and its tooltip line, the name in the mark's own colour (L3: the definition's, not ours).</summary>
    private static (int Argb, string? Line)? Mark(MarkDef? mark) =>
        mark == null ? null
        : (mark.Argb, mark.NameKey == null ? null : $"<font color=\"#{mark.Argb & 0xFFFFFF:X6}\">{Lang.Get(mark.NameKey)}</font>");

    /// <summary>A value's name for a group's heading, a tab, a table's heading in words: <see cref="MemberNames.ValueName(CollectionSource, DimensionDef, string)"/>
    /// by the collection's source.</summary>
    public string ValueName(DefinedCollection collection, DimensionDef dimension, string value) =>
        MemberNames.ValueName(mod.Collections.SourceOf(collection.Id), dimension, value);

    /// <summary>Whether another value of the dimension has the same name: the game names "schematic-a" to "schematic-d" alike.
    /// The heading keeps the short name; the hint on hover adds the value (A4, the author: the code only on hover).</summary>
    private bool SharesName(DefinedCollection collection, DimensionDef dimension, string value)
    {
        string name = ValueName(collection, dimension, value);
        return collection.Values[dimension.Code].Count(v => ValueName(collection, dimension, v) == name) > 1;
    }

    /// <summary>A tab's name: its value's.</summary>
    public string TabName(DefinedCollection collection, AlbumPages pages, AlbumTab tab) =>
        ValueName(collection, pages.TabDimension!, tab.Value);

    /// <summary>The tabs' icons' codes: their values' (L2c).</summary>
    public static string?[] TabIcons(AlbumPages pages) => pages.Tabs.Select(t => pages.TabDimension!.ValueIcon(t.Value)).ToArray();

    /// <summary>The title bar: the kind of book and the collection ("Album: tapestries"); the name is in the album's own row.</summary>
    public string Title(Album album) => mod.Collections.Defined(album.CollectionId)?.Definition.NameKey is { } key
        ? Lang.Get("curiocatalogue:album-name", Lang.Get(key))
        : Lang.Get("curiocatalogue:ledgerwindow-mode-album");
}
