using System;
using System.Collections.Generic;
using System.Linq;

namespace CurioCatalogue.Core;

/// <summary>Measured groups put on pages (<see cref="AlbumPages.Build"/>): side by side in rows ("shelves"), a shelf under
/// another, a new page when the next does not fit; then their frames stretched over the page.</summary>
internal static class Paginator
{
    internal static List<AlbumPage> Paginate(IReadOnlyList<GroupMeasure.Measured> boxes, int width, PageMetrics m, Func<MemberGroup, string?> pageKey)
    {
        var pages = new List<AlbumPage>();
        var page = new List<GroupBox>();
        int shelfY = 0, shelfX = 0, shelfH = 0;
        string? key = null;

        // Nothing on an empty page: its shelf is at the top already.
        void NewPage()
        {
            if (page.Count > 0) pages.Add(new AlbumPage(page));
            page = [];
            shelfY = shelfX = shelfH = 0;
        }

        // Nothing on an empty shelf: it is the new one.
        void NewShelf()
        {
            if (shelfX == 0) return;
            shelfY += shelfH + m.Gap;
            shelfX = shelfH = 0;
        }

        void Put(GroupBox box)
        {
            page.Add(box);
            shelfX = box.X + box.Width;
            shelfH = Math.Max(shelfH, box.Height);
        }

        for (int i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            var k = pageKey(box.Group);
            if (k != key) NewPage();
            key = k;

            if (shelfX + m.Gap + box.Width > width) NewShelf();
            int x = shelfX == 0 ? 0 : shelfX + m.Gap;

            if (shelfY + box.Height <= m.Height)
            {
                Put(Place(box, false, x, shelfY, 0, box.Lines.Count));
                continue;
            }
            if (box.Height <= m.Height || box.Lines.Count < 2)
            {
                // It fits a page of its own (or cannot be cut): never split, it starts the next page.
                NewPage();
                Put(Place(box, false, 0, 0, 0, box.Lines.Count));
                continue;
            }

            // Larger than a page: cut between lines, the first part where it would stand if there is room for a line.
            NewShelf();
            int from = 0;
            while (from < box.Lines.Count)
            {
                int room = m.Height - shelfY - box.Top;
                int to = from, used = 0;
                while (to < box.Lines.Count && used + box.Lines[to].Height <= room) used += box.Lines[to++].Height;
                if (to == from)
                {
                    if (page.Count > 0) { NewPage(); continue; }
                    to = from + 1; // A single line taller than a page: shown, cut by the window.
                }
                Put(Place(box, from > 0, 0, shelfY, from, to));
                from = to;
                if (from < box.Lines.Count) NewPage();
            }
        }
        NewPage();
        return pages;
    }

    /// <summary>The lines [from, to) of a group at (x, y), with its heading and column headings.</summary>
    private static GroupBox Place(GroupMeasure.Measured box, bool continued, int x, int y, int from, int to)
    {
        var cells = new List<PlacedMember>();
        var headings = box.TopHeadings.Select(h => h with { X = x + h.X, Y = y + h.Y }).ToList();
        int lineY = y + box.Top;
        for (int i = from; i < to; i++)
        {
            var line = box.Lines[i];
            // Stryker disable once Arithmetic : a line's cells stand at its top (Y 0, GroupMeasure), so + and - are the same
            cells.AddRange(line.Cells.Select(c => c with { X = x + c.X, Y = lineY + c.Y }));
            // Stryker disable once Arithmetic : a line's row heading stands at its top left (0, 0, GroupMeasure), so + and - are the same
            headings.AddRange(line.Headings.Select(h => h with { X = x + h.X, Y = lineY + h.Y }));
            lineY += line.Height;
        }
        int height = lineY - y;
        return new GroupBox(box.Group, continued, x, y, box.Width, height, box.HeadingHeight, cells, headings, new Box(x, y, box.Width, height));
    }

    // --- Frames: stretched over the page, so that it has no light patches between them (L11, the author) ---

    /// <summary>
    /// The frames of a page of groups with headings stretched: on a shelf (groups side by side at one Y) all as tall as the
    /// tallest, and widened by equal shares of the room left on the right so that the last ends at <paramref name="width"/>; the
    /// frames of the last shelf down to <paramref name="height"/>. A group alone on its page so fills it (L6). With
    /// <paramref name="centre"/> (the cell's size), each group's cells stand in the middle of its frame under the name; else the
    /// group at its top left. A page with no headings
    /// (no frames drawn) stays as it is.
    /// </summary>
    internal static AlbumPage Stretched(AlbumPage page, int width, int height, int? centre)
    {
        // Stryker disable once Linq : the groups of a page are of one layout, so all or none of them have a heading
        if (page.Groups.All(g => g.HeadingHeight == 0)) return page;
        var shelves = page.Groups.GroupBy(g => g.Y).OrderBy(s => s.Key).ToList();
        var result = new List<GroupBox>();
        for (int s = 0; s < shelves.Count; s++)
        {
            var shelf = shelves[s].OrderBy(g => g.X).ToList();
            int top = shelves[s].Key;
            // The height is the tallest page's (AlbumPages.Height), so no group of the last shelf ends below it.
            int bottom = s == shelves.Count - 1 ? height : shelf.Max(g => g.Y + g.Height);
            int room = Math.Max(0, width - shelf[^1].X - shelf[^1].Width);
            int moved = 0;
            for (int i = 0; i < shelf.Count; i++)
            {
                var g = shelf[i];
                int share = room / shelf.Count + (i == shelf.Count - 1 ? room % shelf.Count : 0);
                var frame = new Box(g.X + moved, top, g.Width + share, bottom - top);
                // Centred by its cells, not its box: a picture narrower than its name has a box as wide as the name (L11, seen in game).
                int dx = moved, dy = 0;
                if (centre is { } cell && g.Cells.Count > 0)
                {
                    int left = g.Cells.Min(c => c.X), cellsWidth = g.Cells.Max(c => c.X) + cell - left;
                    dx = frame.X + (frame.Width - cellsWidth) / 2 - left;
                    dy = (frame.Height - g.Height) / 2;
                }
                result.Add(g.Shifted(dx, dy) with { Frame = frame });
                moved += share;
            }
        }
        return new AlbumPage(result);
    }
}
