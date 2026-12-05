using NSubstitute;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>What the config does to the collections.</summary>
public class CollectionRegistryConfigTests : CollectionRegistryTestBase
{
    [Fact]
    public void Config_excludes_and_adds_pieces()
    {
        var collection = Pieces(Registry(new() { Exclude = ["aid-*"], Add = ["mymod-banner"] }))!;

        Assert.Equal(5, collection.Members.Count);
        Assert.DoesNotContain(keys.KeyOf(Tapestry("aid-arm1")), collection.Members.Select(m => m.Fillers[0]));
        Assert.Contains(keys.KeyOf(Tapestry("mymod-banner")), collection.Members.Select(m => m.Fillers[0]));
        // An added piece is its own picture.
        var added = collection.Members.Single(m => m.Fillers[0] == keys.KeyOf(Tapestry("mymod-banner")));
        Assert.Equal(("mymod-banner", "1x1"), (added.Values["picture"], added.Values["section"]));
    }

    [Fact]
    public void A_disabled_collection_is_not_there()
    {
        var registry = Registry(new() { Disabled = true });

        Assert.Null(Pieces(registry));
        Assert.Empty(registry.All);
        // Its album recipe is still known as its own: the server takes it away at load (AlbumRecipes).
        Assert.Equal(CollectionRegistry.TapestriesId, registry.AlbumOf(new AssetLocation("curiocatalogue", "ledger-album-tapestries")));
    }

    [Fact]
    public void The_resolver_tells_found_from_switched_off_from_unknown()
    {
        var on = Registry();
        Assert.Equal(CollectionRegistry.TapestriesId, Assert.IsType<CollectionResolution.Found>(on.Resolve(CollectionRegistry.TapestriesId)).Value.Id);
        Assert.IsType<CollectionResolution.Unknown>(on.Resolve("vanished"));

        var off = Registry(new() { Disabled = true });
        Assert.IsType<CollectionResolution.Disabled>(off.Resolve(CollectionRegistry.TapestriesId));
        Assert.Null(off.Resolve(CollectionRegistry.TapestriesId).Collection);
        // Off in the config wins over a missing definition: the admin's word is "switched off".
        Assert.IsType<CollectionResolution.Disabled>(Registry(settings: new() { ["vanished"] = new() { Disabled = true } }).Resolve("vanished"));
    }

    [Fact]
    public void The_config_excludes_from_a_definition_of_another_domain()
    {
        Add("othermod", "ores", Ores);
        Codes("crystalizedore-rich-quartz-andesite", "crystalizedore-rich-galena-basalt");

        var ores = Registry(settings: new() { ["ores"] = new() { Exclude = ["crystalizedore-*-galena-*"] } }).Defined("ores")!;

        Assert.Equal(["quartz"], ores.Level("ores")!.Members.Select(m => m.Id));
    }

    [Fact]
    public void The_config_naming_no_collection_or_adding_to_variants_is_warned_about()
    {
        // K7 (H2): settings that do nothing.
        Add("othermod", "ores", Ores);
        Codes("crystalizedore-rich-quartz-basalt");

        Registry(settings: new() { ["tapestry"] = new(), ["ores"] = new() { Add = ["crystalizedore-rich-gold-basalt"] } }).Defined("ores");

        Assert.Equal([
            Line("Collections.tapestry in the config: no collection has this id (a mod removed, or a typo?)"),
            Line("Collections.ores.Add in the config is ignored: only a tapestry collection can add a member by name"),
        ], Warnings());
    }

    [Fact]
    public void The_config_of_collections_that_are_there_is_not_warned_about()
    {
        // Each id has a collection, the tapestries add by name, the ores add nothing.
        Add("othermod", "ores", Ores);
        Codes("crystalizedore-rich-quartz-basalt");

        var registry = Registry(settings: new() { [CollectionRegistry.TapestriesId] = new() { Add = ["mymod-banner"] }, ["ores"] = new() });

        Assert.Equal(["ores", "tapestries"], registry.All.Keys.Order());
        Assert.Empty(Warnings());
    }

    [Fact]
    public void A_piece_the_config_adds_twice_is_warned_about_and_kept_once()
    {
        // The core's warning, with the collection's id.
        var pieces = Pieces(Registry(new() { Add = ["notice"] }))!;

        Assert.Equal(6, pieces.Members.Count);
        Assert.Equal([Line("collection 'tapestries': Point 'notice' is given twice; the first is kept")], Warnings());
    }
}
