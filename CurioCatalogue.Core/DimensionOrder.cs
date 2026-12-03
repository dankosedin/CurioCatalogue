using System;
using System.Collections.Generic;
using System.Linq;

namespace CurioCatalogue.Core;

/// <summary>
/// The order of one dimension's values (docs/architecture.md, Dimensions). With a list: the listed values first, in its
/// order, then the others by code; for Max the others rank below every listed one. Without a list: the order in which the
/// values first come from the source (a level cannot drop such a dimension as Max: <see cref="CollectionChecks.Definition"/>).
/// </summary>
internal sealed class DimensionOrder
{
    private readonly IReadOnlyDictionary<string, int> index;
    private readonly IReadOnlyDictionary<string, int> rank;

    /// <summary>The values that occur, in order.</summary>
    public IReadOnlyList<string> Values { get; }

    private readonly int listedCount;

    private DimensionOrder(IReadOnlyList<string> values, IReadOnlyDictionary<string, int> rank, int listedCount)
    {
        Values = values;
        this.listedCount = listedCount;
        index = values.Select((v, i) => (v, i)).ToDictionary(p => p.v, p => p.i);
        this.rank = rank;
    }

    public int Index(string value) => index[value];

    /// <summary>The place of a value with the rows reversed (a table's <c>reverseRows</c>): the listed values highest first,
    /// the unlisted ones, which rank lowest, stay last in their order.</summary>
    public int ReverseIndex(string value) => index[value] is var i && i < listedCount ? listedCount - 1 - i : i;

    public int Rank(string value) => rank[value];

    /// <param name="quiet">Unlisted values already warned of (a derived dimension's source values its map lacks).</param>
    public static DimensionOrder Of(DimensionDef dim, IEnumerable<string> occurring, List<string> warnings,
        IReadOnlySet<string> quiet)
    {
        var found = occurring.Distinct().ToList();
        if (dim.Values.Count == 0)
            return new DimensionOrder(found, found.Select((v, i) => (v, i)).ToDictionary(p => p.v, p => p.i), found.Count);

        var listed = dim.Values.Where(found.Contains).ToList();
        var unlisted = found.Where(v => !dim.Values.Contains(v)).OrderBy(v => v, StringComparer.Ordinal).ToList();
        var loud = unlisted.Where(v => !quiet.Contains(v)).ToList();
        if (loud.Count > 0)
            warnings.Add($"Dimension '{dim.Code}' does not list {string.Join(", ", loud)}: they come last and rank lowest");
        // Rank: unlisted from -count up to -1, listed from 0 by their place in the list.
        var rank = unlisted.Select((v, i) => (v, r: i - unlisted.Count))
            .Concat(listed.Select(v => (v, r: dim.Values.ToList().IndexOf(v))))
            .ToDictionary(p => p.v, p => p.r);
        return new DimensionOrder(listed.Concat(unlisted).ToList(), rank, listed.Count);
    }
}

/// <summary>Compares int arrays element by element (a sort key of several dimensions).</summary>
internal sealed class Lexicographic : IComparer<int[]>
{
    public static readonly Lexicographic Instance = new();

    public int Compare(int[]? a, int[]? b)
    {
        // Stryker disable once Linq :the keys compared are always of one length (one value per dimension)
        for (int i = 0; i < Math.Min(a!.Length, b!.Length); i++)
            if (a[i] != b[i]) return a[i].CompareTo(b[i]);
        return a.Length.CompareTo(b.Length);
    }
}
