using NSubstitute;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>
/// Posting on real game slots and stacks; only the world, claims and the bag are mocked.
/// </summary>
public abstract class InvoicePosterTestBase
{
    protected static readonly LedgerLimits Limits = new(32, 500);

    private protected readonly GameWorld game = new();

    // IPlayer cannot be mocked or implemented outside the game (internal member, vsapi IPlayer.cs:124#IsInInteractionRangeOf); only passed on.
    protected readonly IPlayer player = null!;

    protected readonly BlockPos pos = new(10, 20, 30);

    protected readonly StackKeys keys;
    protected readonly LedgerStore store;
    protected readonly Block tapestry;
    protected readonly Item ingot;
    protected readonly Item invoiceItem;
    protected readonly Item ledgerItem;
    protected readonly Item parchment;
    protected LedgerLimits limits = Limits;
    protected bool consumeSheets;
    protected bool locked;

    protected readonly List<ItemSlot> dirty = []; // every MarkDirty, in order (Track)

    protected bool disabled; // the server switched the collection off
    protected DefinedCollection? collection; // what albums follow; set by the album tests

    // The player's side: main hand (slot 0) holds the invoice, the rest is the hotbar and the backpack.
    protected readonly InventoryGeneric playerInventory;

    protected readonly ItemSlot offhand;

    protected InvoicePosterTestBase()
    {
        playerInventory = new InventoryGeneric(6, "testplayer-1", game.Api, (i, inv) => i == 1 ? new RefusingSlot(inv) : new ItemSlotSurvival(inv));
        offhand = new InventoryGeneric(1, "testoffhand-1", game.Api)[0];
        keys = new StackKeys(game.World, ["durability"]);
        store = new LedgerStore(keys, id => disabled ? new CollectionResolution.Disabled(id) : collection is { } known ? new CollectionResolution.Found(known) : new CollectionResolution.Unknown(id));
        tapestry = game.Block("tapestry-north");
        tapestry.MaxStackSize = 64;
        ingot = game.Item("ingot-iron");
        ingot.MaxStackSize = 64;
        invoiceItem = game.Item("curiocatalogue:invoice-outgoing", new ItemInvoice());
        ledgerItem = game.Item("curiocatalogue:book-materials-normal-teal", new ItemLedger());
        parchment = game.Item("paper-parchment");
        Track(playerInventory);
        Track([offhand]);
    }

    /// <summary>
    /// Records every MarkDirty of these slots in <see cref="dirty"/>: what the game saves and sends to the client. Only an explicit
    /// MarkDirty fires it, not a move (vsapi ItemSlot.cs:472#MarkDirty, 220#TryPutInto); false lets the slot go on as usual.
    /// </summary>
    protected void Track(IEnumerable<ItemSlot> slots)
    {
        foreach (var slot in slots)
            slot.MarkedDirty += () =>
            {
                dirty.Add(slot);
                return false;
            };
    }

    protected InvoicePoster Poster(IHeldBag? bag = null) => new(
        game.World, store, keys,
        new ContainerReader(game.World, stack => bag != null && stack.Collectible?.Code?.Path == "backpack" ? bag : null, TestInventoryBlock.IsStorage),
        new ContainerAccess(game.World, (_, _) => locked),
        () => limits, () => consumeSheets);

    protected ItemStack Tapestry(string type, int size = 1)
    {
        var stack = new ItemStack(tapestry, size);
        stack.Attributes.SetString("type", type);
        return stack;
    }

    protected ItemSlot InvoiceSlot => playerInventory[0];

    protected List<ItemSlot> PlayerSlots => playerInventory.ToList();

    /// <summary>Puts an invoice for these stacks in the main hand.</summary>
    protected void HoldInvoice(params ItemStack[] lines)
    {
        var stack = new ItemStack(invoiceItem);
        store.WriteInvoice(stack, new Invoice(InvoiceKind.Outgoing, [.. lines.Select(store.ToEntry)], 0, new BlockPosition(0, 0, 0)));
        InvoiceSlot.Itemstack = stack;
    }

    /// <summary>Puts a counts ledger in the off-hand.</summary>
    protected void HoldLedger(int sheets, params ItemStack[] entries)
    {
        var stack = new ItemStack(ledgerItem);
        store.WriteLedger(stack, Ledger.FromStored(LedgerMode.Counts, sheets, entries.Select(store.ToEntry)));
        offhand.Itemstack = stack;
    }

    protected Ledger OffhandLedger => store.ReadLedger(offhand.Itemstack!, LedgerMode.Counts);

