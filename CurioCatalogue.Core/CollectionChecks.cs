using System.Collections.Generic;
using System.Linq;
using ExhaustiveMatching;

namespace CurioCatalogue.Core;

/// <summary>
/// What makes a collection definition unusable (docs/decisions.md, Collections): the checks of the definition itself, before
/// any point is read, and of a layout on the members a level got. <see cref="DefinedCollection.Build"/> runs both.
/// </summary>
public static class CollectionChecks
{
    /// <summary>What can be checked before any point is read: the errors that make the definition itself unusable, whatever the
    /// game has. The adapters' reader calls it too, so a definition it calls good is one the core accepts.</summary>
    public static List<string> Definition(CollectionDefinition def)
    {
        var errors = new List<string>();
        var codes = def.Dimensions.Select(d => d.Code).ToList();
        var known = codes.ToHashSet();

        if (codes.Count == 0) errors.Add("No dimensions");
        foreach (var dup in codes.GroupBy(c => c).Where(g => g.Count() > 1)) errors.Add($"Dimension '{dup.Key}' is defined twice");
        foreach (var d in def.Dimensions)
        foreach (var dup in d.Values.GroupBy(v => v).Where(g => g.Count() > 1))
            errors.Add($"Dimension '{d.Code}' lists '{dup.Key}' twice");
        errors.AddRange(Derived(def.Dimensions));

        if (def.Levels.Count == 0) errors.Add("No levels");
        foreach (var dup in def.Levels.GroupBy(l => l.Id).Where(g => g.Count() > 1)) errors.Add($"Level '{dup.Key}' is defined twice");

        foreach (var level in def.Levels)
        {
            string at = $"Level '{level.Id}'";
            // An album with no level stores "": a level with that id would read as none chosen.
            if (string.IsNullOrEmpty(level.Id)) errors.Add("A level has an empty id");
            if (level.Keep.Count == 0) errors.Add($"{at} keeps no dimension");
            // Max needs an order to find the highest; without a list it would be the order of the source's points, which for
            // variants follows the world's item ids.
            foreach (var d in def.Dimensions.Where(d => d.Values.Count == 0 && level.Drop.GetValueOrDefault(d.Code) == Drop.Max && !level.Keep.Contains(d.Code)))
                errors.Add($"{at} drops '{d.Code}' as max, but the dimension lists no values to tell the highest");
            foreach (var d in level.Keep.Concat(level.Drop.Keys).Where(d => !known.Contains(d)).Distinct())
                errors.Add($"{at} names an unknown dimension '{d}'");
            foreach (var d in level.Keep.Where(level.Drop.ContainsKey)) errors.Add($"{at} both keeps and drops '{d}'");
            // A derived dimension whose source the level keeps has one value per member already: nothing to say of it.
            foreach (var d in codes.Where(c => !level.Keep.Contains(c) && !level.Drop.ContainsKey(c) && !FollowsFromKept(def.Dimensions, level, c)))
                errors.Add($"{at} neither keeps nor drops '{d}' (say any or max)");

            foreach (var dup in level.Layouts.GroupBy(l => l.Id).Where(g => g.Count() > 1))
                errors.Add($"{at}: layout '{dup.Key}' is defined twice");
            foreach (var layout in level.Layouts)
            foreach (var d in LayoutDimensions(layout).Where(d => !known.Contains(d)).Distinct())
                errors.Add($"{at}, layout '{layout.Id}': unknown dimension '{d}'");
        }

        foreach (var rule in def.Rules)
        foreach (var d in rule.Where.Keys.Where(d => !known.Contains(d)))
            errors.Add($"A rule names an unknown dimension '{d}'");

        return errors;
    }

