using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace CurioCatalogue.Core;

/// <summary>
/// The derived dimensions' values of each point (<see cref="DimensionDef.From"/>, <see cref="DimensionDef.Map"/>), in the
/// definition's order, so one derived from another derived (a family from a species) finds its source's value already set. A
/// source value no entry of the map lists is its own value; such values are remembered for one warning per dimension.
/// Assumes a definition <see cref="CollectionChecks.Definition"/> accepted (no source value in two entries).
/// </summary>
internal sealed class Derivation
{
    private readonly IReadOnlyList<(DimensionDef Dimension, IReadOnlyDictionary<string, string> BySource)> derived;
    private readonly Dictionary<string, SortedSet<string>> unmapped = new();

    public Derivation(IEnumerable<DimensionDef> dims)
    {
        derived = dims.Where(d => d.IsDerived)
            .Select(d => (d, (IReadOnlyDictionary<string, string>)(d.Map ?? new Dictionary<string, IReadOnlyList<string>>())
                .SelectMany(e => e.Value.Select(source => (source, value: e.Key)))
                .ToDictionary(p => p.source, p => p.value, StringComparer.Ordinal)))
            .ToList();
        foreach (var (d, _) in derived) unmapped[d.Code] = new SortedSet<string>(StringComparer.Ordinal);
    }

    public SourcePoint Point(SourcePoint p)
    {
        if (derived.Count == 0) return p;
        var values = new Dictionary<string, string>(p.Values);
        foreach (var (d, bySource) in derived)
        {
            // No source value: the point lacks the source dimension, which Build reports; nor does it get this one.
            if (!values.TryGetValue(d.From!, out var source)) { values.Remove(d.Code); continue; }
            if (bySource.TryGetValue(source, out var value)) values[d.Code] = value;
            else
            {
                values[d.Code] = source;
                unmapped[d.Code].Add(source);
            }
        }
        return p with { Values = values };
    }

    /// <summary>The source values a derived dimension's map lacks, met so far (empty for any other dimension).</summary>
    public IReadOnlySet<string> Unmapped(string dimension) =>
        unmapped.TryGetValue(dimension, out var set) ? set : ImmutableHashSet<string>.Empty;

    public IEnumerable<string> Warnings() =>
        derived.Where(x => unmapped[x.Dimension.Code].Count > 0)
            .Select(x => $"Dimension '{x.Dimension.Code}' maps no value of '{x.Dimension.From}' for "
                + $"{string.Join(", ", unmapped[x.Dimension.Code])}: each is its own value, after the listed ones");
}
