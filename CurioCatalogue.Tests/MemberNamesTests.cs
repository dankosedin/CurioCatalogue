using Newtonsoft.Json;
using NSubstitute;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>
/// Names of members and values in the player's language. <c>Lang</c> is static: it gets the game's own
/// <see cref="TranslationService"/>, loaded from a folder made for these tests (our <c>en.json</c> and the keys below), so the
/// wildcard keys match as in the game (vsapi TranslationService.cs:585#LoadEntry, :560#GetMatchingIfExists). Only this class sets it.
/// </summary>
public class MemberNamesTests
{
    private static readonly Dictionary<string, string> TestKeys = new()
    {
        ["k:type-scallop"] = "Scallop", ["k:type-conch"] = "Conch", ["k:type-cowrie"] = "Cowrie", ["k:type-auger"] = "Auger",
        ["k:color-red"] = "Red", ["k:color-pink"] = "Pink", ["k:size-large"] = "Large", ["k:size-small"] = "Small",
        ["k:size-tiny"] = "", // a translator's empty text
        ["k:any-color"] = "any colour", ["k:any-size"] = "any size", ["k:member-type"] = "{0} in any look",
        ["tapestry-ambush*"] = "Ambush", // as the game names a tapestry's pieces: game:tapestry-ambush1, …
    };

    static MemberNamesTests()
    {
        // PreLoad reads <folder>/game/lang/en.json at once; a key without a domain is the game's (TranslationService.cs:105#PreLoad).
        var folder = Path.Combine(Path.GetTempPath(), "curiocatalogue-tests-lang-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(folder, "game", "lang"));
        var ours = JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(Path.Combine(AssetsTests.AssetsFolder, "lang", "en.json")))!;
        File.WriteAllText(Path.Combine(folder, "game", "lang", "en.json"), JsonConvert.SerializeObject(ours.Concat(TestKeys).ToDictionary()));
        var english = new TranslationService("en", Substitute.For<ILogger>());
        english.PreLoad(folder);
        Directory.Delete(folder, recursive: true);
        Lang.AvailableLanguages["en"] = english;
        Lang.ChangeLanguage("en");
    }

    // Variants: a member's name parts are type, colour and size; age has no name. "types" words its members by a key.
    private const string Shells = """
        {
          "source": { "kind": "variants", "code": "game:shell-{type}-{color}-{size}-{age}" },
          "dimensions": [
            { "code": "type", "values": [], "nameKey": "k:type-{value}" },
            { "code": "color", "values": [], "nameKey": "k:color-{value}", "anyKey": "k:any-color" },
            { "code": "size", "values": [], "nameKey": "k:size-{value}", "anyKey": "k:any-size" },
            { "code": "age", "values": [] }
          ],
          "levels": [
            { "id": "all", "keep": ["type", "color", "size", "age"] },
            { "id": "types", "keep": ["type", "age"], "drop": { "color": "any", "size": "any" }, "memberKey": "k:member-type" },
            { "id": "sizes", "keep": ["type", "size"], "drop": { "color": "any", "age": "any" } }
          ]
        }
        """;

    private readonly DefinedCollection shells;
    private readonly CollectionSource variants;

    public MemberNamesTests()
    {
        var game = new GameWorld();
        List<CollectibleObject> items = [.. new[]
        {
            "scallop-red-large-old", "scallop-blue-small-old", "scallop-red-small-old", "scallop-red-small-young",
            "conch-pink-large-old", "cowrie-blue-small-old", "cowrie-blue-large-old", "auger-red-tiny-old",
            "whelk-blue-huge-old", "whelk-grey-huge-old",
        }.Select(code => game.Item("shell-" + code))];
        game.World.Collectibles.Returns(items);
        var registry = new CollectionRegistry(game.World, new StackKeys(game.World, []), new Dictionary<string, CollectionSettings>(),
            () => [new DefinitionAsset(new AssetLocation("othermod", $"{CollectionRegistry.DefinitionsPath}shells.json"), Shells)]);
        shells = registry.Defined("shells")!;
        variants = registry.SourceOf("shells")!;
    }

