using NSubstitute;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>Want lists (domain.md, Albums and collections).</summary>
public class InvoicePosterWantListTests : InvoicePosterTestBase
{
    [Fact]
    public void Want_list_takes_one_of_each_it_finds_and_keeps_the_rest_of_its_list()
    {
        var chest = new TestChest(game.Api, Tapestry("ambush1", 3), Tapestry("notice"), new ItemStack(ingot, 5));
        game.Place(pos, chest);
        HoldWantList("ambush1", "ambush2", "notice");
        HoldLedger(5, Tapestry("x"));

        var posted = Assert.IsType<PostInvoiceResult.Posted>(PostWantList());

        Assert.Equal((2, 2, InvoiceFate.Kept, 1), (posted.Lines, posted.Items, posted.Fate, posted.ListLeft));
        Assert.Equal((null, null, false), (posted.LedgerBefore, posted.LedgerAfter, posted.OverLimit));
        Assert.Contains(InvoiceSlot, dirty);
        Assert.Equal([(TapestryKey("ambush1"), 1), (TapestryKey("notice"), 1)], PlayerItems().OrderBy(i => i.Item1));
        Assert.Equal([TapestryKey("ambush2")], store.ReadInvoice(InvoiceSlot.Itemstack!, InvoiceKind.WantList).Entries.Select(e => e.Key.ToString()));
        Assert.Equal((5, 1), (OffhandLedger.Sheets, OffhandLedger.Entries.Count)); // the off-hand ledger is not touched
        Assert.Equal(2, chest.Inventory.Where(s => s.Itemstack?.Collectible == tapestry).Sum(s => s.StackSize)); // 2 × ambush1 stay
    }

    [Fact]
    public void Want_list_becomes_parchment_when_its_list_is_done()
    {
        game.Place(pos, new TestChest(game.Api, Tapestry("ambush1")));
        HoldWantList("ambush1");

        var posted = Assert.IsType<PostInvoiceResult.Posted>(PostWantList());

        Assert.Equal((InvoiceFate.Parchment, 0), (posted.Fate, posted.ListLeft));
        Assert.Equal(parchment, InvoiceSlot.Itemstack!.Collectible);
    }

    [Fact]
    public void Finished_want_list_gives_no_sheet_back_even_with_a_book_in_the_off_hand()
    {
        // A want list touches no book (domain.md, Albums and collections); README says so since the review of 28.10.2026.
        game.Place(pos, new TestChest(game.Api, Tapestry("ambush1")));
        HoldWantList("ambush1");
        HoldLedger(5);

        var posted = Assert.IsType<PostInvoiceResult.Posted>(PostWantList());

        Assert.Equal(InvoiceFate.Parchment, posted.Fate);
        Assert.Equal(5, OffhandLedger.Sheets);
        Assert.Equal(parchment, InvoiceSlot.Itemstack!.Collectible);
    }

    [Fact]
    public void Finished_want_list_under_consume_sheets_disappears_like_any_invoice()
    {
        // domain.md, Posting an invoice: "With ConsumeSheets ... the invoice just disappears" (decided 28.10.2026 for want lists too).
        consumeSheets = true;
        game.Place(pos, new TestChest(game.Api, Tapestry("ambush1")));
        HoldWantList("ambush1");

        var posted = Assert.IsType<PostInvoiceResult.Posted>(PostWantList());

        Assert.Equal(InvoiceFate.Consumed, posted.Fate);
        Assert.Null(InvoiceSlot.Itemstack);
    }

    [Fact]
    public void Want_list_on_a_container_without_anything_from_the_list_is_refused()
    {
        game.Place(pos, new TestChest(game.Api, Tapestry("other")));
        HoldWantList("ambush1");

        Assert.Equal(PostRefusal.NothingFromList, Assert.IsType<PostInvoiceResult.Refused>(PostWantList()).Reason);
        Assert.Equal(invoiceItem, InvoiceSlot.Itemstack!.Collectible);
    }

    [Fact]
    public void A_stack_of_0_in_the_container_is_not_there()
    {
        // As in ContainerReaderTests: code that forgets to empty a slot leaves a stack of 0 (vsapi ItemSlot.cs:196#TakeOut).
        game.Place(pos, new TestChest(game.Api, Tapestry("ambush1", 0)));
        HoldWantList("ambush1");

        Assert.Equal(PostRefusal.NothingFromList, Assert.IsType<PostInvoiceResult.Refused>(PostWantList()).Reason);
    }

    [Fact]
    public void Want_list_without_room_changes_nothing()
    {
        var chest = new TestChest(game.Api, Tapestry("a"), Tapestry("b"));
        game.Place(pos, chest);
        for (int i = 1; i < 6; i++) playerInventory[i].Itemstack = new ItemStack(ingot, 64);
        HoldWantList("a", "b");

        Assert.Equal(PostRefusal.NoRoom, Assert.IsType<PostInvoiceResult.Refused>(PostWantList()).Reason);
        Assert.Equal(2, chest.Inventory.Count(s => s.Itemstack != null));
        Assert.Equal(2, store.ReadInvoice(InvoiceSlot.Itemstack!, InvoiceKind.WantList).Entries.Length);
    }

