using NSubstitute;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using CurioCatalogue.Adapters;

namespace CurioCatalogue.Tests;

/// <summary>
/// The logic of the reader against hand-made containers: fast, no game. What stands for engine behaviour here also runs on a real
/// server (<c>ServerTests/ContainerTests</c>): real chest, trunk, crate, machines and a sign classified; a backpack
/// in a chest; a pile and a backpack on the ground (open, save, read back); a per-player loot chest. Only mocked here:
/// <c>MayBeStorage</c> (a type check, no engine).
/// </summary>
public class ContainerReaderTests
{
    private readonly GameWorld game = new();
    private readonly Item ingot;
    private readonly Item backpack;
    private readonly IHeldBag bag = Substitute.For<IHeldBag>();
    private readonly ContainerReader reader;

    public ContainerReaderTests()
    {
        ingot = game.Item("ingot-iron");
        backpack = game.Item("backpack");
        reader = new ContainerReader(game.World, stack => stack.Collectible == backpack ? bag : null, TestInventoryBlock.IsStorage);
    }

    private BlockEntityGroundStorage GroundWith(params ItemStack[] stacks)
    {
        // Assumption: a bag placed on the ground sits in a BlockEntityGroundStorage slot as an item (modding.md, Containers and inventories).
        var ground = new BlockEntityGroundStorage();
        for (int i = 0; i < stacks.Length; i++) ground.Inventory[i].Itemstack = stacks[i];
        return ground;
    }

    [Fact]
    public void Chest_gives_its_non_empty_slots()
    {
        // A stack of 0 is empty too: a slot is emptied by hand after its StackSize is lowered (vsapi ItemSlot.cs:196#TakeOut),
        // and code that forgets it (another mod's) leaves one behind.
        var chest = new TestChest(new ItemStack(ingot, 3), null, new ItemStack(ingot, 0), new ItemStack(ingot, 5));
        Assert.Equal(ContainerKind.Supported, reader.Classify(chest));
        Assert.Equal([3, 5], reader.Read(chest)!.Select(s => s.StackSize));
    }

    [Fact]
    public void What_the_player_aims_at_is_classified_and_nothing_aimed_at_is_none()
    {
        var pos = new BlockPos(1, 2, 3);
        game.Place(pos, new TestChest(new ItemStack(ingot, 3)));

        Assert.Equal(ContainerKind.Supported, reader.Classify(game.World, new BlockSelection { Position = pos }));
        Assert.Equal(ContainerKind.None, reader.Classify(game.World, null));
    }

    [Fact]
    public void Bag_in_a_chest_is_one_item()
    {
        var chest = new TestChest(new ItemStack(backpack));
        Assert.Equal([backpack.Code], reader.Read(chest)!.Select(s => s.Collectible.Code));
        bag.DidNotReceiveWithAnyArgs().GetContents(default!, default!);
    }

    [Fact]
    public void Machine_with_an_inventory_is_unsupported_and_not_read()
    {
        var machine = new TestMachine(new ItemStack(ingot, 3));
        Assert.Equal(ContainerKind.Unsupported, reader.Classify(machine));
        Assert.Null(reader.Read(machine));
    }

    // Real one: ServerTests/ContainerTests (the loot chest).
    [Fact]
    public void Per_player_loot_chest_is_unsupported()
    {
        Assert.Equal(ContainerKind.Unsupported, reader.Classify(new TestPerPlayerChest()));
    }

    [Fact]
    public void Block_without_an_inventory_is_none()
    {
        Assert.Equal(ContainerKind.None, reader.Classify(new BlockEntitySign()));
        Assert.Equal(ContainerKind.None, reader.Classify(null));
        Assert.Null(reader.Read(null));
    }

    [Fact]
    public void Vanilla_storage_is_chests_and_crates()
    {
        // The same on real blocks: ServerTests/ContainerTests.
        // The real classes, without reading them: their inventory is made only in Initialize(api).
        Assert.True(ContainerReader.IsVanillaStorage(new BlockEntityGenericTypedContainer()));
        Assert.True(ContainerReader.IsVanillaStorage(new BlockEntityLabeledChest()));
        Assert.True(ContainerReader.IsVanillaStorage(new BlockEntityCrate()));
        Assert.False(ContainerReader.IsVanillaStorage(new BlockEntityQuern()));
        Assert.False(ContainerReader.IsVanillaStorage(new BlockEntityBarrel()));
    }

