using NSubstitute;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>An album taking new items straight away (domain.md, Albums and collections).</summary>
public class InvoicePosterAlbumTests : InvoicePosterTestBase
{
    [Fact]
    public void Album_remembers_the_item_that_filled_each_member()
    {
        var chest = new TestChest(game.Api, Tapestry("a", 2), Tapestry("b"));
        game.Place(pos, chest);
        var albumSlot = HoldAlbum(InvoiceSlot, "a", "b", "c");

        Assert.IsType<CollectResult.Collected>(Collect(albumSlot));

        var album = store.ReadAlbum(albumSlot.Itemstack!);
        Assert.Equal(["a", "b"], album.Collected.Keys);
        var filled = Assert.IsType<ItemStack>(album.Collected["a"].Stack);
        Assert.Equal((TapestryKey("a"), 1), (keys.KeyOf(filled).ToString(), filled.StackSize));
    }

    [Fact]
    public void Album_remembers_the_stack_the_item_was_taken_from()
    {
        // One key (the config ignores durability) in two stacks: the smaller is taken first (Transfer), not the first one.
        var first = Tapestry("a", 3);
        first.Attributes.SetInt("durability", 5);
        var smaller = Tapestry("a");
        smaller.Attributes.SetInt("durability", 7);
        game.Place(pos, new TestChest(game.Api, first, smaller));
        var albumSlot = HoldAlbum(InvoiceSlot, "a");

        Assert.IsType<CollectResult.Collected>(Collect(albumSlot));

        var filled = Assert.IsType<ItemStack>(store.ReadAlbum(albumSlot.Itemstack!).Collected["a"].Stack);
        Assert.Equal(7, filled.Attributes.GetInt("durability"));
    }

    [Fact]
    public void A_member_of_several_items_is_taken_once_by_whichever_the_container_has()
    {
        // One member "pair", filled by the tapestry "x" or "y": the chest has both, the album takes one, the first in the member's
        // order, and remembers it.
        var chest = new TestChest(game.Api, Tapestry("y"), Tapestry("x"));
        game.Place(pos, chest);
        var albumSlot = HoldAlbumOf(InvoiceSlot, Pair());

        var collected = Assert.IsType<CollectResult.Collected>(Collect(albumSlot));

        Assert.Equal((1, 0), (collected.Taken, collected.MissingLeft));
        Assert.Equal([(TapestryKey("x"), 1)], PlayerItems());
        Assert.Equal(TapestryKey("x"), store.ReadAlbum(albumSlot.Itemstack!).Collected["pair"].Key.ToString());
    }

    [Fact]
    public void A_member_of_several_items_takes_the_one_there_is_room_for()
    {
        // A5 of the collections core's code review: "x" comes first in the member's order but has no room; "y" tops up a stack.
        var chest = new TestChest(game.Api, Tapestry("x"), Tapestry("y"));
        game.Place(pos, chest);
        var albumSlot = HoldAlbumOf(InvoiceSlot, Pair());
        RoomOnlyForY();

        var collected = Assert.IsType<CollectResult.Collected>(Collect(albumSlot));

        Assert.Equal((1, 0, 0), (collected.Taken, collected.NotFitted, collected.MissingLeft));
        Assert.Equal((TapestryKey("y"), 2), (keys.KeyOf(playerInventory[2].Itemstack!).ToString(), playerInventory[2].StackSize));
        Assert.Equal(TapestryKey("y"), store.ReadAlbum(albumSlot.Itemstack!).Collected["pair"].Key.ToString());
    }

    [Fact]
    public void Album_of_a_collection_the_game_lacks_or_with_no_level_takes_nothing()
    {
        var chest = new TestChest(game.Api, Tapestry("a"));
        game.Place(pos, chest);
        var albumSlot = HoldAlbum(InvoiceSlot, "a");

        HoldAlbumOf(albumSlot, TestCollections.TwoLevels(keys, t => Tapestry(t), "a"));
        Assert.Null(store.ReadAlbum(albumSlot.Itemstack!).Level);
        Assert.Equal(AlbumRefusal.NoLevel, Assert.IsType<CollectResult.AlbumRefused>(Collect(albumSlot)).Reason);

        collection = null;
        Assert.Equal(AlbumRefusal.NoCollection, Assert.IsType<CollectResult.AlbumRefused>(Collect(albumSlot)).Reason);
        Assert.Single(chest.Inventory, s => s.Itemstack != null);
        Assert.Empty(PlayerItems());
    }

