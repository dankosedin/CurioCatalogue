using System.Collections.Immutable;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>The format version.</summary>
public class LedgerStoreVersionTests : LedgerStoreTestBase
{
    [Fact]
    public void Each_kind_is_written_with_the_oldest_version_of_its_layout()
    {
        // H6 of K7: 0.2 changed only albums and want lists; the rest stays version 1, which 0.1.1 still reads (U12).
        int V(ItemStack stack) => stack.Attributes.GetTreeAttribute(LedgerStore.RootKey).GetAsInt("v");
        var origin = new BlockPosition(0, 0, 0);
        var ledger = new ItemStack(ledgerItem);
        store.WriteLedger(ledger, Ledger.Empty(LedgerMode.Types, 2));
        var bill = new ItemStack(ledgerItem);
        store.WriteLedger(bill, Ledger.Empty(LedgerMode.Counts, 2));
        var intake = new ItemStack(invoiceItem);
        store.WriteInvoice(intake, new Invoice(InvoiceKind.Incoming, [], 0, origin));
        var oldWantList = new ItemStack(invoiceItem);
        store.WriteInvoice(oldWantList, new Invoice(InvoiceKind.WantList, [store.ToEntry(Tapestry("a"))], 0, origin));
        var album = AlbumItem();
        store.WriteAlbum(album, new Album("tapestries", null, Album.NoneCollected, [], 3));
        var wantList = new ItemStack(invoiceItem);
        store.WriteInvoice(wantList, new Invoice(InvoiceKind.WantList, [store.ToEntry(Tapestry("a")) with { Member = "a" }], 0, origin,
            new WantedFrom("tapestries", "pieces")));

        Assert.Equal([1, 1, 1, 1], new[] { ledger, bill, intake, oldWantList }.Select(V));
        Assert.Equal([LedgerStore.Version, LedgerStore.Version], new[] { album, wantList }.Select(V));
    }

    [Fact]
    public void Only_data_of_a_newer_version_is_newer()
    {
        var current = new ItemStack(ledgerItem);
        store.WriteLedger(current, Ledger.Empty(LedgerMode.Types, 2));
        var unversioned = new ItemStack(ledgerItem); // before versions, or without our data at all
        unversioned.Attributes.GetOrAddTreeAttribute(LedgerStore.RootKey).SetInt("sheets", 2);
        var newest = AlbumItem(); // the newest version this build writes
        store.WriteAlbum(newest, new Album("tapestries", null, Album.NoneCollected, [], 3));
        var newer = current.Clone();
        newer.Attributes.GetTreeAttribute(LedgerStore.RootKey).SetInt("v", LedgerStore.Version + 1);

        Assert.False(LedgerStore.IsNewer(current));
        Assert.False(LedgerStore.IsNewer(newest));
        Assert.False(LedgerStore.IsNewer(unversioned));
        Assert.False(LedgerStore.IsNewer(new ItemStack(ledgerItem)));
        Assert.False(LedgerStore.IsNewer(null));
        Assert.True(LedgerStore.IsNewer(ThroughBytes(newer)));
    }
}