    /// <summary>A derived dimension names an earlier dimension and a map, and a source value is in at most one entry of the map:
    /// else a point's value would be the definition's order of entries, a silent choice.</summary>
    private static IEnumerable<string> Derived(IReadOnlyList<DimensionDef> dims)
    {
        for (int i = 0; i < dims.Count; i++)
        {
            var d = dims[i];
            string at = $"Dimension '{d.Code}'";
            if (d.From == null)
            {
                if (d.Map != null) yield return $"{at} has a map but derives from no dimension (from)";
                continue;
            }
            int source = dims.Select(x => x.Code).ToList().IndexOf(d.From);
            if (source < 0) yield return $"{at} derives from an unknown dimension '{d.From}'";
            else if (source >= i) yield return $"{at} derives from '{d.From}', which does not come before it";
            if (d.Map == null) { yield return $"{at} derives from '{d.From}' but has no map"; continue; }
            foreach (var dup in d.Map.SelectMany(e => e.Value.Select(v => (source: v, value: e.Key)))
                         .GroupBy(p => p.source).Where(g => g.Count() > 1))
                yield return $"{at} maps '{dup.Key}' of '{d.From}' more than once ({string.Join(", ", dup.Select(p => p.value))})";
        }
    }

    /// <summary>A derived dimension whose source the level keeps, or whose source follows so from a kept one (a family from a
    /// species from a kept type). Only an earlier source is followed, so a bad definition cannot loop.</summary>
    private static bool FollowsFromKept(IReadOnlyList<DimensionDef> dims, LevelDef level, string code)
    {
        int i = dims.Select(x => x.Code).ToList().IndexOf(code);
        var d = dims[i];
        if (d.From == null) return false;
        int source = dims.Select(x => x.Code).ToList().IndexOf(d.From);
        return source >= 0 && source < i && (level.Keep.Contains(d.From) || FollowsFromKept(dims, level, d.From));
    }

    /// <summary>A layout groups and arranges by values each member must have, and a shape needs integer x and y.</summary>
    internal static List<string> LayoutOnMembers(LevelDef level, LayoutDef layout, IReadOnlyList<Member> members)
    {
        var errors = new List<string>();
        string at = $"Level '{level.Id}', layout '{layout.Id}'";
        foreach (var d in LayoutDimensions(layout).Distinct())
        {
            var without = members.Where(m => !m.Values.ContainsKey(d)).Select(m => m.Id).ToList();
            if (without.Count > 0) errors.Add($"{at}: '{d}' is not one value in members {string.Join(", ", without.Take(5))}");
        }
        if (layout.Arrange is Arrangement.Table table && errors.Count == 0)
        {
            // Two members of one group in one cell: only the first could be seen or hovered, so the table must tell them apart.
            foreach (var group in members.GroupBy(m => string.Join("\n", layout.GroupBy.Select(d => m.Values[d]))))
            {
                var twins = group.GroupBy(m => (m.Values[table.Rows], m.Values[table.Columns])).FirstOrDefault(c => c.Count() > 1);
                if (twins == null) continue;
                errors.Add($"{at}: members {string.Join(", ", twins.Take(5).Select(m => m.Id))} fall into one cell of the table "
                    + $"'{table.Rows}' x '{table.Columns}'; group or arrange by the dimensions that tell them apart");
                break;
            }
        }
        if (layout.Arrange is Arrangement.Shape)
        {
            var without = members
                .Where(m => m.Coordinate(Arrangement.Shape.X) is null || m.Coordinate(Arrangement.Shape.Y) is null)
                .Select(m => m.Id).ToList();
            if (without.Count > 0) errors.Add($"{at}: no integer x and y in members {string.Join(", ", without.Take(5))}");
            // Coordinates count from 1 (a piece's digits): AlbumPages makes a line for each from 1 up.
            var below = members
                .Where(m => m.Coordinate(Arrangement.Shape.X) is < 1 || m.Coordinate(Arrangement.Shape.Y) is < 1)
                .Select(m => m.Id).ToList();
            if (below.Count > 0) errors.Add($"{at}: x and y count from 1, not in members {string.Join(", ", below.Take(5))}");
        }
        return errors;
    }

    private static IEnumerable<string> LayoutDimensions(LayoutDef layout)
    {
        IEnumerable<string> arranged = layout.Arrange switch
        {
            Arrangement.Table t => [t.Rows, t.Columns],
            Arrangement.Shape _ => [],
            Arrangement.InOrder _ => [],
            _ => throw ExhaustiveMatch.Failed(layout.Arrange),
        };
        return layout.GroupBy.Concat(arranged);
    }
}
