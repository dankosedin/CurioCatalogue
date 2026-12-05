using NSubstitute;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>Reading the definitions: which files, which one of an id, once.</summary>
public class CollectionRegistryDefinitionTests : CollectionRegistryTestBase
{
    [Fact]
    public void A_bad_definition_does_not_shadow_a_good_one_of_the_same_id()
    {
        Add("badmod", "ores", "{ not json");
        Add("goodmod", "ores", Ores);
        Codes("crystalizedore-rich-quartz-basalt");

        Assert.NotNull(Registry().Defined("ores"));
    }

    [Fact]
    public void Our_definition_wins_over_another_domains_found_before_it()
    {
        // K7 (R2): the order of the game's assets is not ours to choose; our domain comes first.
        assets.Insert(0, new DefinitionAsset(new AssetLocation("othermod", $"{CollectionRegistry.DefinitionsPath}tapestries.json"),
            """{ "source": { "kind": "tapestry", "block": "game:tapestry-north" }, "dimensions": [ { "code": "picture" }, { "code": "piece" } ], "levels": [ { "id": "pictures", "keep": ["picture"], "drop": { "piece": "any" } } ] }"""));

        Assert.Equal("pieces", Pieces(Registry())!.Id);
        Assert.Contains(Errors(), e => e.Contains("collection 'tapestries' is defined twice (curiocatalogue:"));
    }

    [Fact]
    public void The_definitions_are_read_and_the_collections_built_once()
    {
        int reads = 0;
        var registry = new CollectionRegistry(game.World, keys, new Dictionary<string, CollectionSettings>(), () => { reads++; return assets; });

        var first = registry.Defined(CollectionRegistry.TapestriesId);
        registry.AlbumOf(new AssetLocation("curiocatalogue", "ledger-album-tapestries"));
        registry.SourceOf(CollectionRegistry.TapestriesId);

        Assert.Same(first, registry.Defined(CollectionRegistry.TapestriesId));
        Assert.Equal(1, reads);
    }

    [Fact]
    public void Only_json_files_are_definitions()
    {
        assets.Add(new DefinitionAsset(new AssetLocation("othermod", $"{CollectionRegistry.DefinitionsPath}readme.txt"), "not a definition"));

        var registry = Registry();

        Assert.Null(registry.Defined("readme"));
        Assert.Empty(Errors());
    }

    [Fact]
    public void The_source_of_a_collection_is_its_definitions()
    {
        Add("othermod", "ores", Ores);
        var registry = Registry();

        // The tapestries come first (our domain): a lookup that took any other id's would give the ores'.
        Assert.IsType<CollectionSource.Tapestry>(registry.SourceOf(CollectionRegistry.TapestriesId));
        Assert.IsType<CollectionSource.Variants>(registry.SourceOf("ores"));
        Assert.Null(registry.SourceOf("vanished"));
    }

    [Fact]
    public void A_definition_found_twice_keeps_the_first()
    {
        Add("first", "ores", Ores);
        Add("second", "ores", Ores.Replace("*-granite", "*-basalt"));
        Codes("crystalizedore-rich-quartz-basalt", "crystalizedore-rich-quartz-granite");

        var ores = Registry().Defined("ores")!;

        Assert.Equal(["basalt"], ores.Level("all")!.Members.Select(m => m.Values["rock"]));
        Assert.Contains(Errors(), e => e.Contains("collection 'ores' is defined twice"));
    }
}
