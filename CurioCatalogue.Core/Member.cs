using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ExhaustiveMatching;

namespace CurioCatalogue.Core;

/// <summary>
/// A member of a level: a point in the kept dimensions (docs/decisions.md, Collections).
/// </summary>
/// <param name="Id">Made of the kept dimensions' values (<see cref="CollectionDefinition"/>); what albums store.</param>
/// <param name="Values">Its value in every dimension on which all its points agree: the kept ones always, and a dimension the
/// source derives from a kept one (a piece's picture).</param>
/// <param name="Fillers">The item keys that fill it: one, or any of several (a seashell type in any colour), in the
/// dimensions' order.</param>
/// <param name="Stacks">What to show: one sample per filler, in the same order (the album cycles through them).</param>
/// <param name="Attributes">The source's attributes that all its points share (a piece's x and y), then the definition's rules.</param>
public sealed record Member(
    string Id,
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyList<ItemKey> Fillers,
    IReadOnlyList<object> Stacks,
    IReadOnlyDictionary<string, string> Attributes)
{
    /// <summary>The attribute naming a flat image the album draws in place of the stack (a tapestry piece's own texture, so
    /// that the pieces side by side make the picture; album view, A2, "What the view needs", 5): an asset location.</summary>
    public const string FlatTexture = "texture";

    /// <summary>Its integer attribute (a piece's x or y), the same in every culture; null when it has none.</summary>
    internal int? Coordinate(string attribute) =>
        Attributes.TryGetValue(attribute, out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v)
            ? v : null;
}

/// <summary>A group of a layout: its values in the layout's grouping dimensions (none for a layout without groups) and its
/// members in the layout's order.</summary>
public sealed record MemberGroup(IReadOnlyList<string> Values, IReadOnlyList<Member> Members)
{
    public bool IsComplete(IReadOnlySet<string> collectedIds) => Members.All(m => collectedIds.Contains(m.Id));

    /// <summary>How many of its members are collected: the "21/34" in its heading.</summary>
    public int CollectedCount(IReadOnlySet<string> collectedIds) => Members.Count(m => collectedIds.Contains(m.Id));
}

/// <summary>How far an album is at a level: members, and whole groups of the default layout (tapestry pictures).</summary>
public sealed record LevelProgress(int Collected, int Total, int GroupsComplete, int GroupsTotal);

/// <summary>What building a collection gave: the collection with warnings for the log, or why the definition cannot be used.
/// One bad definition (a mod's, or a wrong patch) leaves the other collections working.</summary>
[Closed(typeof(CollectionBuild.Built), typeof(CollectionBuild.Invalid))]
public abstract record CollectionBuild
{
    public sealed record Built(DefinedCollection Collection, IReadOnlyList<string> Warnings) : CollectionBuild;

    public sealed record Invalid(string Id, IReadOnlyList<string> Errors) : CollectionBuild;
}
