using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using ExhaustiveMatching;

namespace CurioCatalogue.Core;

/// <summary>
/// A collection built from its definition and the points its source found (docs/decisions.md, Collections): every
/// level's members, groups and order. Immutable; built again when the definition, the config or the loaded items change.
/// </summary>
public sealed class DefinedCollection
{
    public CollectionDefinition Definition { get; }
    public string Id => Definition.Id;
    public IReadOnlyList<CollectionLevel> Levels { get; }

    /// <summary>For each dimension, the values that occur in the collection, in the dimension's order (table headings, tabs).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Values { get; }

    private DefinedCollection(CollectionDefinition definition, IReadOnlyList<CollectionLevel> levels,
        IReadOnlyDictionary<string, IReadOnlyList<string>> values)
    {
        Definition = definition;
        Levels = levels;
        Values = values;
    }

    public CollectionLevel? Level(string id) => Levels.FirstOrDefault(l => l.Id == id);

    /// <summary>The level of this id; for a collection of one level, that level whatever the id (a level renamed by a patch). What
    /// an album and a want list made at a level find of it now.</summary>
    // Stryker disable once NullCoalescing : with one level both sides give it
    public CollectionLevel? LevelOrOnly(string? id) => Levels.FirstOrDefault(l => l.Id == id) ?? (Levels.Count == 1 ? Levels[0] : null);

    /// <summary>
    /// What a member of several items leaves free: the dimensions the level drops as <see cref="Drop.Any"/> in which the member has
    /// no value of its own (a seashell type: its colour), in the definition's order, for "any colour". Empty for a member of one item.
    /// </summary>
    // Stryker disable Conditional,Logical : a member has a value in every dimension its level keeps or drops as max (or that follows
    // from a kept one), so only a member of several items lacks one, and only in a dimension dropped as any
    public IReadOnlyList<DimensionDef> Free(CollectionLevel level, Member member) =>
        member.Fillers.Count < 2
            ? []
            : Definition.Dimensions
                .Where(d => level.Definition.Drop.TryGetValue(d.Code, out var drop) && drop == Drop.Any && !member.Values.ContainsKey(d.Code))
                .ToList();
    // Stryker restore Conditional,Logical

    /// <summary>
    /// What a member's name is made of, by its values (docs/archive/plans-0.2/2026-11-09-album-polish.md, L1): its value in each dimension the
    /// level keeps, in the level's <see cref="LevelDef.Keep"/> order ("Native copper, bountiful, andesite"), then each other
    /// dimension the level does not drop as <see cref="Drop.Max"/> in which all its items share a value, in the definition's order
    /// (the richest native copper, found in basalt only: "…, basalt"; a tapestry piece's place in its picture). Only dimensions
    /// with a <see cref="DimensionDef.NameKey"/>; the adapters also leave out a value with no translation. What the member leaves
    /// free is said by <see cref="Free"/>. A derived dimension is never a part (L4a: its value follows from a kept one; a
    /// butterfly keeps the game's name, not its species'). Empty: the member is named by its first item (butterflies).
    /// </summary>
    public IReadOnlyList<(DimensionDef Dimension, string Value)> NameParts(CollectionLevel level, Member member)
    {
        var keep = level.Definition.Keep;
        // Stryker disable once Linq : a level keeps only dimensions of the definition (CollectionChecks)
        var kept = keep.Select(code => Definition.Dimensions.First(d => d.Code == code));
        var shared = Definition.Dimensions.Where(d => !keep.Contains(d.Code) && level.Definition.Drop.GetValueOrDefault(d.Code) != Drop.Max);
        return kept.Concat(shared)
            .Where(d => d.NameKey != null && !d.IsDerived && member.Values.ContainsKey(d.Code))
            .Select(d => (d, member.Values[d.Code]))
            .ToList();
    }

    public const string IdSeparator = "-";

    private static readonly LayoutDef ImplicitLayout = new("order", [], new Arrangement.InOrder());

