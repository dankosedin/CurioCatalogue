using NSubstitute;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>The album recipe (K7, P1): named by the definition.</summary>
public class CollectionRegistryAlbumRecipeTests : CollectionRegistryTestBase
{
    [Fact]
    public void The_album_recipe_is_the_one_the_definition_names_and_no_other()
    {
        var registry = Registry();

        Assert.Equal(CollectionRegistry.TapestriesId, registry.AlbumOf(new AssetLocation("curiocatalogue", "ledger-album-tapestries")));
        Assert.Null(registry.AlbumOf(new AssetLocation("othermod", "ledger-album-tapestries")));
        Assert.Null(registry.AlbumOf(new AssetLocation("curiocatalogue", "ledger-fallback")));
        Assert.Null(registry.AlbumOf(null));
    }

    [Fact]
    public void Another_mods_collection_brings_its_album_recipe_by_json_alone()
    {
        Add("othermod", "moths", Moths); // no album recipe of its own, before one that has it
        Add("othermod", "ores",Ores.Replace("\"exclude\"", "\"albumRecipe\": \"othermod:album-ores\", \"exclude\""));

        Assert.Equal("ores", Registry().AlbumOf(new AssetLocation("othermod", "album-ores")));
    }

    [Fact]
    public void A_recipe_two_definitions_claim_is_the_first_ones_and_logged()
    {
        Add("othermod", "ores", Ores.Replace("\"exclude\"", "\"albumRecipe\": \"curiocatalogue:ledger-album-tapestries\", \"exclude\""));

        Assert.Equal(CollectionRegistry.TapestriesId, Registry().AlbumOf(new AssetLocation("curiocatalogue", "ledger-album-tapestries")));
        Assert.Equal([Line("collection 'ores' (othermod:config/curiocatalogue/collections/ores.json) names the album recipe "
            + "curiocatalogue:ledger-album-tapestries, which is already 'tapestries''s; it gets none")], Errors());
    }

    [Fact]
    public void An_album_recipe_without_its_domain_makes_the_definition_bad()
    {
        Add("othermod", "ores", Ores.Replace("\"exclude\"", "\"albumRecipe\": \"album-ores\", \"exclude\""));
        Codes("crystalizedore-rich-quartz-basalt");

        Assert.Null(Registry().Defined("ores"));
        Assert.Contains(Errors(), e => e.Contains("collection 'ores'") && e.Contains("albumRecipe"));
    }
}
