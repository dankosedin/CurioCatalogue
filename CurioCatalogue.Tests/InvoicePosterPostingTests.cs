using NSubstitute;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>Posting an invoice: what moves, where to, and what happens to the book and the sheet.</summary>
public class InvoicePosterPostingTests : InvoicePosterTestBase
{
    [Fact]
    public void Items_move_ledger_updates_and_the_sheet_returns()
    {
        var chest = new TestChest(game.Api, Tapestry("ambush1"), Tapestry("ambush2", 3));
        game.Place(pos, chest);
        HoldInvoice(Tapestry("ambush1"), Tapestry("ambush2", 2));
        HoldLedger(5, Tapestry("ambush1"), Tapestry("ambush2", 2), Tapestry("ambush3"));

        var posted = Assert.IsType<PostInvoiceResult.Posted>(Post());

        Assert.Equal((2, 3, InvoiceFate.SheetReturned), (posted.Lines, posted.Items, posted.Fate));
        Assert.Equal((3, 1), (posted.LedgerBefore!.Value, posted.LedgerAfter!.Value));
        Assert.Null(InvoiceSlot.Itemstack); // the invoice is gone, and the hand stays free: there is room elsewhere
        Assert.Equal(6, OffhandLedger.Sheets);
        Assert.Equal([TapestryKey("ambush3")], OffhandLedger.Entries.Keys.Select(k => k.ToString()));
        Assert.Equal([(TapestryKey("ambush1"), 1), (TapestryKey("ambush2"), 2)], PlayerItems().OrderBy(i => i.Item1));
        Assert.Equal([1], chest.Inventory.Where(s => s.Itemstack != null).Select(s => s.StackSize)); // 1 × ambush2 stays
        // Every changed slot of the player is marked, so the game saves it and the client sees it.
        Assert.Superset(new HashSet<ItemSlot>([offhand, InvoiceSlot, .. PlayerSlots.Where(s => s.Itemstack != null)]), dirty.ToHashSet());
        game.World.Logger.DidNotReceiveWithAnyArgs().Error(default!, default(object[])!);
    }

    [Fact]
    public void Without_a_ledger_the_invoice_becomes_parchment_in_its_slot()
    {
        game.Place(pos, new TestChest(game.Api, Tapestry("ambush1")));
        HoldInvoice(Tapestry("ambush1"));

        var posted = Assert.IsType<PostInvoiceResult.Posted>(Post());

        Assert.Equal(InvoiceFate.Parchment, posted.Fate);
        Assert.Equal((null, null, false), (posted.LedgerBefore, posted.LedgerAfter, posted.OverLimit));
        Assert.Equal(parchment, InvoiceSlot.Itemstack!.Collectible);
    }

    [Fact]
    public void An_item_in_the_off_hand_that_is_not_a_book_is_left_alone()
    {
        game.Place(pos, new TestChest(game.Api, Tapestry("ambush1")));
        HoldInvoice(Tapestry("ambush1"));
        offhand.Itemstack = new ItemStack(ingot, 3);

        Assert.Equal(InvoiceFate.Parchment, Assert.IsType<PostInvoiceResult.Posted>(Post()).Fate);
        HoldInvoice(Tapestry("ambush1"));
        Assert.Equal(InvoiceFate.Parchment, Poster().Cancel(InvoiceSlot, offhand));

        Assert.Equal((ingot, 3), (offhand.Itemstack.Collectible, offhand.StackSize));
    }

    [Fact]
    public void A_ledger_at_its_soft_limit_after_posting_says_so()
    {
        // Ledger.Post: at or over the soft limit the player is warned (ItemInvoice).
        limits = Limits with { SoftEntryLimit = 2 };
        game.Place(pos, new TestChest(game.Api, Tapestry("a")));
        HoldInvoice(Tapestry("a"));
        HoldLedger(5, Tapestry("a"), Tapestry("b"), Tapestry("c"));

        var posted = Assert.IsType<PostInvoiceResult.Posted>(Post());

        Assert.Equal((3, 2, true), (posted.LedgerBefore!.Value, posted.LedgerAfter!.Value, posted.OverLimit));
    }

    [Fact]
    public void Ledger_full_of_sheets_is_updated_and_the_invoice_becomes_parchment()
    {
        game.Place(pos, new TestChest(game.Api, Tapestry("ambush1")));
        HoldInvoice(Tapestry("ambush1"));
        HoldLedger(32, Tapestry("ambush1"));

        var posted = Assert.IsType<PostInvoiceResult.Posted>(Post());

        Assert.Equal(InvoiceFate.Parchment, posted.Fate);
        Assert.Equal(32, OffhandLedger.Sheets);
        Assert.True(OffhandLedger.IsEmpty);
        Assert.Equal(parchment, InvoiceSlot.Itemstack!.Collectible);
    }