    private string? Name(string level, string member) => MemberNames.Name(shells, shells.Level(level)!, shells.Level(level)!.Find(member)!);

    private string? Freedom(string level, string member) => MemberNames.Freedom(shells, shells.Level(level)!, shells.Level(level)!.Find(member)!);

    private string NameOr(string level, string member) =>
        MemberNames.NameOr(shells, shells.Level(level)!, shells.Level(level)!.Find(member)!, "Whelk shell");

    [Fact]
    public void A_members_name_is_its_named_parts_the_first_as_written_the_others_in_lower_case()
    {
        Assert.Equal("Scallop, red, large", Name("all", "scallop-red-large-old"));
        // Of several items: the parts all of them share (sizes keeps type and size), then what it leaves free.
        Assert.Equal("Scallop, small, any of 3 kinds", Name("sizes", "scallop-small"));
        // An empty translation stays an empty part.
        Assert.Equal("Auger, red, ", Name("all", "auger-red-tiny-old"));
    }

    [Fact]
    public void A_level_with_a_member_key_words_the_name_only_when_every_part_is_named_and_something_is_left_free()
    {
        Assert.Equal("Scallop in any look", Name("types", "scallop-old"));
        // One item, nothing left free: the plain form (R1, G3.11).
        Assert.Equal("Conch, pink, large", Name("types", "conch-old"));
        // Its shared colour has no translation: the key's numbers would not fit, so the plain form.
        Assert.Equal("Cowrie, any size", Name("types", "cowrie-old"));
    }

    [Fact]
    public void A_member_with_no_named_part_has_no_name_and_is_named_by_its_item()
    {
        Assert.Null(Name("all", "whelk-blue-huge-old"));
        Assert.Equal("Whelk shell", NameOr("all", "whelk-blue-huge-old"));
        Assert.Equal("Whelk shell, any colour", NameOr("types", "whelk-old"));
        Assert.Equal("Scallop, red, large", NameOr("all", "scallop-red-large-old"));
    }

    [Fact]
    public void What_a_member_leaves_free_is_said_by_its_dimensions_or_by_the_count_of_its_items()
    {
        Assert.Null(Freedom("all", "scallop-red-large-old"));
        Assert.Equal("any colour, any size", Freedom("types", "scallop-old"));
        // Age has no phrase of its own: the count instead.
        Assert.Equal("any of 3 kinds", Freedom("sizes", "scallop-small"));
    }

    [Fact]
    public void A_value_is_named_by_its_key_else_the_value_itself()
    {
        var type = shells.Definition.Dimensions[0];
        Assert.Equal("Scallop", MemberNames.ValueName(variants, type, "scallop"));
        Assert.Equal("whelk", MemberNames.ValueName(variants, type, "whelk"));
        Assert.Equal("Scallop", MemberNames.ValueName(null, type, "scallop"));
    }

    [Fact]
    public void A_tapestrys_picture_and_size_are_named_by_the_game_without_keys_of_ours()
    {
        CollectionSource tapestry = new CollectionSource.Tapestry("game:tapestry-north");
        DimensionDef picture = new("picture", []), size = new("size", []), section = new("section", []);

        Assert.Equal("Ambush", MemberNames.ValueName(tapestry, picture, "ambush"));
        Assert.Equal("nameless", MemberNames.ValueName(tapestry, picture, "nameless"));
        Assert.Equal("3×1", MemberNames.ValueName(tapestry, size, "3x1"));
        // Only a tapestry's picture and size: not another dimension, nor another source's.
        Assert.Equal(("ambush", "2x1"), (MemberNames.ValueName(tapestry, section, "ambush"), MemberNames.ValueName(tapestry, section, "2x1")));
        Assert.Equal(("ambush", "3x1"), (MemberNames.ValueName(variants, picture, "ambush"), MemberNames.ValueName(variants, size, "3x1")));
    }
}
