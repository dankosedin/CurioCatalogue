using System;
using System.Collections.Generic;
using System.Linq;

namespace CurioCatalogue.Core;

/// <summary>One level of a built collection: its members, the member a key fills, groups and order per layout, progress.</summary>
public sealed class CollectionLevel
{
    public LevelDef Definition { get; }
    public string Id => Definition.Id;

    /// <summary>In the level's order: by the kept dimensions, each in its own order, in the order of the definition's dimensions.</summary>
    public IReadOnlyList<Member> Members { get; }

    /// <summary>The layouts; the first is the default.</summary>
    public IReadOnlyList<LayoutDef> Layouts { get; }

    public LayoutDef DefaultLayout => Layouts[0];

    private readonly IReadOnlyDictionary<string, Member> byId;
    private readonly IReadOnlyDictionary<ItemKey, Member> byKey;
    private readonly IReadOnlyDictionary<string, IReadOnlyList<MemberGroup>> groups;

    internal CollectionLevel(LevelDef definition, IReadOnlyList<Member> members, IReadOnlyList<LayoutDef> layouts,
        IReadOnlyDictionary<ItemKey, Member> byKey, IReadOnlyDictionary<string, IReadOnlyList<MemberGroup>> groups)
    {
        Definition = definition;
        Members = members;
        Layouts = layouts;
        this.byKey = byKey;
        this.groups = groups;
        byId = members.ToDictionary(m => m.Id);
    }

    public Member? Find(string id) => byId.GetValueOrDefault(id);

    /// <summary>The member this key fills, if any: at most one in a level (checked when the collection is built).</summary>
    public Member? MemberOf(ItemKey key) => byKey.GetValueOrDefault(key);

    /// <summary>The groups of a layout of this level, in order.</summary>
    public IReadOnlyList<MemberGroup> Groups(LayoutDef layout) =>
        groups.TryGetValue(layout.Id, out var g) ? g : throw new ArgumentException($"Layout '{layout.Id}' is not one of level '{Id}'");

    /// <summary>The members in the default layout's order, group by group: the order of taking new, so that taking part of a
    /// list brings whole groups (domain.md, Albums and collections).</summary>
    // Stryker disable once Assignment : a cache; computed again it is the same list
    public IReadOnlyList<Member> Order => order ??= Groups(DefaultLayout).SelectMany(g => g.Members).ToList();

    private IReadOnlyList<Member>? order;

    /// <summary>Progress of an album that collected these members; ids the level does not have are not counted.</summary>
    public LevelProgress Progress(IEnumerable<string> collectedIds)
    {
        var collected = collectedIds.Where(byId.ContainsKey).ToHashSet();
        var defaultGroups = Groups(DefaultLayout);
        return new LevelProgress(collected.Count, Members.Count, defaultGroups.Count(g => g.IsComplete(collected)), defaultGroups.Count);
    }
}
