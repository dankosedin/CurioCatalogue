using CurioCatalogue.Core;
using Vintagestory.API.Client;

namespace CurioCatalogue.Gui;

/// <summary>What the window knows of a page beyond its layout (album view, A2, "The cell"): names and lines.</summary>
/// <param name="GroupName">A group's heading.</param>
/// <param name="GroupHint">The text on hover over a group's name when the name alone does not tell it from another
/// ("Schematic (schematic-a)"); null when it does.</param>
/// <param name="ValueName">A value's name for a table heading in words, by the collection's source (<see cref="MemberNames.ValueName"/>).</param>
/// <param name="Name">A member's name by its values, what it leaves free included ("Native copper, any rock"), the first line
/// of its cell's tooltip under the stack's own name; null when no value names it (butterflies: the stack's name is its name).</param>
/// <param name="Freedom">What a member of several items leaves free ("any rock"); null for a member of one item. Said on its own
/// line only for a member with no <paramref name="Name"/>.</param>
/// <param name="Mark">The colour of a member's corner (ARGB) and its tooltip line (none when the mark has no name); null for no mark.</param>
public sealed record AlbumPageLook(
    System.Func<MemberGroup, string> GroupName,
    System.Func<MemberGroup, string?> GroupHint,
    System.Func<DimensionDef, string, string> ValueName,
    System.Func<Member, string?> Name,
    System.Func<Member, string?> Freedom,
    System.Func<Member, (int Argb, string? Line)?> Mark);

public static class AlbumPageComposerExtensions
{
    /// <summary>Adds a page of the album (<see cref="AlbumPageElement"/>); its size is the largest page's.</summary>
    public static GuiComposer AddAlbumPage(this GuiComposer composer, ElementBounds bounds, AlbumPages pages, int pageIndex,
        PageMetrics metrics, AlbumPageLook look, string key, out AlbumPageElement page)
    {
        page = new AlbumPageElement(composer.Api, bounds, pages, pageIndex, metrics, look);
        composer.AddInteractiveElement(page, key);
        return composer;
    }
}