    [Fact]
    public void Hints_go_to_storage_and_ground_storage_blocks_only()
    {
        Assert.True(ContainerReader.MayBeStorage(typeof(BlockEntityGenericTypedContainer)));
        Assert.True(ContainerReader.MayBeStorage(typeof(BlockEntityLabeledChest)));
        Assert.True(ContainerReader.MayBeStorage(typeof(BlockEntityCrate)));
        Assert.True(ContainerReader.MayBeStorage(typeof(BlockEntityGroundStorage)));
        Assert.False(ContainerReader.MayBeStorage(typeof(BlockEntityFirepit)));
        Assert.False(ContainerReader.MayBeStorage(typeof(BlockEntitySign)));
    }

    [Fact]
    public void Ground_storage_gives_the_contents_of_its_bags()
    {
        var bagStack = new ItemStack(backpack);
        var ground = GroundWith(bagStack);
        // An empty bag slot comes back as null (vsessentialsmod CollectibleBehaviorHeldBag.cs:56-76#GetContents: "contents.Add(cstack)").
        bag.GetContents(bagStack, game.World).Returns([new ItemStack(ingot, 2), null!, new ItemStack(ingot, 7)]);

        Assert.Equal(ContainerKind.Supported, reader.Classify(ground));
        Assert.Equal([2, 7], reader.Read(ground)!.Select(s => s.StackSize));
    }

    [Fact]
    public void Ground_storage_without_bags_is_left_to_the_game()
    {
        // E.g. a pile of ingots: Shift + right-click must still add to the pile.
        Assert.Equal(ContainerKind.None, reader.Classify(GroundWith(new ItemStack(ingot, 10))));
    }

    [Fact]
    public void Bags_on_the_ground_open_by_their_slot_and_save_into_it()
    {
        // Assumption: a bag's slots come from GetOrCreateSlots with the index of the slot the bag lies in, made in the inventory
        // passed to it (vsapi BagInventory.cs:163-173#ReloadBagInventory: bagIndex is the slot's; vsessentialsmod
        // CollectibleBehaviorHeldBag.cs:125#GetOrCreateSlots); a changed slot is written back with Store (vsapi BagInventory.cs:128#SaveSlotIntoBag).
        var first = new ItemStack(backpack);
        var second = new ItemStack(backpack);
        var ground = GroundWith(first, new ItemStack(ingot, 4), second);
        ground.Pos = new BlockPos(1, 2, 3);
        ground.Inventory.LateInitialize("groundstorage-test", game.Api); // in game Initialize(api) does it
        bag.GetOrCreateSlots(Arg.Any<ItemStack>(), Arg.Any<InventoryBase>(), Arg.Any<int>(), game.World).Returns(call =>
            [new ItemSlotBagContent(call.Arg<InventoryBase>(), call.ArgAt<int>(2), 0, EnumItemStorageFlags.General) { Itemstack = new ItemStack(ingot, 2) }]);
        var modified = new List<int>();
        // A changed slot reports to its inventory, which tells the block entity to save and send it (vsapi ItemSlot.cs:472#MarkDirty,
        // InventoryBase.cs:482#DidModifyItemSlot).
        ground.Inventory.SlotModified += modified.Add;

        var opened = reader.Open(ground)!;

        Assert.Equal([0, 2], opened.Slots.Select(s => ((ItemSlotBagContent)s).BagIndex));
        // The bags' slots in an inventory of their own, named after the place (seen in the game's audit log of a shift-click,
        // vsapi InventoryBase.cs:450#ActivateSlot). Its class name was doubled until X4c of the mutation plan.
        Assert.All(opened.Slots, s => Assert.Equal("curiocataloguebag-1, 2, 3", s.Inventory.InventoryID));

        var slot = opened.Slots[1];
        slot.TakeOut(1);
        opened.Save(slot);

        bag.Received().Store(second, (ItemSlotBagContent)slot);
        Assert.Equal([2], modified);
    }

    [Fact]
    public void Bag_never_opened_is_empty()
    {
        // Assumption: GetContents returns null when the bag has no "backpack" tree yet (vsessentialsmod CollectibleBehaviorHeldBag.cs:59#backpackTree).
        var bagStack = new ItemStack(backpack);
        var ground = GroundWith(bagStack);
        bag.GetContents(bagStack, game.World).Returns((ItemStack[]?)null);

        Assert.Empty(reader.Read(ground)!);
    }
}
