using NSubstitute;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>The tapestry source.</summary>
public class CollectionRegistryTapestryTests : CollectionRegistryTestBase
{
    [Fact]
    public void Tapestries_come_from_the_block_sizes()
    {
        var collection = Pieces(Registry())!;

        Assert.Equal(6, collection.Members.Count); // ambush 3 + aid-arm 2 + notice 1
        Assert.Equal(["aid-arm", "ambush", "notice"], collection.Members.Select(m => m.Values["picture"]).Distinct().Order());
        Assert.Contains(keys.KeyOf(Tapestry("ambush2")), collection.Members.Select(m => m.Fillers[0]));
        // Each piece's place for words (L1): the size and its number, a picture of one piece "1x1".
        Assert.Equal(["3x1-1", "3x1-2", "3x1-3", "1x2-1", "1x2-2", "1x1"], collection.Members.Select(m => m.Values["section"]));
    }

    [Fact]
    public void Tapestries_come_picture_by_picture_piece_by_piece()
    {
        var order = Pieces(Registry())!.Members.Select(m => ((ItemStack)m.Stacks[0]).Attributes.GetString("type")).ToList();

        // The order of the block's sizes, a picture whole, a picture's pieces by their place (row by row).
        Assert.Equal(["ambush1", "ambush2", "ambush3", "aid-arm1", "aid-arm2", "notice"], order);
    }

    [Fact]
    public void A_tapestry_belongs_to_the_tapestry_collection_and_others_do_not()
    {
        var registry = Registry();
        var tapestries = registry.Defined(CollectionRegistry.TapestriesId)!;
        Assert.True(registry.HasMember(tapestries, Tapestry("ambush1")));
        Assert.False(registry.HasMember(tapestries, new ItemStack(game.Item("ingot-iron"))));
        Assert.False(registry.HasMember(tapestries, Tapestry("not-a-piece")));
    }

    [Fact]
    public void Members_samples_are_real_tapestry_stacks()
    {
        var member = Pieces(Registry())!.Members[0];
        var sample = Assert.IsType<ItemStack>(member.Stacks[0]);
        Assert.Equal(member.Fillers[0], keys.KeyOf(sample));
    }

    [Fact]
    public void Without_the_tapestry_block_there_is_no_collection()
    {
        var empty = new GameWorld();
        Assert.Null(new CollectionRegistry(empty.World, new StackKeys(empty.World, []), new Dictionary<string, CollectionSettings>(), () => assets).Defined(CollectionRegistry.TapestriesId));
    }

    [Fact]
    public void A_tapestry_block_without_sizes_makes_no_collection_and_no_error()
    {
        game.Block("plainblock");
        Add("othermod", "plain", """{ "source": { "kind": "tapestry", "block": "game:plainblock" }, "dimensions": [ { "code": "piece" } ], "levels": [ { "id": "l", "keep": ["piece"] } ] }""");

        var registry = Registry();

        Assert.Null(registry.Defined("plain"));
        Assert.NotNull(Pieces(registry));
        Assert.Empty(Errors());
    }

    [Fact]
    public void A_piece_shows_the_image_the_game_puts_on_the_wall()
    {
        var added = Pieces(Registry(new() { Add = ["mymod-banner"] }))!;

        // vssurvivalmod BlockTapestry.cs:40#texturePath: the domain "game", also for a piece the config adds.
        Assert.Equal(["game:textures/block/cloth/tapestry/ambush1.png", "game:textures/block/cloth/tapestry/mymod-banner.png"],
            added.Members.Where(m => m.Id is "ambush1" or "mymod-banner").Select(m => m.Attributes[Member.FlatTexture]));
    }
}