    [Fact]
    public void Album_of_a_collection_switched_off_takes_nothing_and_says_so_apart_from_unknown()
    {
        var chest = new TestChest(game.Api, Tapestry("a"));
        game.Place(pos, chest);
        var albumSlot = HoldAlbum(InvoiceSlot, "a");

        disabled = true;

        Assert.Equal(AlbumRefusal.Disabled, Assert.IsType<CollectResult.AlbumRefused>(Collect(albumSlot)).Reason);
        Assert.Single(chest.Inventory, s => s.Itemstack != null);
        Assert.Empty(PlayerItems());
        // The record of what was collected stays: switched on again, the album works as before.
        disabled = false;
        Assert.IsType<CollectResult.Collected>(Collect(albumSlot));
    }

    [Fact]
    public void Album_takes_one_of_each_new_item_and_crosses_them_off()
    {
        var chest = new TestChest(game.Api, Tapestry("a", 3), Tapestry("b"), new ItemStack(ingot, 5));
        game.Place(pos, chest);
        var albumSlot = HoldAlbum(InvoiceSlot, "a", "b", "c"); // in the main hand

        var collected = Assert.IsType<CollectResult.Collected>(Collect(albumSlot));

        Assert.Equal((2, 0, 1), (collected.Taken, collected.NotFitted, collected.MissingLeft));
        Assert.Equal([(TapestryKey("a"), 1), (TapestryKey("b"), 1)], PlayerItems().OrderBy(i => i.Item1));
        Assert.Equal([TapestryKey("c")], Missing(albumSlot));
        Assert.Equal(4, store.ReadAlbum(albumSlot.Itemstack!).Sheets); // no sheet spent
        Assert.Contains(albumSlot, dirty);
        Assert.Equal(2 + 5, chest.Inventory.Where(s => s.Itemstack != null).Sum(s => s.StackSize)); // duplicates and the rest stay
    }

    [Fact]
    public void Album_takes_what_fits_in_the_collections_order()
    {
        var chest = new TestChest(game.Api, Tapestry("a"), Tapestry("b"), Tapestry("c"));
        game.Place(pos, chest);
        for (int i = 1; i < 6; i++) playerInventory[i].Itemstack = new ItemStack(ingot, 64);
        var albumSlot = HoldAlbum(offhand, "c", "b", "a"); // in the off-hand; only the empty main hand is free

        var collected = Assert.IsType<CollectResult.Collected>(Collect(albumSlot));

        Assert.Equal((1, 2, 2), (collected.Taken, collected.NotFitted, collected.MissingLeft));
        Assert.Equal(TapestryKey("c"), keys.KeyOf(InvoiceSlot.Itemstack!).ToString());
        Assert.Equal([TapestryKey("a"), TapestryKey("b")], Missing(albumSlot));
    }

    [Fact]
    public void Album_with_nothing_new_in_the_container_is_refused()
    {
        game.Place(pos, new TestChest(game.Api, Tapestry("other"), new ItemStack(ingot, 5)));
        var albumSlot = HoldAlbum(InvoiceSlot, "a");

        Assert.Equal(CollectRefusal.NothingNew, Assert.IsType<CollectResult.Refused>(Collect(albumSlot)).Reason);
    }

    [Fact]
    public void Album_without_any_room_changes_nothing()
    {
        var chest = new TestChest(game.Api, Tapestry("a"), Tapestry("b"));
        game.Place(pos, chest);
        for (int i = 1; i < 6; i++) playerInventory[i].Itemstack = new ItemStack(ingot, 64);
        var albumSlot = HoldAlbum(InvoiceSlot, "a", "b"); // the main hand holds the album: no free slot

        var refused = Assert.IsType<CollectResult.Refused>(Collect(albumSlot));

        Assert.Equal((CollectRefusal.NoRoom, 2), (refused.Reason, refused.SlotsShort));
        Assert.Equal(2, chest.Inventory.Count(s => s.Itemstack != null));
        Assert.Equal(2, Missing(albumSlot).Length);
    }

    [Fact]
    public void Album_without_access_takes_nothing()
    {
        var chest = new TestChest(game.Api, Tapestry("a"));
        game.Place(pos, chest);
        var albumSlot = HoldAlbum(InvoiceSlot, "a");
        locked = true;

        Assert.Equal(CollectRefusal.NoAccess, Assert.IsType<CollectResult.Refused>(Collect(albumSlot)).Reason);
        Assert.Single(chest.Inventory, s => s.Itemstack != null);
    }
}
