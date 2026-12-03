using NSubstitute;
using Vintagestory.API.Common;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

public class AlbumRecipesTests
{
    // A recipe's Name is an AssetLocation, our recipes' "name" field made into one in our domain (RecipeLoader.cs:124#recipe.Name,
    // docs/modding.md, Recipes). GridRecipe is plain data: Name and Enabled are public fields.
    private static GridRecipe Recipe(string domain, string name) => new() { Name = new AssetLocation(domain, name), Enabled = true };

    /// <summary>The album recipes as the definitions name them (CollectionRegistry.AlbumRecipeMap).</summary>
    private static readonly Dictionary<AssetLocation, string> Albums = new()
    {
        [new AssetLocation("curiocatalogue", "ledger-album-tapestries")] = "tapestries",
        [new AssetLocation("othermod", "album-ores")] = "ores",
    };

    [Fact]
    public void A_disabled_collections_album_recipes_leave_the_list_and_are_switched_off_and_nothing_else_does()
    {
        var album = Recipe("curiocatalogue", "ledger-album-tapestries");
        var other = Recipe("curiocatalogue", "ledger-fallback");
        var alien = Recipe("othermod", "ledger-album-tapestries"); // same name, another domain
        var ores = Recipe("othermod", "album-ores"); // another collection's, which is on
        List<GridRecipe> list = [album, other, alien, ores];

        int removed = AlbumRecipes.Remove(list, Albums, new HashSet<string> { "tapestries" });

        Assert.Equal(1, removed);
        Assert.Equal([other, alien, ores], list);
        Assert.False(album.Enabled);
        Assert.True(other.Enabled && alien.Enabled && ores.Enabled);
    }

    [Fact]
    public void Another_domains_album_recipe_leaves_when_its_collection_is_off()
    {
        var ores = Recipe("othermod", "album-ores");
        List<GridRecipe> list = [ores];

        Assert.Equal(1, AlbumRecipes.Remove(list, Albums, new HashSet<string> { "ores" }));
        Assert.Empty(list);
    }

    [Fact]
    public void Nothing_is_removed_for_collections_that_are_on_or_unknown()
    {
        var album = Recipe("curiocatalogue", "ledger-album-tapestries");
        List<GridRecipe> list = [album];

        Assert.Equal(0, AlbumRecipes.Remove(list, Albums, new HashSet<string>()));
        Assert.Equal(0, AlbumRecipes.Remove(list, Albums, new HashSet<string> { "vanished" }));
        Assert.Equal([album], list);
        Assert.True(album.Enabled);
    }

    // ---- at load: the definitions read, the server's recipes changed, what was done logged

    private static readonly DefinitionAsset[] Definitions =
    [
        Definition("curiocatalogue", "tapestries", "curiocatalogue:ledger-album-tapestries"),
        Definition("othermod", "ores", "othermod:album-ores"),
    ];

    private static DefinitionAsset Definition(string domain, string id, string album) =>
        new(new AssetLocation(domain, $"{CollectionRegistry.DefinitionsPath}{id}.json"),
            $$"""{ "albumRecipe": "{{album}}", "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"] } ] }""");

    [Fact]
    public void At_load_the_album_recipes_of_the_switched_off_collections_are_removed_and_logged()
    {
        var game = new GameWorld();
        var tapestries = Recipe("curiocatalogue", "ledger-album-tapestries");
        var ores = Recipe("othermod", "album-ores");
        var other = Recipe("curiocatalogue", "ledger-fallback");
        List<GridRecipe> recipes = [tapestries, other, ores];
        game.World.GridRecipes.Returns(recipes);
        var settings = new Dictionary<string, CollectionSettings>
        {
            ["tapestries"] = new() { Disabled = true }, ["gems"] = new(), ["ores"] = new() { Disabled = true },
        };

        AlbumRecipes.RemoveOfDisabled(game.Api, settings, Definitions, new ProblemLog(game.Api.Logger));

        Assert.Equal([other], recipes);
        game.Api.Logger.Received(1).Notification("[CurioCatalogue] {0}", "collections switched off: tapestries, ores; 2 album recipes removed");
    }

    [Fact]
    public void At_load_with_no_collection_switched_off_nothing_is_done_or_logged()
    {
        var game = new GameWorld();
        List<GridRecipe> recipes = [Recipe("curiocatalogue", "ledger-album-tapestries")];
        game.World.GridRecipes.Returns(recipes);

        AlbumRecipes.RemoveOfDisabled(game.Api, new Dictionary<string, CollectionSettings> { ["tapestries"] = new() }, Definitions,
            new ProblemLog(game.Api.Logger));

        Assert.Single(recipes);
        game.Api.Logger.DidNotReceiveWithAnyArgs().Notification(default!, default!);
    }

    [Fact]
    public void The_album_recipe_our_definitions_name_is_in_the_recipe_file()
    {
        var file = File.ReadAllText(Path.Combine(AssetsTests.AssetsFolder, "recipes", "grid", "ledger.json"));
        var definition = File.ReadAllText(Path.Combine(AssetsTests.AssetsFolder, "config", "curiocatalogue", "collections", "tapestries.json"));
        var read = Assert.IsType<DefinitionRead.Good>(CollectionDefinitionReader.Read("tapestries", definition));
        var recipe = new AssetLocation(read.Definition.Definition.AlbumRecipe!);

        Assert.Equal("curiocatalogue", recipe.Domain);
        Assert.Contains($"name: \"{recipe.Path}\"", file);
    }
}