    [Fact]
    public void Want_list_takes_what_fits_and_keeps_the_rest_on_its_list()
    {
        var chest = new TestChest(game.Api, Tapestry("a"), Tapestry("b"), Tapestry("c"));
        game.Place(pos, chest);
        for (int i = 2; i < 6; i++) playerInventory[i].Itemstack = new ItemStack(ingot, 64);
        HoldWantList("a", "b", "c"); // one free slot: 1

        var posted = Assert.IsType<PostInvoiceResult.Posted>(PostWantList());

        Assert.Equal((1, InvoiceFate.Kept, 2, 2), (posted.Items, posted.Fate, posted.ListLeft, posted.NotFitted));
        Assert.Equal([(TapestryKey("a"), 1)], PlayerItems().Where(i => i.Item1 != keys.KeyOf(new ItemStack(ingot)).ToString()));
        Assert.Equal([TapestryKey("b"), TapestryKey("c")], store.ReadInvoice(InvoiceSlot.Itemstack!, InvoiceKind.WantList).Entries.Select(e => e.Key.ToString()));
        Assert.Equal(2, chest.Inventory.Count(s => s.Itemstack != null));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_want_list_line_naming_a_member_of_several_items_is_given_by_any_of_them(bool collectionKnown)
    {
        // K5 of the collections core plan: the list names the member "pair" and shows its first item, "x"; the chest has only "y".
        // Without the collection (a mod removed) the line wants exactly the item it shows.
        var pair = Pair();
        var album = Album.New(pair, 3, "");
        var list = Assert.IsType<CreateInvoiceResult.Created>(album.MakeWantList(album.LevelIn(pair)!, 0, new BlockPosition(0, 0, 0))).Invoice;
        var stack = new ItemStack(invoiceItem);
        store.WriteInvoice(stack, list);
        InvoiceSlot.Itemstack = stack;
        game.Place(pos, new TestChest(game.Api, Tapestry("y")));
        collection = collectionKnown ? pair : null;

        var result = PostWantList();

        if (collectionKnown)
        {
            var posted = Assert.IsType<PostInvoiceResult.Posted>(result);
            Assert.Equal((1, InvoiceFate.Parchment), (posted.Lines, posted.Fate));
            Assert.Equal([(TapestryKey("y"), 1)], PlayerItems());
        }
        else Assert.Equal(PostRefusal.NothingFromList, Assert.IsType<PostInvoiceResult.Refused>(result).Reason);
    }

    [Fact]
    public void A_want_list_of_a_collection_switched_off_takes_nothing_and_works_again_when_it_is_on()
    {
        // W1 of K7: as taking new, refused with its own reason before the container is looked at; the list stays whole.
        var pair = Pair();
        var album = Album.New(pair, 3, "");
        var list = Assert.IsType<CreateInvoiceResult.Created>(album.MakeWantList(album.LevelIn(pair)!, 0, new BlockPosition(0, 0, 0))).Invoice;
        var stack = new ItemStack(invoiceItem);
        store.WriteInvoice(stack, list);
        InvoiceSlot.Itemstack = stack;
        var chest = new TestChest(game.Api, Tapestry("y"));
        game.Place(pos, chest);
        collection = pair;
        disabled = true;
        locked = true; // a refusal about the list comes before one about the container

        Assert.Equal(PostRefusal.WantListDisabled, Assert.IsType<PostInvoiceResult.Refused>(PostWantList()).Reason);
        Assert.Single(chest.Inventory, s => s.Itemstack != null);
        Assert.Empty(PlayerItems());
        Assert.Same(stack, InvoiceSlot.Itemstack);
        Assert.Single(store.ReadInvoice(stack, InvoiceKind.WantList).Entries);

        (disabled, locked) = (false, false);
        Assert.Equal(1, Assert.IsType<PostInvoiceResult.Posted>(PostWantList()).Lines);
    }

    [Fact]
    public void A_want_list_line_naming_a_member_of_several_items_takes_the_one_there_is_room_for()
    {
        // A5, the want list's way: the line shows "x"; the chest has both; only "y" fits.
        var pair = Pair();
        var album = Album.New(pair, 3, "");
        var list = Assert.IsType<CreateInvoiceResult.Created>(album.MakeWantList(album.LevelIn(pair)!, 0, new BlockPosition(0, 0, 0))).Invoice;
        var stack = new ItemStack(invoiceItem);
        store.WriteInvoice(stack, list);
        InvoiceSlot.Itemstack = stack;
        game.Place(pos, new TestChest(game.Api, Tapestry("x"), Tapestry("y")));
        collection = pair;
        RoomOnlyForY();

        var posted = Assert.IsType<PostInvoiceResult.Posted>(PostWantList());

        Assert.Equal((1, 0, 0), (posted.Lines, posted.ListLeft, posted.NotFitted));
        Assert.Equal(2, playerInventory[2].StackSize);
    }
}
