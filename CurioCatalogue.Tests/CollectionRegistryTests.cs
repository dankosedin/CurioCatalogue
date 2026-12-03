using NSubstitute;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

public class CollectionRegistryTests
{
    private readonly GameWorld game = new();
    private readonly StackKeys keys;
    private readonly Block tapestry;
    private readonly List<DefinitionAsset> assets = [];

    public CollectionRegistryTests()
    {
        keys = new StackKeys(game.World, ["durability"]);
        tapestry = game.Block("tapestry-north");
        // Assumption: the tapestry block lists its pictures in the "sizes" attribute, name → "WxH"
        // (assets/survival/blocktypes/cloth/tapestry.json; modding.md, Vanilla content we rely on).
        tapestry.Attributes = new JsonObject(JToken.Parse("{ sizes: { ambush: '3x1', 'aid-arm': '1x2', notice: '1x1' } }"));
        // Our own definition, as shipped.
        Add("curiocatalogue", "tapestries", File.ReadAllText(Path.Combine(AssetsTests.AssetsFolder, "config", "curiocatalogue", "collections", "tapestries.json")));
    }

    private void Add(string domain, string id, string json)
    {

        assets.Add(new DefinitionAsset(new AssetLocation(domain, $"{CollectionRegistry.DefinitionsPath}{id}.json"), json));
    }

    private CollectionRegistry Registry(CollectionSettings? tapestries = null, Dictionary<string, CollectionSettings>? settings = null) =>
        new(game.World, keys, settings ?? new() { [CollectionRegistry.TapestriesId] = tapestries ?? new() }, () => assets);

    private ItemStack Tapestry(string type)
    {
        var stack = new ItemStack(tapestry);
        stack.Attributes.SetString("type", type);
        return stack;
    }

    /// <summary>The tapestries' one level, the pieces; null when there is no tapestry collection.</summary>
    private static CollectionLevel? Pieces(CollectionRegistry registry) => registry.Defined(CollectionRegistry.TapestriesId)?.Levels.Single();

    /// <summary>The lines the registry logged as errors: the format and its arguments, joined.</summary>
    private List<string> Errors() => Logged(nameof(ILogger.Error));

    private List<string> Warnings() => Logged(nameof(ILogger.Warning));

    /// <summary>A problem's text as <see cref="Errors"/> and <see cref="Warnings"/> give it (ProblemLog's format, then the text).</summary>
    private static string Line(string text) => "[CurioCatalogue] {0} " + text;

    private List<string> Logged(string method) => game.Api.Logger.ReceivedCalls()
        .Where(c => c.GetMethodInfo().Name == method)
        .Select(c => string.Join(" ", c.GetArguments().SelectMany(a => a is object?[] arguments ? arguments : [a]).Select(a => a?.ToString())))
        .ToList();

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
    public void A_tapestry_belongs_to_the_tapestry_collection_and_others_do_not()
    {
        var registry = Registry();
        var tapestries = registry.Defined(CollectionRegistry.TapestriesId)!;
        Assert.True(registry.HasMember(tapestries, Tapestry("ambush1")));
        Assert.False(registry.HasMember(tapestries, new ItemStack(game.Item("ingot-iron"))));
        Assert.False(registry.HasMember(tapestries, Tapestry("not-a-piece")));
    }

    // ---- the album recipe (K7, P1): named by the definition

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

    // ---- definitions of other domains, the variants source

    private const string Ores = """
        {
          "source": { "kind": "variants", "code": "game:crystalizedore-{grade}-{ore}-{rock}" },
          "dimensions": [
            { "code": "ore", "values": [], "shortNameKey": "k:short-{value}", "icon": "k:nugget-{value}", "icons": { "quartz": "k:crystal" } }, { "code": "rock", "values": [] },
            { "code": "grade", "values": ["poor", "medium", "rich"] }
          ],
          "levels": [
            { "id": "ores", "keep": ["ore"], "drop": { "rock": "any", "grade": "max" }, "memberKey": "k:member-ore", "icon": "k:crystal" },
            { "id": "all", "keep": ["ore", "rock", "grade"], "layouts": [ { "id": "t", "icon": "k:nugget-galena", "groupBy": ["ore"], "arrange": { "kind": "table", "rows": "grade", "columns": "rock", "reverseRows": true } } ] }
          ],
          "exclude": ["*-granite"],
          "marks": { "rarity": { "rare": { "color": "#E0B040", "nameKey": "k:rare" }, "odd": { "color": "#80ff0000" } } }
        }
        """;

    private void Codes(params string[] codes)
    {
        var all = codes.Select(c => (CollectibleObject)game.Item(c)).ToList();
        all.Add(game.Item("ingot-iron"));
        game.World.Collectibles.Returns(all);
    }