    /// <summary>
    /// Builds the collection. Points with a name the definition excludes are left out; of points with the same name the first
    /// is kept. Any error in the definition, or a key that would fill two members of a level, makes the whole collection
    /// <see cref="CollectionBuild.Invalid"/>; values missing from a dimension's list are warnings.
    /// </summary>
    public static CollectionBuild Build(CollectionDefinition definition, IEnumerable<SourcePoint> points)
    {
        var errors = CollectionChecks.Definition(definition);
        if (errors.Count > 0) return new CollectionBuild.Invalid(definition.Id, errors);

        var warnings = new List<string>();
        var dims = definition.Dimensions;

        // The points: first of each name, not excluded, the derived dimensions' values added, a value in every dimension.
        var excluded = NamePattern.Matcher(definition.Exclude);
        var derive = new Derivation(dims);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var kept = new List<SourcePoint>();
        foreach (var source in points)
        {
            if (!seen.Add(source.Name)) { warnings.Add($"Point '{source.Name}' is given twice; the first is kept"); continue; }
            if (excluded(source.Name)) continue;
            var p = derive.Point(source);
            var lacking = dims.Where(d => !p.Values.ContainsKey(d.Code)).Select(d => d.Code).ToList();
            if (lacking.Count > 0) errors.Add($"Point '{p.Name}' has no value for {string.Join(", ", lacking)}");
            else kept.Add(p);
        }
        // Stryker disable once Equality : the build fails at the end anyway; returning here spares errors that follow from these
        if (errors.Count > 0) return new CollectionBuild.Invalid(definition.Id, errors);
        warnings.AddRange(derive.Warnings());

        var orders = dims.ToDictionary(d => d.Code,
            d => DimensionOrder.Of(d, kept.Select(p => p.Values[d.Code]), warnings, quiet: derive.Unmapped(d.Code)));
        // Stable: points equal in every dimension keep the source's order.
        var sorted = kept.OrderBy(p => dims.Select(d => orders[d.Code].Index(p.Values[d.Code])).ToArray(), Lexicographic.Instance).ToList();

        var levels = new List<CollectionLevel>();
        foreach (var levelDef in definition.Levels) levels.Add(BuildLevel(definition, levelDef, sorted, orders, errors));
        if (errors.Count > 0) return new CollectionBuild.Invalid(definition.Id, errors);

        var values = dims.ToDictionary(d => d.Code, d => orders[d.Code].Values);
        return new CollectionBuild.Built(new DefinedCollection(definition, levels, values), warnings);
    }

    /// <summary>A level of the points. Its errors go to <paramref name="errors"/>, which makes the whole build invalid: the level
    /// is then never used.</summary>
    private static CollectionLevel BuildLevel(CollectionDefinition definition, LevelDef levelDef, IReadOnlyList<SourcePoint> points,
        IReadOnlyDictionary<string, DimensionOrder> orders, List<string> errors)
    {
        var dims = definition.Dimensions;
        var keptDims = dims.Where(d => levelDef.Keep.Contains(d.Code)).Select(d => d.Code).ToList();
        var maxDims = dims.Where(d => levelDef.Drop.GetValueOrDefault(d.Code) == Drop.Max && !levelDef.Keep.Contains(d.Code))
            .Select(d => d.Code).ToList();
        string IdOf(SourcePoint p) => string.Join(IdSeparator, keptDims.Select(d => p.Values[d]));

        var members = new List<Member>();
        foreach (var memberPoints in points.GroupBy(IdOf, StringComparer.Ordinal))
        {
            IReadOnlyList<SourcePoint> filling = memberPoints.ToList();
            // Each Max dimension in turn keeps only the points of its highest value.
            foreach (var d in maxDims)
            {
                int top = filling.Max(p => orders[d].Rank(p.Values[d]));
                filling = filling.Where(p => orders[d].Rank(p.Values[d]) == top).ToList();
            }
            members.Add(MakeMember(definition, memberPoints.Key, filling));
        }

        members = members
            .OrderBy(m => keptDims.Select(d => orders[d].Index(m.Values[d])).ToArray(), Lexicographic.Instance)
            .ToList();

        // A key fills at most one member in a level: else taking new could not tell which member a stack is for.
        var byKey = new Dictionary<ItemKey, Member>();
        foreach (var m in members)
        foreach (var key in m.Fillers)
        {
            if (byKey.TryGetValue(key, out var other))
                errors.Add($"Level '{levelDef.Id}': {key} fills both '{other.Id}' and '{m.Id}'");
            else byKey[key] = m;
        }

        var layouts = levelDef.Layouts.Count > 0 ? levelDef.Layouts : [ImplicitLayout];
        var groups = new Dictionary<string, IReadOnlyList<MemberGroup>>();
        foreach (var layout in layouts)
        {
            var layoutErrors = CollectionChecks.LayoutOnMembers(levelDef, layout, members);
            if (layoutErrors.Count > 0) errors.AddRange(layoutErrors);
            else groups[layout.Id] = Arrange(layout, members, orders);
        }

        return new CollectionLevel(levelDef, members, layouts, byKey, groups);
    }

