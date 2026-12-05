using Vintagestory.API.Common;
using CurioCatalogue.Adapters;

namespace CurioCatalogue.Tests;

/// <summary>
/// An icon a definition names, as an item or a block. An SVG is looked up through <c>world.AssetManager</c>, which cannot be
/// mocked here (docs/modding.md, Config and logging): the server tests check it (VanillaContentTests).
/// </summary>
public class DefinitionIconsTests
{
    private readonly GameWorld game = new();

    [Fact]
    public void An_icon_is_a_stack_of_the_item_or_else_of_the_block_or_nothing()
    {
        var item = game.Item("nugget-galena");
        var block = game.Block("stone-granite");
        // Assumption: GetItem and GetBlock give null for a code the game lacks (vsapi IWorldAccessor.cs:228#GetItem,
        // IWorldAccessor.cs:235#GetBlock); the substitute does the same for a code no test registered.

        Assert.Same(item, Assert.IsType<ItemStack>(DefinitionIcons.Find(game.World, "game:nugget-galena")).Item);
        Assert.Same(block, Assert.IsType<ItemStack>(DefinitionIcons.Find(game.World, "game:stone-granite")).Block);
        Assert.Null(DefinitionIcons.Find(game.World, "game:nugget-unobtainium"));
        Assert.Null(DefinitionIcons.Find(game.World, null));
    }
}
