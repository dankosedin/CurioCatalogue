using NSubstitute;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>All or nothing: a refused invoice changes nothing.</summary>
public class InvoicePosterRefusalTests : InvoicePosterTestBase
{
    [Fact]
    public void Stacks_of_one_key_the_game_would_not_merge_need_a_slot_each()
    {
        // Two ingot stacks: one key (durability ignored by the config), but the game does not merge them (code review 28.10.2026:
        // the plan put both into the one free slot, and the second move did nothing).
        var worn = new ItemStack(ingot, 3);
        worn.Attributes.SetInt("durability", 5);
        var chest = new TestChest(game.Api, worn, new ItemStack(ingot, 3));
        game.Place(pos, chest);
        for (int i = 2; i < 6; i++) playerInventory[i].Itemstack = new ItemStack(parchment, 1); // only slot 1 is free
        HoldInvoice(new ItemStack(ingot, 6));

        var refused = Assert.IsType<PostInvoiceResult.Refused>(Post());

        Assert.Equal((PostRefusal.NoRoom, 1), (refused.Reason, refused.SlotsShort));
        Assert.Equal(6, chest.Inventory.Where(s => s.Itemstack != null).Sum(s => s.StackSize));
        Assert.Empty(PlayerItems());
    }

    [Fact]
    public void Missing_items_change_nothing()
    {
        var chest = new TestChest(game.Api, Tapestry("ambush1"));
        game.Place(pos, chest);
        HoldInvoice(Tapestry("ambush1"), Tapestry("ambush2", 2));
        HoldLedger(5, Tapestry("ambush1"));

        var refused = Assert.IsType<PostInvoiceResult.Refused>(Post());

        Assert.Equal(PostRefusal.Missing, refused.Reason);
        Assert.Equal([(TapestryKey("ambush2"), 2)], refused.Lacking!.Select(e => (e.Key.ToString(), e.Count)));
        Assert.Single(chest.Inventory, s => s.Itemstack != null);
        Assert.Equal(invoiceItem, InvoiceSlot.Itemstack!.Collectible);
        Assert.Equal(5, OffhandLedger.Sheets);
        Assert.Single(OffhandLedger.Entries);
        Assert.Empty(PlayerItems());
    }

    [Fact]
    public void No_room_changes_nothing()
    {
        var chest = new TestChest(game.Api, Tapestry("a"), Tapestry("b"), Tapestry("c"));
        game.Place(pos, chest);
        for (int i = 1; i < 5; i++) playerInventory[i].Itemstack = new ItemStack(ingot, 64);
        HoldInvoice(Tapestry("a"), Tapestry("b"), Tapestry("c"));

        // One free slot (5), the invoice slot does not count: without a ledger it turns into parchment.
        var refused = Assert.IsType<PostInvoiceResult.Refused>(Post());

        Assert.Equal((PostRefusal.NoRoom, 2), (refused.Reason, refused.SlotsShort));
        Assert.Equal(3, chest.Inventory.Count(s => s.Itemstack != null));
        Assert.Equal(invoiceItem, InvoiceSlot.Itemstack!.Collectible);
    }

    [Fact]
    public void The_invoice_slot_counts_as_free_when_the_invoice_will_vanish()
    {
        game.Place(pos, new TestChest(game.Api, Tapestry("a")));
        for (int i = 1; i < 6; i++) playerInventory[i].Itemstack = new ItemStack(ingot, 64);
        HoldInvoice(Tapestry("a"));
        HoldLedger(5);

        Assert.IsType<PostInvoiceResult.Posted>(Post());
        Assert.Equal(tapestry, InvoiceSlot.Itemstack!.Collectible);
    }

    [Fact]
    public void Slots_that_may_not_hold_the_item_are_not_used()
    {
        // A seed bag slot: Agriculture only (vsapi BagInventory.cs:87#ItemSlotBagContent ItemSlotBagContent storage flags).
        var bagInventory = new InventoryGeneric(1, "testbag-1", game.Api);
        var seedSlot = new ItemSlotBagContent(bagInventory, 0, 0, EnumItemStorageFlags.Agriculture);
        game.Place(pos, new TestChest(game.Api, new ItemStack(ingot, 1)));
        HoldInvoice(new ItemStack(ingot, 1));

        var refused = Poster().Post(player, InvoiceSlot, InvoiceKind.Outgoing, pos, [InvoiceSlot, seedSlot], offhand);
        Assert.Equal(PostRefusal.NoRoom, Assert.IsType<PostInvoiceResult.Refused>(refused).Reason);
        Assert.Null(seedSlot.Itemstack);
    }

    [Fact]
    public void Without_access_nothing_happens()
    {
        var chest = new TestChest(game.Api, Tapestry("ambush1"));
        game.Place(pos, chest);
        HoldInvoice(Tapestry("ambush1"));
        locked = true;

        Assert.Equal(PostRefusal.NoAccess, Assert.IsType<PostInvoiceResult.Refused>(Post()).Reason);
        Assert.Single(chest.Inventory, s => s.Itemstack != null);
    }

    [Fact]
    public void Unsupported_container_is_refused()
    {
        game.Place(pos, new TestPerPlayerChest());
        HoldInvoice(Tapestry("ambush1"));
        Assert.Equal(PostRefusal.Unsupported, Assert.IsType<PostInvoiceResult.Refused>(Post()).Reason);
    }

    [Fact]
    public void A_blank_invoice_is_refused_and_nothing_changes()
    {
        // From the creative inventory: no lines, no data. It used to post as "0 lines" and give the book a free sheet (ROADMAP, Books).
        var chest = new TestChest(game.Api, Tapestry("ambush1", 2));
        game.Place(pos, chest);
        HoldInvoice();
        HoldLedger(5, Tapestry("ambush3"));

        Assert.Equal(PostRefusal.Blank, Assert.IsType<PostInvoiceResult.Refused>(Post()).Reason);

        Assert.Equal(invoiceItem, InvoiceSlot.Itemstack!.Collectible);
        Assert.Equal(5, OffhandLedger.Sheets);
        Assert.Equal(2, chest.Inventory.Sum(s => s.StackSize));
        Assert.Empty(PlayerItems());
    }

    [Fact]
    public void A_blank_want_list_is_refused_as_blank()
    {
        game.Place(pos, new TestChest(game.Api, Tapestry("ambush1")));
        HoldWantList();
        HoldAlbum(offhand, "a");

        Assert.Equal(PostRefusal.Blank, Assert.IsType<PostInvoiceResult.Refused>(PostWantList()).Reason);
        Assert.Equal(invoiceItem, InvoiceSlot.Itemstack!.Collectible);
        Assert.Equal(4, store.ReadAlbum(offhand.Itemstack!).Sheets);
    }

    [Fact]
    public void A_list_with_no_data_at_all_is_refused_as_blank()
    {
        // As the creative inventory and /giveitem give it: no attributes, not even an empty root (LedgerStore.ReadInvoice, root == null).
        var chest = new TestChest(game.Api, Tapestry("ambush1", 2));
        game.Place(pos, chest);
        InvoiceSlot.Itemstack = new ItemStack(invoiceItem);
        HoldLedger(5, Tapestry("ambush3"));

        Assert.Equal(PostRefusal.Blank, Assert.IsType<PostInvoiceResult.Refused>(Post()).Reason);

        Assert.Equal(invoiceItem, InvoiceSlot.Itemstack!.Collectible);
        Assert.Equal(5, OffhandLedger.Sheets);
        Assert.Equal(2, chest.Inventory.Sum(s => s.StackSize));
    }
}
