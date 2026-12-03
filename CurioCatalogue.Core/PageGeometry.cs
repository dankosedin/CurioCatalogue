using System.Collections.Generic;
using System.Linq;

namespace CurioCatalogue.Core;

// The album window's pages as data (docs/archive/plans-0.2/2026-11-04-album-view.md, A2, "The view on paper"): which groups go on which
// page, where each cell and heading stands, the tabs and the pages each turns. Built when a page's size, the level or the layout changes; what is
// collected is not part of it, so taking a piece while the window is open changes no position (A2: a refresh flips flags
// without composing again). Positions are in the caller's units (the GUI's unscaled pixels); the core never draws.

/// <summary>The sizes a page is laid out by, all in the same units.</summary>
/// <param name="Width">The page's width. A table wider than this widens the page (<see cref="AlbumPages.Width"/>); members in
/// order wrap to it.</param>
/// <param name="Height">The page's height: groups go on the next page when they do not fit.</param>
/// <param name="Cell">A cell: a slot with its padding; also a heading drawn as a stack.</param>
/// <param name="Heading">A line of text: a group's heading, a table's column heading in words.</param>
/// <param name="Gap">Between groups, side by side and one under another.</param>
/// <param name="TextHeadingWidth">A table's row heading in words (a crystal's grade); the caller measures the widest name.</param>
/// <param name="MinGroupWidth">The narrowest a group with a heading is, so that its name and progress fit over one piece.</param>
public sealed record PageMetrics(int Width, int Height, int Cell, int Heading, int Gap, int TextHeadingWidth, int MinGroupWidth);

/// <summary>A member's cell on a page, at its top left corner.</summary>
public sealed record PlacedMember(Member Member, int X, int Y);

/// <summary>A table's heading: a value of its row or column dimension, drawn as the value's icon (<see cref="DimensionDef.ValueIcon"/>)
/// or its name.</summary>
public sealed record PlacedHeading(DimensionDef Dimension, string Value, int X, int Y, int Width, int Height);

/// <summary>A rectangle on a page.</summary>
public sealed record Box(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;
}

/// <summary>
/// A group on a page, or a part of it when the group is larger than a page. X, Y, Width and Height are where its heading line and
/// cells stand; <see cref="Frame"/> is the room the group has on the page, at least as large.
/// </summary>
/// <param name="Group">The whole group: its heading shows its progress, not the part's.</param>
/// <param name="Continued">A part after the first; its heading says so.</param>
/// <param name="HeadingHeight">The line of the group's name above its cells; 0 when the layout does not group.</param>
/// <param name="Frame">The group's frame, its name at the top left: stretched so that a page of frames has no gaps but the
/// groups' own (L11). The group's own box when the layout does not group (no frames).</param>
public sealed record GroupBox(
    MemberGroup Group,
    bool Continued,
    int X,
    int Y,
    int Width,
    int Height,
    int HeadingHeight,
    IReadOnlyList<PlacedMember> Cells,
    IReadOnlyList<PlacedHeading> Headings,
    Box Frame)
{
    /// <summary>The group moved by (dx, dy), its cells and headings with it; the frame stays.</summary>
    public GroupBox Shifted(int dx, int dy) => this with
    {
        X = X + dx,
        Y = Y + dy,
        Cells = Cells.Select(c => c with { X = c.X + dx, Y = c.Y + dy }).ToList(),
        Headings = Headings.Select(h => h with { X = h.X + dx, Y = h.Y + dy }).ToList(),
    };
}

public sealed record AlbumPage(IReadOnlyList<GroupBox> Groups)
{
    public IEnumerable<Member> Members => Groups.SelectMany(g => g.Cells).Select(c => c.Member);

    /// <summary>The member whose cell (<paramref name="cell"/> square) holds the point; null over background, a heading or a gap.</summary>
    public PlacedMember? CellAt(int x, int y, int cell)
    {
        // Loops, not LINQ: it runs on every mouse move over the page (R1, G2.6; the hot-path rule of docs/modding.md).
        foreach (var group in Groups)
            foreach (var c in group.Cells)
                if (Inside(x, y, c.X, c.Y, cell, cell)) return c;
        return null;
    }

    /// <summary>The table heading that holds the point; null elsewhere.</summary>
    public PlacedHeading? HeadingAt(int x, int y)
    {
        foreach (var group in Groups)
            foreach (var h in group.Headings)
                if (Inside(x, y, h.X, h.Y, h.Width, h.Height)) return h;
        return null;
    }

    // The right and bottom edges belong to the next cell: cells stand edge to edge (a tapestry picture).
    private static bool Inside(int x, int y, int left, int top, int width, int height) =>
        x >= left && x < left + width && y >= top && y < top + height;
}
