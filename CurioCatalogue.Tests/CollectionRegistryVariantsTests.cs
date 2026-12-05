using NSubstitute;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>Definitions of other domains, the variants source, derived dimensions.</summary>
public class CollectionRegistryVariantsTests : CollectionRegistryTestBase
{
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
}
