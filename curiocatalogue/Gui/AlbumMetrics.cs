using System;
using System.Linq;
using Vintagestory.API.Client;
using Vintagestory.API.Config;
using CurioCatalogue.Core;

namespace CurioCatalogue.Gui;

/// <summary>The sizes of the album window (<see cref="AlbumDialog"/>): the page's (<see cref="PageMetrics"/>) and the window's height
/// round it.</summary>
internal static class AlbumMetrics
{
    private static readonly double Cell = GuiElementPassiveItemSlot.unscaledSlotSize + GuiElementItemSlotGridBase.unscaledSlotPadding;
    // The page holds GroupsAcross of the narrowest groups side by side, GroupCells each, and so has no empty strip on the right
    // (A4: at 12 cells three groups of 3 left a fourth of the page empty); a group's name has 4 cells of room.
    private const int GroupCells = 4, GroupsAcross = 3, GroupGap = 20;
    public const double Line = AlbumControls.Line;

    // What the window needs besides the page: screen and title bar padding, the dialog's padding, the line over the page, the rows
    // of controls under it, the album's own row (A3d) and the room round the groups (A1, "How much fits": at 768 about 11 rows
    // of cells are left). A4 gave the page the 40 of the row of temporary switches.
    private const double AroundThePage = 282;

    // Vanilla's vertical tabs, one under another (AddTabs), from under the title bar.
    public const double TabHeight = AlbumTabs.TabHeight, TabsTop = 15;

    private static readonly CairoFont Font = CairoFont.WhiteDetailText();

    /// <summary>The page's size for the screen, its cells and the room for a table's row headings in words.</summary>
    public static PageMetrics Of(ICoreClientAPI capi, DefinedCollection collection, Func<DimensionDef, string, string> valueName)
    {
        double screen = capi.Render.FrameHeight / RuntimeEnv.GUIScale;
        int cell = (int)Cell;
        // The widest name of a value headed by words (a crystal's grade), for a table's row headings.
        double words = collection.Definition.Dimensions.Where(d => !d.HasIcons)
            .SelectMany(d => collection.Values[d.Code].Select(v => valueName(d, v)))
            .Select(Width).DefaultIfEmpty(0).Max();
        return new PageMetrics(
            Width: WholeCells(GroupsAcross * GroupCells * cell + (GroupsAcross - 1) * GroupGap, cell),
            Height: Math.Max(3 * cell, (int)(screen - AroundThePage)),
            Cell: cell,
            Heading: 24,
            Gap: GroupGap, // between groups: their frames take 6 on each side
            TextHeadingWidth: (int)Math.Ceiling(words) + 8,
            MinGroupWidth: GroupCells * cell);
    }

    /// <summary>A text's width in the window's font, unscaled.</summary>
    private static double Width(string text) => Font.GetTextExtents(text).Width / GuiElement.scaled(1);

    /// <summary>The nearest whole number of cells to a width: members in order fill the page with no strip left on the right
    /// (L6: 652 left 40 empty after 12 cells; 13 cells make the window 11 wider, the controls spread).</summary>
    public static int WholeCells(double width, int cell) => Math.Max(1, (int)Math.Round(width / cell)) * cell;

    /// <summary>The height of the tabs aside, from the window's top; 0 with no tabs.</summary>
    public static double TabsHeight(AlbumPages? pages) => pages is { Tabs.Count: > 0 } ? TabsTop + pages.Tabs.Count * TabHeight : 0;

    /// <summary>The window's height from under the title bar to its bottom with a page <paramref name="pageHeight"/> high, as
    /// <see cref="AlbumDialog"/> lays it out, without the row of its own the page buttons take when the row of controls is short of
    /// room (so the tabs are measured against no more than the window has). With the metrics' height: the tallest window the
    /// screen allows.</summary>
    public static double WindowHeight(AlbumPages pages, double pageHeight, bool hasLine) =>
        5 + (hasLine ? 26 : 0) + pageHeight + 2 * AlbumPageElement.PadOf(pages) + 6 + Line + 8 + 2 + AlbumHeader.Height;
}
