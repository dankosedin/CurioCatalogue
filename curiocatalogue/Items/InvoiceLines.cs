using System.Collections.Generic;
using System.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue;

/// <summary>How an invoice's lines read: their names and the stacks they show, for the tooltip, the windows and the messages.</summary>
public static class InvoiceLines
{
    /// <summary>
    /// What a want list's line names: its member by its values ("Native copper, any rock", <see cref="MemberNames.NameOr"/>), or
    /// with no value named the item it shows and what it leaves free. The item alone for a line of format 1 or of a collection the
    /// game does not have: the line then wants exactly that item.
    /// </summary>
    internal static string LineName((DefinedCollection Collection, CollectionLevel Level)? wantedIn, Entry line, CollectionSource? source)
    {
        string itemName = NameOf((ItemStack)line.Sample);
        return Wanted(wantedIn, line) is var (collection, level, member) ? MemberNames.NameOr(collection, level, member, itemName, source) : itemName;
    }

    /// <summary>What a want list's slot says under the item's own text in the window: its member's name, or with no value named
    /// only what it leaves free ("any of 3 kinds"); null when neither (and as <see cref="LineName"/>).</summary>
    internal static string? SlotLine((DefinedCollection Collection, CollectionLevel Level)? wantedIn, Entry line, CollectionSource? source) =>
        Wanted(wantedIn, line) is var (collection, level, member)
            ? MemberNames.Name(collection, level, member, source) ?? MemberNames.Freedom(collection, level, member)
            : null;

    /// <summary>What a want list's slot shows in the window, in turn (L7 of the album polish plan): its member's items, the line's
    /// own first (the want list is made with the member's first, <see cref="Album.MakeWantList"/>); one stack, the line's own, when
    /// the member has one item or the line names none. An item of a removed mod is left out: it cannot be drawn. Stack sizes are
    /// the window's to set.</summary>
    public static IReadOnlyList<ItemStack> SlotStacks((DefinedCollection Collection, CollectionLevel Level)? wantedIn, Entry line)
    {
        var stacks = Wanted(wantedIn, line) is var (_, _, member)
            ? member.Stacks.OfType<ItemStack>().Where(s => s.Collectible != null).ToList()
            : [];
        return stacks.Count > 1 ? stacks : [(ItemStack)line.Sample];
    }

    private static (DefinedCollection, CollectionLevel, Member)? Wanted((DefinedCollection Collection, CollectionLevel Level)? wantedIn, Entry line) =>
        line.Member == null || wantedIn is not var (collection, level) || level.Find(line.Member) is not { } member
            ? null : (collection, level, member);

    // An item of a removed mod has no block or item to ask for a name.
    internal static string NameOf(ItemStack stack) =>
        stack.Collectible == null ? Lang.Get("curiocatalogue:unknown-item", stack.Id) : stack.GetName();
}
