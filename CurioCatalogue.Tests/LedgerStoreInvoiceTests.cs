using System.Collections.Immutable;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>Invoices and want lists.</summary>
public class LedgerStoreInvoiceTests : LedgerStoreTestBase
{
    [Fact]
    public void A_want_list_names_its_collection_cheaply_and_one_of_format_1_or_another_invoice_names_none()
    {
        // For the hints over a container: a want list of a collection switched off promises nothing (K7, W1).
        var origin = new BlockPosition(0, 0, 0);
        var wantList = new ItemStack(invoiceItem);
        store.WriteInvoice(wantList, new Invoice(InvoiceKind.WantList, [store.ToEntry(Tapestry("a")) with { Member = "a" }], 0, origin,
            new WantedFrom("tapestries", "pieces")));
        var old = new ItemStack(invoiceItem);
        store.WriteInvoice(old, new Invoice(InvoiceKind.WantList, [store.ToEntry(Tapestry("a"))], 0, origin));

        Assert.Equal("tapestries", LedgerStore.ReadWantedCollectionId(ThroughBytes(wantList)));
        Assert.Equal("", LedgerStore.ReadWantedCollectionId(old));
        Assert.Equal("", LedgerStore.ReadWantedCollectionId(new ItemStack(invoiceItem)));
    }

    [Fact]
    public void Invoice_survives_a_round_trip_and_keeps_line_order()
    {
        var invoice = new Invoice(InvoiceKind.Incoming,
            [store.ToEntry(Tapestry("b", 2)), store.ToEntry(new ItemStack(ingot, 7)), store.ToEntry(Tapestry("a"))],
            CreatedTotalDays: 123.25, Position: new BlockPosition(512000, 110, -3));

        var paper = new ItemStack(invoiceItem);
        store.WriteInvoice(paper, invoice);
        var back = store.ReadInvoice(ThroughBytes(paper), InvoiceKind.Incoming);

        Assert.Equal(InvoiceKind.Incoming, back.Kind);
        Assert.Equal(123.25, back.CreatedTotalDays);
        Assert.Equal(new BlockPosition(512000, 110, -3), back.Position);
        Assert.Equal(
            invoice.Entries.Select(e => (e.Key, e.Count)),
            back.Entries.Select(e => (e.Key, e.Count)));
        Assert.Null(back.From);
        Assert.All(back.Entries, e => Assert.Null(e.Member));
        Assert.Null(paper.Attributes.GetTreeAttribute(LedgerStore.RootKey).GetTreeAttribute("wants")); // nothing written for it
    }

    [Fact]
    public void A_want_list_keeps_its_album_level_and_the_member_of_each_line()
    {
        // Format 2 (K5): { wants: { id, level }, entries: [ { stack, count, member } ] }.
        var a = store.ToEntry(Tapestry("a")) with { Member = "pair" };
        var invoice = new Invoice(InvoiceKind.WantList, [a, store.ToEntry(Tapestry("b"))], 1, new BlockPosition(0, 0, 0),
            new WantedFrom("tapestries", "pictures"));

        var paper = new ItemStack(invoiceItem);
        store.WriteInvoice(paper, invoice);
        var back = store.ReadInvoice(ThroughBytes(paper), InvoiceKind.WantList);

        Assert.Equal(new WantedFrom("tapestries", "pictures"), back.From);
        Assert.Equal([("pair", a.Key), (null, store.ToEntry(Tapestry("b")).Key)], back.Entries.Select(e => (e.Member, e.Key)));
    }

    [Fact]
    public void A_want_list_of_format_1_reads_as_exact_lines()
    {
        // 0.1.1 wrote { v: 1?, created, pos, entries: [ { stack, count } ] }: no collection, no members (golden "want-list", U6).
        var paper = new ItemStack(invoiceItem);
        var root = new TreeAttribute();
        root.SetDouble("created", 3);
        var line = new TreeAttribute();
        line.SetItemstack("stack", Tapestry("a"));
        line.SetInt("count", 1);
        root["entries"] = new TreeArrayAttribute([line]);
        paper.Attributes[LedgerStore.RootKey] = root;

        var back = store.ReadInvoice(ThroughBytes(paper), InvoiceKind.WantList);

        Assert.Null(back.From);
        Assert.Null(store.LevelOf(back));
        Assert.Equal([(null, store.ToEntry(Tapestry("a")).Key)], back.Entries.Select(e => (e.Member, e.Key)));
    }
}