    protected PostInvoiceResult Post(InvoicePoster? poster = null) =>
        (poster ?? Poster()).Post(player, InvoiceSlot, InvoiceKind.Outgoing, pos, PlayerSlots, offhand);

    protected (string, int)[] PlayerItems() =>
        PlayerSlots.Where(s => s.Itemstack != null && s.Itemstack.Collectible != invoiceItem && s.Itemstack.Collectible != parchment && s.Itemstack.Collectible is not ItemLedger)
            .Select(s => (keys.KeyOf(s.Itemstack!).ToString(), s.StackSize)).ToArray();

    protected static string TapestryKey(string type) => $"block:game:tapestry-north{{\"type\":\"{type}\"}}";

    protected void HoldWantList(params string[] pieces)
    {
        var stack = new ItemStack(invoiceItem);
        store.WriteInvoice(stack, new Invoice(InvoiceKind.WantList, [.. pieces.Select(p => store.ToEntry(Tapestry(p)))], 0, new BlockPosition(0, 0, 0)));
        InvoiceSlot.Itemstack = stack;
    }

    protected PostInvoiceResult PostWantList() =>
        Poster().Post(player, InvoiceSlot, InvoiceKind.WantList, pos, PlayerSlots, offhand);

    /// <summary>A tapestry collection of these pieces, in this order, and a fresh album of it in the given slot.</summary>
    protected ItemSlot HoldAlbum(ItemSlot slot, params string[] pieces)
    {
        collection = TestCollections.Tapestries(keys, t => Tapestry(t), pieces);
        return HoldAlbumOf(slot, collection);
    }

    protected ItemSlot HoldAlbumOf(ItemSlot slot, DefinedCollection of)
    {
        collection = of;
        var stack = new ItemStack(game.Item("curiocatalogue:book-album-aged-orange", new ItemLedger()));
        store.WriteAlbum(stack, Album.New(of, 4, ""));
        slot.Itemstack = stack;
        return slot;
    }

    /// <summary>The keys of the members the album misses (by their first item), sorted.</summary>
    protected string[] Missing(ItemSlot albumSlot)
    {
        var album = store.ReadAlbum(albumSlot.Itemstack!);
        return album.Missing(album.LevelIn(collection!)!).Select(m => m.Fillers[0].ToString()).Order().ToArray();
    }

    /// <summary>One member "pair",filled by the tapestry "x" or "y": a level that drops the piece as "any", as seashells by type.</summary>
    protected DefinedCollection Pair()
    {
        var definition = new CollectionDefinition("tapestries",
            [new DimensionDef("picture", []), new DimensionDef("piece", [])],
            [new LevelDef("pictures", ["picture"], new Dictionary<string, Drop> { ["piece"] = Drop.Any }, [])],
            [], []);
        var points = new[] { "x", "y" }.Select(p => new SourcePoint(p,
            new Dictionary<string, string> { ["picture"] = "pair", ["piece"] = p }, keys.KeyOf(Tapestry(p)), Tapestry(p)));
        return Assert.IsType<CollectionBuild.Built>(DefinedCollection.Build(definition, points)).Collection;
    }

    /// <summary>No empty slot; slot 2 holds a "y" with room on its stack, the rest is full of ingots.</summary>
    protected void RoomOnlyForY()
    {
        for (int i = 1; i < 6; i++) playerInventory[i].Itemstack = i == 2 ? Tapestry("y") : new ItemStack(ingot, 64);
    }

    protected CollectResult Collect(ItemSlot albumSlot) => Poster().Collect(player, albumSlot, pos, PlayerSlots, InvoiceSlot);

    /// <summary>
    /// Player slot 1, an ordinary slot until <see cref="Refuses"/>: then the plan still sees it as free (CanHold) but it takes
    /// nothing (CanTakeFrom, vsapi ItemSlot.cs:220#TryPutInto). Stands for a bug in the plan: the game moving less than planned.
    /// </summary>
    protected sealed class RefusingSlot(InventoryBase inventory) : ItemSlotSurvival(inventory)
    {
        public bool Refuses;

        public override bool CanTakeFrom(ItemSlot sourceSlot, EnumMergePriority priority = EnumMergePriority.AutoMerge) =>
            !Refuses && base.CanTakeFrom(sourceSlot, priority);
    }

    /// <summary>Slot 1 takes nothing, slot 2 is free, the rest of the backpack is full.</summary>
    protected void OnlySlot2TakesItems()
    {
        ((RefusingSlot)playerInventory[1]).Refuses = true;
        for (int i = 3; i < 6; i++) playerInventory[i].Itemstack = new ItemStack(parchment, 1);
    }
}
