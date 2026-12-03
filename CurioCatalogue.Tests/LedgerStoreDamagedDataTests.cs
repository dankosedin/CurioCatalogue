using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>
/// Data the mod never writes but a book may carry: lines damaged by another mod, an admin's command or a bug of an old build.
/// A damaged line is dropped, never the whole book (the comments of <see cref="LedgerStore"/>).
/// </summary>
public class LedgerStoreDamagedDataTests
{
    private readonly GameWorld game = new();
    private readonly LedgerStore store;
    private readonly Block tapestry;

    public LedgerStoreDamagedDataTests()
    {
        store = new LedgerStore(new StackKeys(game.World, ["durability"]));
        tapestry = game.Block("tapestry-north");
    }

    private ItemStack Tapestry(string type)
    {
        var stack = new ItemStack(tapestry);
        stack.Attributes.SetString("type", type);
        return stack;
    }

    private static TreeAttribute Line(ItemStack? stack, int? count = null, string? id = null)
    {
        var line = new TreeAttribute();
        if (stack != null) line.SetItemstack("stack", stack);
        if (count is { } c) line.SetInt("count", c);
        if (id != null) line.SetString("id", id);
        return line;
    }

    private static ItemStack Book(TreeAttribute root)
    {
        var book = new ItemStack(new Item { Code = new AssetLocation("curiocatalogue", "book-album-normal-teal") });
        book.Attributes[LedgerStore.RootKey] = root;
        return book;
    }

    [Fact]
    public void A_ledger_drops_lines_without_an_item_or_with_no_count()
    {
        var root = new TreeAttribute();
        root["entries"] = new TreeArrayAttribute([
            Line(null, count: 2), Line(Tapestry("zero"), count: 0), Line(Tapestry("minus"), count: -1), Line(Tapestry("a"), count: 3),
        ]);

        var good = (store.ToEntry(Tapestry("a")).Key, 3);

        // A ledger would drop a count of 0 itself (Ledger.FromStored); an invoice keeps its lines as they are read.
        Assert.Equal([good], store.ReadLedger(Book(root), LedgerMode.Counts).Entries.Values.Select(e => (e.Key, e.Count)));
        Assert.Equal([good], store.ReadInvoice(Book(root), InvoiceKind.Incoming).Entries.Select(e => (e.Key, e.Count)));
    }

    [Fact]
    public void An_album_drops_collected_lines_without_an_item_or_a_member()
    {
        var root = new TreeAttribute();
        root.SetInt("v", 2);
        var album = root.GetOrAddTreeAttribute("album");
        album.SetString("id", "tapestries");
        album["collected"] = new TreeArrayAttribute([
            Line(null, id: "b"), Line(Tapestry("c")), Line(Tapestry("d"), id: ""), Line(Tapestry("a"), id: "a"),
        ]);

        var back = store.ReadAlbum(Book(root));

        Assert.Equal(["a"], back.Collected.Keys);
    }

    [Fact]
    public void A_collection_tree_without_an_id_names_no_collection()
    {
        var root = new TreeAttribute();
        root.SetInt("v", 2);
        root.GetOrAddTreeAttribute("album").SetString("level", "pieces");
        root.GetOrAddTreeAttribute("wants").SetString("level", "pieces");
        var book = Book(root);

        Assert.Equal("", store.ReadAlbum(book).CollectionId);
        Assert.Equal("", LedgerStore.ReadCollectionId(book));
        Assert.Equal("", LedgerStore.ReadWantedCollectionId(book));
    }
}