    [Fact]
    public void A_definition_of_another_domain_makes_a_collection_of_the_registered_variants()
    {
        Add("othermod", "ores", Ores);
        Codes("crystalizedore-poor-quartz-andesite", "crystalizedore-rich-quartz-andesite", "crystalizedore-rich-quartz-basalt",
            "crystalizedore-poor-quartz-granite", "crystalizedore-medium-galena-basalt");

        var registry = Registry();
        var ores = registry.Defined("ores")!;

        // The granite one is the definition's own exclusion; ingot-iron does not fit the pattern.
        Assert.Equal(["quartz", "galena"], ores.Level("ores")!.Members.Select(m => m.Id)); // the source's order: no list of ores
        Assert.Equal(4, ores.Level("all")!.Members.Count);
        // Quartz is filled by its richest grade in any rock: two codes.
        Assert.Equal(2, ores.Level("ores")!.Find("quartz")!.Fillers.Count);
        Assert.Equal(["ores", "tapestries"], registry.All.Keys.Order());
        // A level words its members' names its own way; the other does not.
        Assert.Equal(["k:member-ore", null], ores.Levels.Select(l => l.Definition.MemberKey));
        var ore = ores.Definition.Dimensions.Single(d => d.Code == "ore");
        Assert.Equal("k:short-quartz", ore.ValueShortNameKey("quartz"));
        // The icons: the value's own from "icons", else the template's (L2b).
        Assert.Equal(("k:crystal", "k:nugget-galena"), (ore.ValueIcon("quartz"), ore.ValueIcon("galena")));
        // A level's and a layout's own icon (L2c); none where the definition gives none.
        Assert.Equal(["k:crystal", null], ores.Levels.Select(l => l.Definition.Icon));
        Assert.Equal("k:nugget-galena", ores.Level("all")!.Definition.Layouts.Single().Icon);
        // A table with its rows reversed (L2b); the default is the dimension's order.
        Assert.Equal(new Arrangement.Table("grade", "rock", ReverseRows: true), ores.Level("all")!.Definition.Layouts.Single().Arrange);
        // The marks in the file's order, #RRGGBB opaque, #AARRGGBB as written, the name optional (L3).
        Assert.Equal([new MarkDef("rarity", "rare", unchecked((int)0xFFE0B040), "k:rare"), new MarkDef("rarity", "odd", unchecked((int)0x80FF0000))],
            ores.Definition.Marks!);
        // Every code that starts as the pattern does fits it: nothing to say.
        Assert.Empty(Warnings());
    }

    [Fact]
    public void A_stack_is_a_member_if_it_fills_one_at_any_level()
    {
        // A poor quartz fills its own member of "all" but not quartz of "ores", which takes the richest grade only.
        Add("othermod", "ores", Ores);
        Codes("crystalizedore-poor-quartz-andesite", "crystalizedore-rich-quartz-andesite");
        var registry = Registry();
        var ores = registry.Defined("ores")!;
        var poor = new ItemStack(game.World.GetItem(new AssetLocation("game", "crystalizedore-poor-quartz-andesite")));

        Assert.Null(ores.Level("ores")!.MemberOf(keys.KeyOf(poor)));
        Assert.True(registry.HasMember(ores, poor));
    }

    [Fact]
    public void Only_the_patterns_domain_makes_variants_and_a_collectible_without_a_code_is_passed_over()
    {
        Add("othermod", "ores", Ores);
        // Built before Returns: NSubstitute cannot configure a call while another is being configured.
        List<CollectibleObject> all = [game.Item("crystalizedore-rich-quartz-basalt"), game.Item("othermod:crystalizedore-rich-galena-basalt"), new Item(), null!];
        game.World.Collectibles.Returns(all);

        var ores = Registry().Defined("ores")!;

        Assert.Equal(["quartz"], ores.Level("ores")!.Members.Select(m => m.Id));
        Assert.Empty(Errors());
    }

    [Fact]
    public void Codes_that_start_as_the_pattern_but_do_not_fit_it_are_warned_about_with_three_of_them()
    {
        // R1, G3.8: a dash in a value. ingot-iron does not start as the pattern: not one of them.
        Add("othermod", "ores", Ores);
        Codes("crystalizedore-rich-quartz-basalt", "crystalizedore-rich-native-copper-basalt", "crystalizedore-poor-native-copper-andesite",
            "crystalizedore-rich-native-gold-basalt", "crystalizedore-medium-native-silver-chalk");

        Assert.Equal(["quartz"], Registry().Defined("ores")!.Level("ores")!.Members.Select(m => m.Id));
        Assert.Equal([Line("collection 'ores': 4 codes start with 'crystalizedore-' but do not fit the pattern 'game:crystalizedore-{grade}-{ore}-{rock}' "
            + "(a value has no dash), so they are not in it: crystalizedore-medium-native-silver-chalk, crystalizedore-poor-native-copper-andesite, "
            + "crystalizedore-rich-native-copper-basalt")], Warnings());
    }

