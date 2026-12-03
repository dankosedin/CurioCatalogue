using System;
using System.Collections.Generic;
using System.Linq;
using ExhaustiveMatching;

namespace CurioCatalogue.Core;

/// <summary>A group of a layout measured at (0, 0) before it is placed on a page (<see cref="AlbumPages.Build"/>): its heading,
/// its table headings, and its cells as lines, so that a group can be cut between lines (<see cref="Paginator"/>).</summary>
internal static class GroupMeasure
{
    /// <summary>A group laid out at (0, 0) before it is placed: a top part (its heading and a table's column headings) and lines
    /// of cells under it.</summary>
    internal sealed record Measured(MemberGroup Group, int Width, int HeadingHeight, int Top, IReadOnlyList<PlacedHeading> TopHeadings,
        IReadOnlyList<Line> Lines)
    {
        public int Height => Top + Lines.Sum(l => l.Height);
    }

    /// <summary>A line of cells and the row heading beside it, at Y relative to the line's top.</summary>
    internal sealed record Line(int Height, IReadOnlyList<PlacedMember> Cells, IReadOnlyList<PlacedHeading> Headings);

    internal static Measured Measure(DefinedCollection collection, IReadOnlyDictionary<string, DimensionDef> dims, LayoutDef layout,
        MemberGroup group, PageMetrics m)
    {
        int heading = layout.GroupBy.Count > 0 ? m.Heading : 0;
        int minWidth = heading > 0 ? m.MinGroupWidth : 0;
        var members = group.Members;
        switch (layout.Arrange)
        {
            case Arrangement.InOrder _:
            {
                // As many lines as the width needs, the cells spread evenly over them: 16 at 12 a line is 8 + 8, not 12 + 4 (L6, the author).
                int most = Math.Max(1, m.Width / m.Cell);
                int perLine = EvenLines.PerLine(members.Count, most);
                var lines = members.Chunk(perLine)
                    .Select(chunk => new Line(m.Cell, chunk.Select((mem, i) => new PlacedMember(mem, i * m.Cell, 0)).ToList(), []))
                    .ToList();
                int width = Math.Min(members.Count, perLine) * m.Cell;
                return new Measured(group, Math.Max(width, minWidth), heading, heading, [], lines);
            }
            case Arrangement.Shape _:
            {
                // Coordinates are 1-based (a tapestry piece's digits); a point of the shape with no member stays background.
                int X(Member mem) => int.Parse(mem.Attributes[Arrangement.Shape.X], System.Globalization.CultureInfo.InvariantCulture);
                int Y(Member mem) => int.Parse(mem.Attributes[Arrangement.Shape.Y], System.Globalization.CultureInfo.InvariantCulture);
                int cols = members.Max(X), rows = members.Max(Y);
                var lines = Enumerable.Range(1, rows)
                    .Select(y => new Line(m.Cell, members.Where(mem => Y(mem) == y)
                        .Select(mem => new PlacedMember(mem, (X(mem) - 1) * m.Cell, 0)).ToList(), []))
                    .ToList();
                return new Measured(group, Math.Max(cols * m.Cell, minWidth), heading, heading, [], lines);
            }
            case Arrangement.Table t:
            {
                DimensionDef rowDim = dims[t.Rows], colDim = dims[t.Columns];
                // Only the values that occur in the group, in the dimension's order.
                var rowValues = collection.Values[t.Rows].Where(v => members.Any(mem => mem.Values[t.Rows] == v)).ToList();
                if (t.ReverseRows)
                {
                    // The listed values highest first; one the dimension does not list ranks lowest and stays last (DimensionOrder).
                    bool Listed(string v) => rowDim.Values.Count == 0 || rowDim.Values.Contains(v);
                    rowValues = rowValues.Where(Listed).Reverse().Concat(rowValues.Where(v => !Listed(v))).ToList();
                }
                var colValues = collection.Values[t.Columns].Where(v => members.Any(mem => mem.Values[t.Columns] == v)).ToList();
                int rowHeadWidth = rowDim.HasIcons ? m.Cell : m.TextHeadingWidth;
                int colHeadHeight = colDim.HasIcons ? m.Cell : m.Heading;
                int top = heading + colHeadHeight;
                var colHeadings = colValues
                    .Select((v, i) => new PlacedHeading(colDim, v, rowHeadWidth + i * m.Cell, heading, m.Cell, colHeadHeight))
                    .ToList();
                var lines = rowValues
                    .Select(rv => new Line(m.Cell,
                        members.Where(mem => mem.Values[t.Rows] == rv)
                            .Select(mem => new PlacedMember(mem, rowHeadWidth + colValues.IndexOf(mem.Values[t.Columns]) * m.Cell, 0))
                            .ToList(),
                        [new PlacedHeading(rowDim, rv, 0, 0, rowHeadWidth, m.Cell)]))
                    .ToList();
                return new Measured(group, Math.Max(rowHeadWidth + colValues.Count * m.Cell, minWidth), heading, top, colHeadings, lines);
            }
            default:
                throw ExhaustiveMatch.Failed(layout.Arrange);
        }
    }
}
