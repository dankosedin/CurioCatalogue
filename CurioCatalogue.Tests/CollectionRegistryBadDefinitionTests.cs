using NSubstitute;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>A bad definition is logged and leaves the others working.</summary>
public class CollectionRegistryBadDefinitionTests : CollectionRegistryTestBase
{
    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "source": { "kind": "nowhere" }, "dimensions": [], "levels": [] }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"], "drop": { "b": "any" } } ] }""")]
    // A pattern naming one dimension twice, and a dimension name .NET cannot take as a group name (QA K7).
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"] } ] }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{1a}" }, "dimensions": [ { "code": "1a" } ], "levels": [ { "id": "l", "keep": ["1a"] } ] }""")]
    // A tapestry source pointed at a block whose "sizes" is not names to sizes (QA K7).
    [InlineData("""{ "source": { "kind": "tapestry", "block": "game:oddblock" }, "dimensions": [ { "code": "piece" }, { "code": "picture" } ], "levels": [ { "id": "l", "keep": ["piece"], "drop": { "picture": "any" } } ] }""")]
    // K7 (T3): max on a dimension with no list of values; an empty level id.
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}-{b}" }, "dimensions": [ { "code": "a" }, { "code": "b" } ], "levels": [ { "id": "l", "keep": ["a"], "drop": { "b": "max" } } ] }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "", "keep": ["a"] } ] }""")]
    // V2b: a flag that is not true or false.
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}-{b}" }, "dimensions": [ { "code": "a" }, { "code": "b" } ], "levels": [ { "id": "l", "keep": ["a", "b"], "layouts": [ { "id": "t", "groupBy": [], "arrange": { "kind": "table", "rows": "a", "columns": "b", "reverseRows": "yes" } } ] } ] }""")]
    // L2b: icons that are not an object, or give a value something that is not a text.
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a", "icons": ["game:x"] } ], "levels": [ { "id": "l", "keep": ["a"] } ] }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a", "icons": { "1": 5 } } ], "levels": [ { "id": "l", "keep": ["a"] } ] }""")]
    // L1: a level's member key that is not a text.
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"], "memberKey": true } ] }""")]
    // L2c: a level's or a layout's icon that is not a text.
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"], "icon": ["game:x"] } ] }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"], "layouts": [ { "id": "t", "groupBy": [], "icon": 5 } ] } ] }""")]
    // L3: marks that are not an object; a value's mark that is not an object; a colour missing, not a colour, or of a wrong length.
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"] } ], "marks": ["rare"] }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"] } ], "marks": { "rarity": { "rare": "#E0B040" } } }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"] } ], "marks": { "rarity": { "rare": { "nameKey": "k:rare" } } } }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"] } ], "marks": { "rarity": { "rare": { "color": "gold" } } } }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"] } ], "marks": { "rarity": { "rare": { "color": "#E0B04" } } } }""")]
    // L4a: a map that is not an object, an entry that is not a list of texts, a source value in two entries (the core refuses it).
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" }, { "code": "b", "from": "a", "map": ["1"] } ], "levels": [ { "id": "l", "keep": ["a"] } ] }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" }, { "code": "b", "from": "a", "map": { "one": "1" } } ], "levels": [ { "id": "l", "keep": ["a"] } ] }""")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" }, { "code": "b", "from": "a", "map": { "one": ["1"], "uno": ["1"] } } ], "levels": [ { "id": "l", "keep": ["a"] } ] }""")]
    public void A_bad_definition_is_logged_and_the_other_collections_work(string json)
    {
        Add("badmod", "broken", json);
        Codes("x-1-1", "x-1");
        // Not names to sizes: the game's AsObject throws on it (JsonObject.AsObject, Newtonsoft deserialising an array into a dictionary).
        game.Block("oddblock").Attributes = new JsonObject(JToken.Parse("{ sizes: [ '3x1' ] }"));

        var registry = Registry();

        Assert.Equal(6, Pieces(registry)!.Members.Count);
        Assert.Null(registry.Defined("broken"));
        Assert.Contains(Errors(), e => e.Contains("collection 'broken' (badmod:config/curiocatalogue/collections/broken.json) cannot be used"));
    }

    [Fact]
    public void A_pattern_naming_a_dimension_twice_is_logged_and_the_other_collections_work()
    {
        // A typo in a definition (or a wrong patch): {a} twice in the code. .NET regex allows a repeated group name (Teammate K7).
        Add("badmod", "twice", """{ "source": { "kind": "variants", "code": "game:x-{a}-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"] } ] }""");
        Codes("x-1-2");

        var registry = Registry();

        Assert.Equal(6, Pieces(registry)!.Members.Count);
        Assert.Null(registry.Defined("twice"));
        Assert.Contains(Errors(), e => e.Contains("collection 'twice'"));
    }

    [Fact]
    public void A_definition_that_throws_while_building_is_logged_and_the_other_collections_work()
    {
        // The guard: a source whose game data breaks something we did not foresee (here the world throws on the items).
        Add("othermod", "ores", Ores);
        game.World.Collectibles.Returns(_ => throw new InvalidOperationException("boom"));

        var registry = Registry();

        Assert.Equal(6, Pieces(registry)!.Members.Count);
        Assert.Null(registry.Defined("ores"));
        Assert.Contains(Errors(), e => e.Contains("collection 'ores'") && e.Contains("boom"));
    }

    [Fact]
    public void Each_problem_is_logged_once_however_often_the_registry_is_built()
    {
        // K7 (R4): the client builds its registry again when the server's settings come and at LevelFinalize.
        Add("badmod", "broken", "{ not json");
        var problems = new ProblemLog(game.Api.Logger);

        for (int i = 0; i < 3; i++)
            new CollectionRegistry(game.World, keys, new Dictionary<string, CollectionSettings>(), () => assets, problems).Defined("broken");

        Assert.Single(Errors(), e => e.Contains("collection 'broken'"));
    }

    [Fact]
    public void A_definition_the_core_cannot_build_is_logged_with_all_its_errors()
    {
        // The reader cannot know which dimensions a tapestry gives: a "color" no piece has a value of fails only in the core.
        game.Block("smallblock").Attributes = new JsonObject(JToken.Parse("{ sizes: { notice: '1x1', aid: '1x2' } }"));
        Add("othermod", "odd", """{ "source": { "kind": "tapestry", "block": "game:smallblock" }, "dimensions": [ { "code": "piece" }, { "code": "color" } ], "levels": [ { "id": "l", "keep": ["piece"], "drop": { "color": "any" } } ] }""");

        var registry = Registry();

        Assert.Null(registry.Defined("odd"));
        Assert.Equal([Line("collection 'odd' (othermod:config/curiocatalogue/collections/odd.json) cannot be used: "
            + "Point 'notice' has no value for color; Point 'aid1' has no value for color; Point 'aid2' has no value for color")], Errors());
    }

    [Fact]
    public void A_bad_definition_is_logged_with_all_its_errors()
    {
        Add("badmod", "broken", """{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "", "keep": ["b"] } ] }""");

        Registry().Defined("broken");

        Assert.Equal([Line("collection 'broken' (badmod:config/curiocatalogue/collections/broken.json) cannot be used: "
            + "A level has an empty id; Level '' names an unknown dimension 'b'; Level '' neither keeps nor drops 'a' (say any or max)")], Errors());
    }
}
