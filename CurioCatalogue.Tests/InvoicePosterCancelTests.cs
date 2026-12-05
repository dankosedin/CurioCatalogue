using NSubstitute;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>Cancelling an invoice.</summary>
public class InvoicePosterCancelTests : InvoicePosterTestBase
{
    [Fact]
    public void Cancelling_a_blank_list_gives_no_sheet_and_no_parchment()
    {
        // The other way to the free sheet that filling refuses (InvoiceFates.Cancelled).
        InvoiceSlot.Itemstack = new ItemStack(invoiceItem);
        HoldLedger(5);
        Assert.Equal(InvoiceFate.Consumed, Poster().Cancel(InvoiceSlot, offhand));
        Assert.Null(InvoiceSlot.Itemstack);
        Assert.Equal(5, OffhandLedger.Sheets);

        HoldInvoice();
        offhand.Itemstack = null;
        Assert.Equal(InvoiceFate.Consumed, Poster().Cancel(InvoiceSlot, offhand));
        Assert.Null(InvoiceSlot.Itemstack);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Cancelling_any_invoice_with_an_album_in_the_off_hand_returns_the_sheet_to_it(bool wantList)
    {
        if (wantList) HoldWantList("a");
        else HoldInvoice(Tapestry("a"));
        HoldAlbum(offhand, "a", "b");

        Assert.Equal(InvoiceFate.SheetReturned, Poster().Cancel(InvoiceSlot, offhand));

        Assert.Null(InvoiceSlot.Itemstack);
        Assert.Equal(5, store.ReadAlbum(offhand.Itemstack!).Sheets);
        Assert.Equal(2, Missing(offhand).Length); // the entries stay
    }

    [Fact]
    public void Cancel_returns_the_sheet_and_moves_nothing()
    {
        var chest = new TestChest(game.Api, Tapestry("ambush1"));
        game.Place(pos, chest);
        HoldInvoice(Tapestry("ambush1"));
        HoldLedger(5, Tapestry("ambush2"));

        Assert.Equal(InvoiceFate.SheetReturned, Poster().Cancel(InvoiceSlot, offhand));

        Assert.Null(InvoiceSlot.Itemstack);
        Assert.Equal(6, OffhandLedger.Sheets);
        Assert.Single(OffhandLedger.Entries); // entries untouched
        Assert.Single(chest.Inventory, s => s.Itemstack != null);
        Assert.Equal([offhand, InvoiceSlot], dirty);
    }

    [Fact]
    public void Cancel_without_a_ledger_or_with_a_full_one_gives_parchment()
    {
        HoldInvoice(Tapestry("ambush1"));
        Assert.Equal(InvoiceFate.Parchment, Poster().Cancel(InvoiceSlot, offhand));
        Assert.Equal(parchment, InvoiceSlot.Itemstack!.Collectible);

        HoldInvoice(Tapestry("ambush1"));
        HoldLedger(32);
        Assert.Equal(InvoiceFate.Parchment, Poster().Cancel(InvoiceSlot, offhand));
        Assert.Equal(32, OffhandLedger.Sheets);
    }

    [Fact]
    public void Cancel_with_consume_sheets_just_removes_the_invoice()
    {
        consumeSheets = true;
        HoldInvoice(Tapestry("ambush1"));
        HoldLedger(5);

        Assert.Equal(InvoiceFate.Consumed, Poster().Cancel(InvoiceSlot, offhand));
        Assert.Null(InvoiceSlot.Itemstack);
        Assert.Equal(5, OffhandLedger.Sheets);
    }
}
