using NSubstitute;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>Bags on the ground, and the game moving less than planned (code review 28.10.2026).</summary>
public class InvoicePosterMoveTests : InvoicePosterTestBase
{
    /// <summary>A backpack on the ground holding 2 × ambush1; its slot is made when the poster opens it.</summary>
    private (IHeldBag Bag, ItemStack BagStack, Func<ItemSlotBagContent> BagSlot) BagOnTheGround()
    {
        // Assumption: the bag's slots come from GetOrCreateSlots, made in the inventory passed to it, and a changed
        // slot is written back with Store (vsapi BagInventory.cs:128#SaveSlotIntoBag, 152; vsessentialsmod CollectibleBehaviorHeldBag.cs:142#ItemSlotBagContent).
        var bag = Substitute.For<IHeldBag>();
        var backpack = game.Item("backpack");
        var ground = new BlockEntityGroundStorage();
        ground.Inventory.LateInitialize("groundstorage-test", game.Api); // in game Initialize(api) does it
        var bagStack = new ItemStack(backpack);
        ground.Inventory[0].Itemstack = bagStack;
        ItemSlotBagContent? bagSlot = null;
        bag.GetOrCreateSlots(bagStack, Arg.Any<InventoryBase>(), 0, game.World).Returns(call =>
        {
            bagSlot = new ItemSlotBagContent(call.Arg<InventoryBase>(), 0, 0, EnumItemStorageFlags.General)
            {
                Itemstack = Tapestry("ambush1", 2),
            };
            return [bagSlot];
        });
        game.Place(pos, ground);
        return (bag, bagStack, () => bagSlot!);
    }

    [Fact]
    public void Bag_on_the_ground_gives_its_items_and_saves_its_slots()
    {
        var (bag, bagStack, bagSlot) = BagOnTheGround();
        HoldInvoice(Tapestry("ambush1", 2));

        Assert.IsType<PostInvoiceResult.Posted>(Post(Poster(bag)));

        Assert.Null(bagSlot().Itemstack);
        bag.Received().Store(bagStack, bagSlot());
        Assert.Equal([(TapestryKey("ambush1"), 2)], PlayerItems());
    }

    [Fact]
    public void Bag_on_the_ground_is_saved_again_when_a_move_is_put_back()
    {
        var (bag, bagStack, bagSlot) = BagOnTheGround();
        ((RefusingSlot)playerInventory[1]).Refuses = true;
        for (int i = 2; i < 6; i++) playerInventory[i].Itemstack = new ItemStack(parchment, 1);
        HoldInvoice(Tapestry("ambush1", 2));

        Assert.Equal(PostRefusal.MoveFailed, Assert.IsType<PostInvoiceResult.Refused>(Post(Poster(bag))).Reason);

        Assert.Equal(2, bagSlot().StackSize);
        bag.Received(2).Store(bagStack, bagSlot()); // after the move and after putting it back
        Assert.Equal(invoiceItem, InvoiceSlot.Itemstack!.Collectible);
    }

    [Fact]
    public void Invoice_the_game_does_not_fully_move_changes_nothing()
    {
        var chest = new TestChest(game.Api, new ItemStack(ingot, 3));
        game.Place(pos, chest);
        ((RefusingSlot)playerInventory[1]).Refuses = true;
        for (int i = 2; i < 6; i++) playerInventory[i].Itemstack = new ItemStack(parchment, 1);
        HoldInvoice(new ItemStack(ingot, 3));
        HoldLedger(5, new ItemStack(ingot, 3));
        var invoiceBefore = InvoiceSlot.Itemstack!.ToBytes();

        var refused = Assert.IsType<PostInvoiceResult.Refused>(Post());

        Assert.Equal(PostRefusal.MoveFailed, refused.Reason);
        Assert.Equal(3, chest.Inventory[0]!.StackSize);
        Assert.Equal(invoiceBefore, InvoiceSlot.Itemstack!.ToBytes()); // the invoice is back in the hand, unchanged
        Assert.Equal((5, 1), (OffhandLedger.Sheets, OffhandLedger.Entries.Count));
        Assert.Empty(PlayerItems());
        Assert.Contains(InvoiceSlot, dirty); // only putting back touches it: the client sees the invoice again
        // A bug in the plan, worth knowing about: always in the server's log.
        game.World.Logger.Received(1).Error("[CurioCatalogue] Planned to move {0} of {1}, moved {2}", 3, "game:ingot-iron", 0);
    }

    [Fact]
    public void An_invoice_the_game_moves_in_part_is_put_back_whole()
    {
        // Slot 1 takes nothing, slot 2 takes the other line: that move is undone too.
        var chest = new TestChest(game.Api, Tapestry("a"), Tapestry("b"));
        game.Place(pos, chest);
        OnlySlot2TakesItems();
        HoldInvoice(Tapestry("a"), Tapestry("b"));
        HoldLedger(5);

        Assert.Equal(PostRefusal.MoveFailed, Assert.IsType<PostInvoiceResult.Refused>(Post()).Reason);

        Assert.Empty(PlayerItems());
        Assert.Equal([TapestryKey("a"), TapestryKey("b")], chest.Inventory.Where(s => s.Itemstack != null).Select(s => keys.KeyOf(s.Itemstack!).ToString()));
        Assert.Equal(invoiceItem, InvoiceSlot.Itemstack!.Collectible);
    }

    [Fact]
    public void Want_list_crosses_off_only_what_the_game_moved()
    {
        var chest = new TestChest(game.Api, Tapestry("a"), Tapestry("b"));
        game.Place(pos, chest);
        OnlySlot2TakesItems(); // the plan puts a into slot 1, b into slot 2
        HoldWantList("a", "b");

        var posted = Assert.IsType<PostInvoiceResult.Posted>(PostWantList());

        Assert.Equal((1, InvoiceFate.Kept, 1), (posted.Lines, posted.Fate, posted.NotFitted));
        Assert.Equal([TapestryKey("a")], store.ReadInvoice(InvoiceSlot.Itemstack!, InvoiceKind.WantList).Entries.Select(e => e.Key.ToString()));
        Assert.Equal([(TapestryKey("b"), 1)], PlayerItems());
        Assert.Equal([TapestryKey("a")], chest.Inventory.Where(s => s.Itemstack != null).Select(s => keys.KeyOf(s.Itemstack!).ToString()));
    }

    [Fact]
    public void Album_crosses_off_only_what_the_game_moved()
    {
        var chest = new TestChest(game.Api, Tapestry("a"), Tapestry("b"));
        game.Place(pos, chest);
        OnlySlot2TakesItems();
        var albumSlot = HoldAlbum(offhand, "a", "b");

        var collected = Assert.IsType<CollectResult.Collected>(Collect(albumSlot));

        Assert.Equal((1, 1, 1), (collected.Taken, collected.NotFitted, collected.MissingLeft));
        Assert.Equal([TapestryKey("a")], Missing(albumSlot)); // a stayed in the chest, so it is still missing
        Assert.Equal([(TapestryKey("b"), 1)], PlayerItems());
    }
}
