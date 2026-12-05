using System.Collections.Immutable;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>What the tests of the store share: the items, the stacks, the round trip through bytes.</summary>
public abstract class LedgerStoreTestBase
{
    private protected readonly GameWorld game = new();

    protected readonly LedgerStore store;
    protected readonly Item ledgerItem;
    protected readonly Item invoiceItem;
    protected readonly Block tapestry;
    protected readonly Item ingot;

    protected LedgerStoreTestBase()
    {
        store = new LedgerStore(new StackKeys(game.World, ["durability"]));
        ledgerItem = game.Item("curiocatalogue:book-materials-normal-teal");
        invoiceItem = game.Item("curiocatalogue:invoice-incoming");
        tapestry = game.Block("tapestry-north");
        ingot = game.Item("ingot-iron");
    }

    protected ItemStack Tapestry(string type, int size = 1)
    {
        var stack = new ItemStack(tapestry, size);
        stack.Attributes.SetString("type", type);
        return stack;
    }

    // Saving a world (or sending an item to a client) writes the stack as bytes; read it back like the game does.
    protected static ItemStack ThroughBytes(ItemStack stack) => new(stack.ToBytes());

    protected static (string, int)[] Lines(IEnumerable<Entry> entries) =>
        entries.Select(e => (e.Key.ToString(), e.Count)).OrderBy(l => l.Item1).ToArray();

    protected Item? albumItem;

    protected ItemStack AlbumItem() => new(albumItem ??= game.Item("curiocatalogue:book-album-normal-teal", new ItemLedger()));
}