    [Fact]
    public void Consume_sheets_makes_the_invoice_vanish_without_a_sheet()
    {
        consumeSheets = true;
        game.Place(pos, new TestChest(game.Api, Tapestry("ambush1")));
        HoldInvoice(Tapestry("ambush1"));
        HoldLedger(5, Tapestry("ambush1"));

        var posted = Assert.IsType<PostInvoiceResult.Posted>(Post());

        Assert.Equal(InvoiceFate.Consumed, posted.Fate);
        Assert.Null(InvoiceSlot.Itemstack);
        Assert.Equal(5, OffhandLedger.Sheets);
        Assert.True(OffhandLedger.IsEmpty);
    }

    [Fact]
    public void Partial_stacks_are_taken_first()
    {
        var chest = new TestChest(game.Api, new ItemStack(ingot, 64), new ItemStack(ingot, 5));
        game.Place(pos, chest);
        HoldInvoice(new ItemStack(ingot, 5));

        Assert.IsType<PostInvoiceResult.Posted>(Post());
        Assert.Equal([64], chest.Inventory.Where(s => s.Itemstack != null).Select(s => s.StackSize));
    }

    [Fact]
    public void The_real_stacks_move_with_their_own_attributes()
    {
        // Durability is ignored for identity, but the moved stack keeps its own.
        var pickaxe = game.Item("pickaxe-iron");
        var worn = new ItemStack(pickaxe);
        worn.Attributes.SetInt("durability", 7);
        game.Place(pos, new TestChest(game.Api, worn));
        HoldInvoice(new ItemStack(pickaxe));

        Assert.IsType<PostInvoiceResult.Posted>(Post());
        Assert.Equal(7, PlayerSlots.Single(s => s.Itemstack?.Collectible == pickaxe).Itemstack!.Attributes.GetInt("durability"));
    }

    [Fact]
    public void Items_top_up_stacks_the_player_already_has()
    {
        game.Place(pos, new TestChest(game.Api, new ItemStack(ingot, 10)));
        playerInventory[3].Itemstack = new ItemStack(ingot, 60);
        HoldInvoice(new ItemStack(ingot, 10));

        Assert.IsType<PostInvoiceResult.Posted>(Post());
        Assert.Equal(64, playerInventory[3]!.StackSize);
        Assert.Equal(6, PlayerSlots.Where(s => s.Itemstack?.Collectible == ingot).Sum(s => s.StackSize) - 64);
    }

    [Fact]
    public void Items_top_up_stacks_also_when_the_invoice_leaves_its_slot()
    {
        // With a book in the off-hand the invoice's slot is free for items; the other slots keep what they hold.
        game.Place(pos, new TestChest(game.Api, new ItemStack(ingot, 10)));
        playerInventory[3].Itemstack = new ItemStack(ingot, 60);
        HoldInvoice(new ItemStack(ingot, 10));
        HoldLedger(5);

        Assert.Equal(InvoiceFate.SheetReturned, Assert.IsType<PostInvoiceResult.Posted>(Post()).Fate);
        Assert.Equal(64, playerInventory[3].StackSize);
        Assert.Equal(6, playerInventory[1].StackSize);
    }

    [Fact]
    public void Posting_an_invoice_with_an_album_in_the_off_hand_returns_the_sheet_and_keeps_its_entries()
    {
        // Decided 28.10.2026: the sheet goes back as it does when cancelling (less inventory juggling); the album still
        // changes only by taking new items (domain.md, Posting an invoice).
        game.Place(pos, new TestChest(game.Api, Tapestry("a")));
        HoldInvoice(Tapestry("a"));
        HoldAlbum(offhand, "a", "b");

        var posted = Assert.IsType<PostInvoiceResult.Posted>(Post());

        Assert.Equal((InvoiceFate.SheetReturned, (int?)null), (posted.Fate, posted.LedgerBefore));
        Assert.Equal([(TapestryKey("a"), 1)], PlayerItems()); // the invoice's slot was free for it
        Assert.Equal([TapestryKey("a"), TapestryKey("b")], Missing(offhand)); // "a" is not crossed off
        Assert.Equal(5, store.ReadAlbum(offhand.Itemstack!).Sheets);
    }

    [Fact]
    public void Posting_with_a_full_album_in_the_off_hand_makes_parchment()
    {
        game.Place(pos, new TestChest(game.Api, Tapestry("a")));
        HoldInvoice(Tapestry("a"));
        HoldAlbum(offhand, "a");
        store.WriteAlbum(offhand.Itemstack!, store.ReadAlbum(offhand.Itemstack!) with { Sheets = Limits.MaxSheets });

        var posted = Assert.IsType<PostInvoiceResult.Posted>(Post());

        Assert.Equal(InvoiceFate.Parchment, posted.Fate);
        Assert.Equal(Limits.MaxSheets, store.ReadAlbum(offhand.Itemstack!).Sheets);
    }
}