    private static Member MakeMember(CollectionDefinition definition, string id, IReadOnlyList<SourcePoint> points)
    {
        var values = definition.Dimensions
            .Where(d => points.Select(p => p.Values[d.Code]).Distinct().Count() == 1)
            .ToImmutableDictionary(d => d.Code, d => points[0].Values[d.Code]);

        var fillers = new List<ItemKey>();
        var stacks = new List<object>();
        foreach (var p in points)
        {
            if (fillers.Contains(p.Key)) continue;
            fillers.Add(p.Key);
            stacks.Add(p.Sample);
        }

        var shared = points
            .Select(p => p.Attributes ?? ImmutableDictionary<string, string>.Empty)
            .Aggregate((a, b) => a.Where(kv => b.TryGetValue(kv.Key, out var v) && v == kv.Value).ToImmutableDictionary())
            .ToImmutableDictionary();
        var attributes = definition.Rules
            .Where(r => r.Where.All(w => values.TryGetValue(w.Key, out var v) && w.Value.Contains(v)))
            .Aggregate(shared, (acc, r) => acc.SetItems(r.Set));

        return new Member(id, values, fillers, stacks, attributes);
    }

    private static IReadOnlyList<MemberGroup> Arrange(LayoutDef layout, IReadOnlyList<Member> members,
        IReadOnlyDictionary<string, DimensionOrder> orders)
    {
        // Members come in the level's order; OrderBy is stable, so it breaks every tie below.
        Func<Member, int[]> within = layout.Arrange switch
        {
            Arrangement.Table t => m =>
                [t.ReverseRows ? orders[t.Rows].ReverseIndex(m.Values[t.Rows]) : orders[t.Rows].Index(m.Values[t.Rows]), orders[t.Columns].Index(m.Values[t.Columns])],
            Arrangement.Shape _ => m => [m.Coordinate(Arrangement.Shape.Y)!.Value, m.Coordinate(Arrangement.Shape.X)!.Value],
            Arrangement.InOrder _ => _ => [],
            _ => throw ExhaustiveMatch.Failed(layout.Arrange),
        };
        MemberGroup GroupOf(IGrouping<string, Member> g)
        {
            // Stryker disable once Linq : a group is never empty
            var first = g.First();
            return new MemberGroup(layout.GroupBy.Select(d => first.Values[d]).ToList(), g.OrderBy(within, Lexicographic.Instance).ToList());
        }
        return members
            .GroupBy(m => string.Join("\n", layout.GroupBy.Select(d => m.Values[d])), StringComparer.Ordinal)
            .Select(GroupOf)
            .OrderBy(g => layout.GroupBy.Select((d, i) => orders[d].Index(g.Values[i])).ToArray(), Lexicographic.Instance)
            .ToList();
    }
}
