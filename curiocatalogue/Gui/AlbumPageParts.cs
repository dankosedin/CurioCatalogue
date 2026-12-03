using System.Collections.Generic;
using CurioCatalogue.Core;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace CurioCatalogue.Gui;

// The parts of an album page (AlbumPageElement): what each cell, table heading and group heading shows and its textures.

/// <summary>A member's cell: the stacks it shows and how.</summary>
internal sealed class PageCell(PlacedMember placed, AlbumSlot slot)
{
    public readonly PlacedMember Placed = placed;
    public readonly AlbumSlot Slot = slot;
    public IReadOnlyList<ItemStack> Stacks = [];
    public Slideshow Show = Slideshow.Start;
    /// <summary>The member's mark, asked of the look once per <see cref="AlbumPageElement.Show"/>, not per frame: the
    /// look finds it with LINQ and builds its tooltip line (F4 of the fixes-0.2 plan, measured in the client).</summary>
    public (int Argb, string? Line)? Mark;
    public bool Collected;
    public bool Lit = true;
    public int FlatTexture;
}

/// <summary>A table's heading: an item or block (<paramref name="icon"/>, its tooltip the game's), an SVG of ours
/// (<paramref name="svg"/>, its name on hover) or words.</summary>
internal sealed class PageHeading(PlacedHeading placed, AlbumSlot? icon, AssetLocation? svg, string name, string fitted, string shortName)
{
    public readonly PlacedHeading Placed = placed;
    public readonly AlbumSlot? Icon = icon;
    public readonly AssetLocation? Svg = svg;
    public readonly string Name = name;
    /// <summary>The name in words, cut with "…" to the heading's width at the scale composed for (<see cref="AlbumPageText.Refit"/>).</summary>
    public string Fitted = fitted;
    public readonly string Short = shortName;
    public bool InWords => Icon == null && Svg == null;
    public LoadedTexture? Text, Mark;

    /// <summary>The heading of a value: as the icon <paramref name="icon"/> is (<see cref="DefinitionIcons.Find"/>) an item put
    /// in <paramref name="slot"/>, an SVG, or else words cut to the heading's width.</summary>
    public static PageHeading Of(PlacedHeading h, AlbumSlot slot, object? icon, AlbumPageLook look)
    {
        string name = look.ValueName(h.Dimension, h.Value);
        string shortName = h.Dimension.ValueShortNameKey(h.Value) is { } shortKey ? Lang.Get(shortKey) : name;
        switch (icon)
        {
            case ItemStack stack:
                slot.Itemstack = stack;
                slot.HeadingName = name;
                return new PageHeading(h, slot, null, name, name, shortName);
            case AssetLocation svg:
                return new PageHeading(h, null, svg, name, name, shortName);
            default:
                return new PageHeading(h, null, null, name, AlbumPageText.Fit(shortName, AlbumPageText.HeadingFont, h.Width), shortName);
        }
    }
}

/// <summary>A group's heading: its name, its progress and a check mark when complete.</summary>
internal sealed class PageGroup(GroupBox box, string name, string fitted, string? hint)
{
    public readonly GroupBox Box = box;
    public readonly string FullName = name;
    public string Fitted = fitted;
    /// <summary>The text on hover: the hint, else the full name when it is cut; null for none.</summary>
    public string? Hover => hint ?? (Fitted != FullName ? FullName : null);
    public int Count = -1;
    public bool Complete;
    public LoadedTexture? Name, Progress;

    /// <summary>A group's heading by the look; "(continued)" on a page that goes on with the group.</summary>
    public static PageGroup Of(GroupBox g, AlbumPageLook look)
    {
        string continued = g.Continued ? " " + Lang.Get("curiocatalogue:albumwindow-continued") : "";
        string name = look.GroupName(g.Group) + continued;
        string? hint = look.GroupHint(g.Group) is { } h ? h + continued : null;
        return new PageGroup(g, name, g.HeadingHeight > 0 ? AlbumPageText.Fit(name, AlbumPageText.GroupFont, AlbumPageText.NameRoom(g)) : name, hint);
    }
}