    [Fact]
    public void A_pattern_that_starts_with_a_name_warns_of_no_code()
    {
        // With no text before the first name every code of the domain would "start as the pattern does".
        Add("othermod", "shells", """{ "source": { "kind": "variants", "code": "game:{type}-shell" }, "dimensions": [ { "code": "type" } ], "levels": [ { "id": "l", "keep": ["type"] } ] }""");
        Codes("conch-shell");

        Assert.Equal(["conch"], Registry().Defined("shells")!.Levels.Single().Members.Select(m => m.Id));
        Assert.Empty(Warnings());
    }

    [Fact]
    public void The_config_excludes_from_a_definition_of_another_domain()
    {
        Add("othermod", "ores", Ores);
        Codes("crystalizedore-rich-quartz-andesite", "crystalizedore-rich-galena-basalt");

        var ores = Registry(settings: new() { ["ores"] = new() { Exclude = ["crystalizedore-*-galena-*"] } }).Defined("ores")!;

        Assert.Equal(["quartz"], ores.Level("ores")!.Members.Select(m => m.Id));
    }

    // L4a: a dimension derived by a table, and one derived from it; the level keeps the source and says nothing of them.
    private const string Moths = """
        {
          "source": { "kind": "variants", "code": "game:moth-{type}" },
          "dimensions": [
            { "code": "type", "values": [] },
            { "code": "species", "values": ["luna", "atlas"], "nameKey": "k:species-{value}", "from": "type",
              "map": { "atlas": ["atlas"], "luna": ["luna_male", "luna_female"] } },
            { "code": "family", "values": [], "from": "species", "map": { "saturniidae": ["atlas", "luna"] } }
          ],
          "levels": [
            { "id": "all", "keep": ["type"], "layouts": [ { "id": "f", "groupBy": ["family", "species"] } ] }
          ]
        }
        """;

    [Fact]
    public void A_derived_dimension_is_read_from_its_source_and_map()
    {
        Add("othermod", "moths", Moths);
        Codes("moth-atlas", "moth-luna_female", "moth-luna_male");

        var moths = Registry().Defined("moths")!;
        var all = moths.Levels.Single();

        var species = moths.Definition.Dimensions[1];
        Assert.Equal("type", species.From);
        Assert.Equal(["luna_male", "luna_female"], species.Map!["luna"]);
        Assert.Equal(("luna", "saturniidae"), (all.Find("luna_male")!.Values["species"], all.Find("luna_male")!.Values["family"]));
        Assert.Equal([["saturniidae", "luna"], ["saturniidae", "atlas"]], all.Groups(all.DefaultLayout).Select(g => g.Values));
        Assert.Empty(Errors());
    }

    [Fact]
    public void A_variants_collection_with_no_variants_registered_is_not_there()
    {
        Add("othermod", "ores", Ores);
        Codes();

        Assert.Null(Registry().Defined("ores"));
    }

    // ---- a bad definition leaves the others working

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
    public void A_tapestry_block_without_sizes_makes_no_collection_and_no_error()
    {
        game.Block("plainblock");
        Add("othermod", "plain", """{ "source": { "kind": "tapestry", "block": "game:plainblock" }, "dimensions": [ { "code": "piece" } ], "levels": [ { "id": "l", "keep": ["piece"] } ] }""");

        var registry = Registry();

        Assert.Null(registry.Defined("plain"));
        Assert.NotNull(Pieces(registry));
        Assert.Empty(Errors());
    }

    // ---- reading the definitions once, and what the registry tells of them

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
    public void A_bad_definition_is_logged_with_all_its_errors()
    {
        Add("badmod", "broken", """{ "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "", "keep": ["b"] } ] }""");

        Registry().Defined("broken");

        Assert.Equal([Line("collection 'broken' (badmod:config/curiocatalogue/collections/broken.json) cannot be used: "
            + "A level has an empty id; Level '' names an unknown dimension 'b'; Level '' neither keeps nor drops 'a' (say any or max)")], Errors());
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
    public void A_piece_shows_the_image_the_game_puts_on_the_wall()
    {
        var added = Pieces(Registry(new() { Add = ["mymod-banner"] }))!;

        // vssurvivalmod BlockTapestry.cs:40#texturePath: the domain "game", also for a piece the config adds.
        Assert.Equal(["game:textures/block/cloth/tapestry/ambush1.png", "game:textures/block/cloth/tapestry/mymod-banner.png"],
            added.Members.Where(m => m.Id is "ambush1" or "mymod-banner").Select(m => m.Attributes[Member.FlatTexture]));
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
