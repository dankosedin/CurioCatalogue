using System.Collections.Immutable;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>Ledgers and their entries.</summary>
public class LedgerStoreLedgerTests : LedgerStoreTestBase
{
    [Fact]
    public void Container_slot_becomes_an_entry_with_a_single_item_sample()
    {
        var slot = Tapestry("ambush1", 5);
        var entry = store.ToEntry(slot);

        Assert.Equal(5, entry.Count);
        var sample = Assert.IsType<ItemStack>(entry.Sample);
        Assert.Equal(1, sample.StackSize);
        Assert.Equal(5, slot.StackSize); // the container's stack is untouched
    }

    [Fact]
    public void Ledger_survives_a_round_trip_through_bytes()
    {
        var ledger = Ledger.FromStored(LedgerMode.Counts, 27,
            [store.ToEntry(Tapestry("ambush1", 2)), store.ToEntry(Tapestry("salvation11")), store.ToEntry(new ItemStack(ingot, 40))],
            name: "Tapestries");

        var book = new ItemStack(ledgerItem);
        store.WriteLedger(book, ledger);
        var back = store.ReadLedger(ThroughBytes(book), LedgerMode.Counts);

        Assert.Equal(27, back.Sheets);
        Assert.Equal("Tapestries", back.Name);
        Assert.Equal(Lines(ledger.Entries.Values), Lines(back.Entries.Values));
        Assert.All(back.Entries.Values, e => Assert.IsType<ItemStack>(e.Sample));
    }

    [Fact]
    public void Ordinary_ledger_has_no_name()
    {
        var book = new ItemStack(ledgerItem);
        store.WriteLedger(book, Ledger.Empty(LedgerMode.Types, 8));
        var back = store.ReadLedger(ThroughBytes(book), LedgerMode.Types);

        Assert.Equal("", back.Name);
        Assert.True(back.IsEmpty);
        Assert.Null(book.Attributes.GetTreeAttribute(LedgerStore.RootKey)["name"]); // not even an empty one
    }

    [Fact]
    public void The_name_and_the_collection_id_read_cheaply()
    {
        // For the item's name shown every frame: no entries read.
        var album = AlbumItem();
        store.WriteAlbum(album, new Album("tapestries", null, Album.NoneCollected, [], 3, "Мої гобелени"));
        var unnamed = new ItemStack(ledgerItem);
        store.WriteLedger(unnamed, Ledger.Empty(LedgerMode.Types, 8));
        var blank = new ItemStack(ledgerItem);

        Assert.Equal(("Мої гобелени", "tapestries"), (LedgerStore.ReadName(ThroughBytes(album)), LedgerStore.ReadCollectionId(ThroughBytes(album))));
        Assert.Equal(("", ""), (LedgerStore.ReadName(unnamed), LedgerStore.ReadCollectionId(unnamed)));
        Assert.Equal(("", ""), (LedgerStore.ReadName(blank), LedgerStore.ReadCollectionId(blank)));
    }

    [Fact]
    public void An_album_is_not_read_as_a_ledger()
    {
        Assert.Throws<ArgumentException>(() => store.ReadLedger(AlbumItem(), LedgerMode.Album));
    }

    [Fact]
    public void Same_ledger_always_gives_the_same_bytes()
    {
        var a = Tapestry("a");
        var b = Tapestry("b");
        var one = Ledger.FromStored(LedgerMode.Types, 1, [store.ToEntry(a), store.ToEntry(b)]);
        var other = Ledger.FromStored(LedgerMode.Types, 1, [store.ToEntry(b), store.ToEntry(a)]);

        var bookOne = new ItemStack(ledgerItem);
        var bookOther = new ItemStack(ledgerItem);
        store.WriteLedger(bookOne, one);
        store.WriteLedger(bookOther, other);

        Assert.Equal(bookOne.ToBytes(), bookOther.ToBytes());
    }

    [Fact]
    public void Numbers_from_json_read_although_they_are_longs()
    {
        // Assumption: JSON integers become LongAttribute in item attributes (vsapi JsonObject.cs:376#GetInt, JsonObject.cs:426#LongAttribute).
        var book = new ItemStack(ledgerItem);
        book.Attributes.GetOrAddTreeAttribute(LedgerStore.RootKey).SetLong("sheets", 8);
        Assert.Equal(8, store.ReadLedger(book, LedgerMode.Types).Sheets);
    }

    [Fact]
    public void Item_without_our_data_reads_as_an_empty_ledger()
    {
        // E.g. a ledger taken from the creative inventory.
        var back = store.ReadLedger(new ItemStack(ledgerItem), LedgerMode.Types);
        Assert.True(back.IsEmpty);
        Assert.Equal(0, back.Sheets);
    }

    [Fact]
    public void Writing_replaces_the_old_data()
    {
        var book = new ItemStack(ledgerItem);
        store.WriteLedger(book, Ledger.FromStored(LedgerMode.Types, 3, [store.ToEntry(Tapestry("a"))]));
        store.WriteLedger(book, Ledger.Empty(LedgerMode.Types, 2));

        var back = store.ReadLedger(book, LedgerMode.Types);
        Assert.True(back.IsEmpty);
        Assert.Equal(2, back.Sheets);
    }

    [Fact]
    public void Changed_ignored_attributes_merge_entries_on_read()
    {
        // Written while "durability" counted, read with it ignored: two pickaxes become one item.
        var pickaxe = game.Item("pickaxe-iron");
        var fresh = new ItemStack(pickaxe);
        var worn = new ItemStack(pickaxe);
        worn.Attributes.SetInt("durability", 3);

        var strict = new LedgerStore(new StackKeys(game.World, []));
        var book = new ItemStack(ledgerItem);
        strict.WriteLedger(book, Ledger.FromStored(LedgerMode.Counts, 0, [strict.ToEntry(fresh), strict.ToEntry(worn)]));
        Assert.Equal(2, strict.ReadLedger(book, LedgerMode.Counts).Entries.Count);

        var back = store.ReadLedger(ThroughBytes(book), LedgerMode.Counts);
        Assert.Equal([("item:game:pickaxe-iron", 2)], Lines(back.Entries.Values));
    }

    [Fact]
    public void Entry_of_a_removed_mod_is_kept()
    {
        var book = new ItemStack(ledgerItem);
        var gone = new ItemStack { Class = EnumItemClass.Item, Id = 999, StackSize = 1 };
        store.WriteLedger(book, Ledger.FromStored(LedgerMode.Types, 0, [store.ToEntry(gone)]));

        var back = store.ReadLedger(ThroughBytes(book), LedgerMode.Types);
        Assert.Equal([("item:#999", 1)], Lines(back.Entries.Values));
    }

    [Fact]
    public void Ledger_read_back_still_compares_with_container_items()
    {
        // The point of it all: keys from a stored ledger match keys of fresh stacks in a chest.
        var book = new ItemStack(ledgerItem);
        store.WriteLedger(book, Ledger.FromStored(LedgerMode.Types, 1, [store.ToEntry(Tapestry("ambush1"))]));
        var ledger = store.ReadLedger(ThroughBytes(book), LedgerMode.Types);

        var result = ledger.CreateInvoice(InvoiceKind.Incoming,
            [store.ToEntry(Tapestry("ambush1", 2)), store.ToEntry(Tapestry("ambush2"))],
            new LedgerLimits(32, 500), 0, new BlockPosition(0, 0, 0));

        var created = Assert.IsType<CreateInvoiceResult.Created>(result);
        Assert.Equal([("block:game:tapestry-north{\"type\":\"ambush2\"}", 1)], Lines(created.Invoice.Entries));
    }
}
