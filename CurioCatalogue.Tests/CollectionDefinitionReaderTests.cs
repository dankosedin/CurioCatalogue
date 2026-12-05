using Newtonsoft.Json.Linq;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>
/// The reader of a definition asset: every field into the core's types, and every problem word for word, as the author of a
/// definition reads it in the server log (CollectionRegistry logs them joined).
/// </summary>
public class CollectionDefinitionReaderTests
{
    /// <summary>A definition the core accepts, with every optional field set.</summary>
    private const string Full = """
        {
          "nameKey": "m:name", "albumRecipe": "m:album", "exclude": ["x-2-1"],
          "source": { "kind": "variants", "code": "m:x-{a}-{b}" },
          "dimensions": [
            { "code": "a", "values": ["1", "2"], "nameKey": "m:a-{value}", "icon": "m:icon-{value}", "anyKey": "m:any-a",
              "shortNameKey": "m:short-{value}", "icons": { "1": "m:one" }, "tabs": true },
            { "code": "b" },
            { "code": "c", "from": "a", "map": { "low": ["1"], "high": ["2"] } }
          ],
          "levels": [
            { "id": "all", "keep": ["a", "b"], "nameKey": "m:all", "progressKey": "m:progress", "memberKey": "m:member", "icon": "m:level",
              "layouts": [
                { "id": "t", "groupBy": [], "arrange": { "kind": "table", "rows": "a", "columns": "b", "reverseRows": true },
                  "nameKey": "m:t", "icon": "m:layout" },
                { "id": "s", "groupBy": ["a"], "arrange": { "kind": "shape" } },
                { "id": "o", "groupBy": [], "arrange": { "kind": "order" } },
                { "id": "d", "groupBy": [] }
              ] },
            { "id": "few", "keep": ["c"], "drop": { "a": "MAX", "b": "Any" } }
          ],
          "rules": [ { "where": { "b": ["1", "2"] }, "set": { "rarity": "rare", "size": "big" } } ],
          "marks": { "rarity": { "rare": { "color": "#E0B040", "nameKey": "m:rare" }, "common": { "color": "#80112233" } } }
        }
        """;

    /// <summary>The smallest definition the core accepts; <see cref="Errors"/> replaces its top-level fields.</summary>
    private const string Minimal = """
        { "source": { "kind": "variants", "code": "game:x-{a}" }, "dimensions": [ { "code": "a" } ], "levels": [ { "id": "l", "keep": ["a"] } ] }
        """;

    private static (CollectionDefinition Definition, CollectionSource Source) Good(string json) =>
        CollectionDefinitionReader.Read("test", json) is DefinitionRead.Good { Definition: var parsed }
            ? (parsed.Definition, parsed.Source)
            : throw new Xunit.Sdk.XunitException("the definition is bad: " + string.Join(" | ", Bad(json)));

    private static IReadOnlyList<string> Bad(string json) =>
        CollectionDefinitionReader.Read("test", json) is DefinitionRead.Bad bad ? bad.Errors : [];

    /// <summary>The errors of <see cref="Minimal"/> with its top-level fields replaced by those of <paramref name="fields"/>
    /// (null removes one), joined by " | ".</summary>
    private static string Errors(string fields)
    {
        var root = JObject.Parse(Minimal);
        foreach (var (name, value) in JObject.Parse(fields))
        {
            if (value!.Type == JTokenType.Null) root.Remove(name);
            else root[name] = value;
        }
        var read = CollectionDefinitionReader.Read("test", root.ToString());
        Assert.Equal("test", Assert.IsType<DefinitionRead.Bad>(read).Id);
        return string.Join(" | ", ((DefinitionRead.Bad)read).Errors);
    }

    [Fact]
    public void A_full_definition_is_read_field_by_field()
    {
        var (definition, source) = Good(Full);

        Assert.Equal("test", definition.Id);
        Assert.Equal("m:name", definition.NameKey);
        Assert.Equal("m:album", definition.AlbumRecipe);
        Assert.Equal(["x-2-1"], definition.Exclude);
        var pattern = Assert.IsType<CollectionSource.Variants>(source).Pattern;
        Assert.Equal(("m:x-{a}-{b}", "m"), (pattern.Code, pattern.Domain));

        Assert.Equal(["a", "b", "c"], definition.Dimensions.Select(d => d.Code));
        var a = definition.Dimensions[0];
        Assert.Equal(["1", "2"], a.Values);
        Assert.Equal(("m:a-{value}", "m:icon-{value}", "m:any-a", "m:short-{value}", true), (a.NameKey, a.Icon, a.AnyKey, a.ShortNameKey, a.Tabs));
        Assert.Equal(new Dictionary<string, string> { ["1"] = "m:one" }, a.Icons);
        var c = definition.Dimensions[2];
        Assert.Equal("a", c.From);
        Assert.Equal(new Dictionary<string, IReadOnlyList<string>> { ["low"] = ["1"], ["high"] = ["2"] }, c.Map);

        var all = definition.Levels[0];
        Assert.Equal(("all", "m:all", "m:progress", "m:member", "m:level"), (all.Id, all.NameKey, all.ProgressKey, all.MemberKey, all.Icon));
        Assert.Equal(["a", "b"], all.Keep);
        Assert.Equal(["t", "s", "o", "d"], all.Layouts.Select(l => l.Id));
        var table = all.Layouts[0];
        Assert.Equal(new Arrangement.Table("a", "b", ReverseRows: true), table.Arrange);
        Assert.Equal(("m:t", "m:layout"), (table.NameKey, table.Icon));
        Assert.Equal(["a"], all.Layouts[1].GroupBy);
        Assert.IsType<Arrangement.Shape>(all.Layouts[1].Arrange);
        Assert.IsType<Arrangement.InOrder>(all.Layouts[2].Arrange);
        Assert.IsType<Arrangement.InOrder>(all.Layouts[3].Arrange);
        Assert.Equal(new Dictionary<string, Drop> { ["a"] = Drop.Max, ["b"] = Drop.Any }, definition.Levels[1].Drop);

        var rule = Assert.Single(definition.Rules);
        Assert.Equal(new Dictionary<string, IReadOnlyList<string>> { ["b"] = ["1", "2"] }, rule.Where);
        Assert.Equal(new Dictionary<string, string> { ["rarity"] = "rare", ["size"] = "big" }, rule.Set);

        Assert.Equal([new MarkDef("rarity", "rare", unchecked((int)0xFFE0B040), "m:rare"), new MarkDef("rarity", "common", unchecked((int)0x80112233))],
            definition.Marks);
    }

    [Fact]
    public void What_a_definition_leaves_out_is_empty_or_off()
    {
        var (definition, _) = Good(Minimal);

        Assert.Equal((null, null), (definition.NameKey, definition.AlbumRecipe));
        Assert.Empty(definition.Exclude);
        Assert.Empty(definition.Rules);
        Assert.Empty(definition.Marks);
        var a = Assert.Single(definition.Dimensions);
        Assert.Empty(a.Values);
        Assert.Equal(new DimensionDef("a", a.Values), a); // every optional field at its default, Tabs off

        var level = Assert.Single(definition.Levels);
        Assert.Empty(level.Drop);
        Assert.Empty(level.Layouts);
        Assert.Equal((null, null, null, null), (level.NameKey, level.ProgressKey, level.MemberKey, level.Icon));
    }

    [Fact]
    public void A_tapestry_source_names_its_block()
    {
        var (_, source) = Good("""
            { "source": { "kind": "tapestry", "block": "game:tapestry" }, "dimensions": [ { "code": "piece" }, { "code": "picture" } ],
              "levels": [ { "id": "l", "keep": ["piece"], "drop": { "picture": "any" } } ] }
            """);

        Assert.Equal(new CollectionSource.Tapestry("game:tapestry"), source);
    }

    [Theory]
    // The definition as a whole
    [InlineData("""{ "source": null }""", "'source' is missing or not an object")]
    [InlineData("""{ "source": null, "dimensions": null, "levels": 5 }""", "'source' is missing or not an object | 'dimensions' is missing | 'levels' is not an array")]
    [InlineData("""{ "rules": 5 }""", "'rules' is not an array")]
    [InlineData("""{ "exclude": "x-1" }""", "exclude is not a list of texts")]
    [InlineData("""{ "exclude": [1] }""", "exclude is not a list of texts")]
    [InlineData("""{ "nameKey": 5 }""", "'nameKey' is not a text")]
    [InlineData("""{ "albumRecipe": "album" }""", "'albumRecipe' must name the recipe's domain ('curiocatalogue:ledger-album-tapestries', not 'album')")]
    // The source
    [InlineData("""{ "source": { "code": "game:x-{a}" } }""", "'kind' is missing")]
    [InlineData("""{ "source": { "kind": 5 } }""", "'kind' is not a text")]
    [InlineData("""{ "source": { "kind": "nowhere" } }""", "Unknown source kind 'nowhere' (variants, tapestry)")]
    [InlineData("""{ "source": { "kind": "variants" } }""", "'code' is missing")]
    [InlineData("""{ "source": { "kind": "tapestry" } }""", "'block' is missing")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{1a}-{}" } }""",
        "'{1a}' in the code 'game:x-{1a}-{}' is not a name (a letter, then letters, digits or _) | '{}' in the code 'game:x-{1a}-{}' is not a name (a letter, then letters, digits or _)")]
    [InlineData("""{ "source": { "kind": "variants", "code": "game:x-{a}-{a}" } }""", "'{a}' comes twice in the code 'game:x-{a}-{a}'")]
    // A dimension
    [InlineData("""{ "dimensions": [5] }""", "A dimension is not an object")]
    [InlineData("""{ "dimensions": [ {} ] }""", "'code' is missing")]
    [InlineData("""{ "dimensions": [ { "code": "a", "values": "1" } ] }""", "dimension 'a' values is not a list of texts")]
    [InlineData("""{ "dimensions": [ { "code": "a", "nameKey": 5 } ] }""", "'nameKey' is not a text")]
    [InlineData("""{ "dimensions": [ { "code": "a", "icons": ["m:one"] } ] }""", "dimension 'a': 'icons' is not an object")]
    [InlineData("""{ "dimensions": [ { "code": "a", "icons": { "1": 5 } } ] }""", "dimension 'a': 'icons' gives '1' something that is not a text")]
    [InlineData("""{ "dimensions": [ { "code": "a", "map": ["1"] } ] }""", "dimension 'a': 'map' is not an object")]
    [InlineData("""{ "dimensions": [ { "code": "a", "map": { "one": "1" } } ] }""", "dimension 'a': 'map' of 'one' is not a list of texts")]
    [InlineData("""{ "dimensions": [ { "code": "a", "tabs": "yes" } ] }""", "'tabs' is not true or false")]
    // A level
    [InlineData("""{ "levels": [5] }""", "A level is not an object")]
    [InlineData("""{ "levels": [ { "keep": ["a"] } ] }""", "'id' is missing")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": "a" } ] }""", "level 'l' keep is not a list of texts")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "drop": { "b": "all", "c": {} } } ] }""",
        "Level 'l': drop of 'b' must be \"any\" or \"max\" | Level 'l': drop of 'c' must be \"any\" or \"max\"")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "drop": "any" } ] }""", "Level 'l': 'drop' is not an object")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "progressKey": 5 } ] }""", "'progressKey' is not a text")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": 5 } ] }""", "'layouts' is not an array")]
    // A layout
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": [5] } ] }""", "Level 'l': a layout is not an object")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": [ { "groupBy": [] } ] } ] }""", "'id' is missing")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": [ { "id": "t", "groupBy": "a" } ] } ] }""", "layout 't' groupBy is not a list of texts")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": [ { "id": "t", "arrange": 5 } ] } ] }""", "Layout 't': 'arrange' is not an object")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": [ { "id": "t", "arrange": { "kind": "circle" } } ] } ] }""",
        "Layout 't': unknown arrangement 'circle' (table, shape, order)")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": [ { "id": "t", "arrange": {} } ] } ] }""", "'kind' is missing")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": [ { "id": "t", "arrange": { "kind": "table", "rows": "a" } } ] } ] }""", "'columns' is missing")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": [ { "id": "t", "arrange": { "kind": "table", "rows": "a", "columns": "a", "reverseRows": "yes" } } ] } ] }""",
        "'reverseRows' is not true or false")]
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["a"], "layouts": [ { "id": "t", "icon": 5 } ] } ] }""", "'icon' is not a text")]
    // A rule
    [InlineData("""{ "rules": [5] }""", "A rule is not an object")]
    [InlineData("""{ "rules": [ {} ] }""", "A rule has no 'where' object | A rule has no 'set' object")]
    [InlineData("""{ "rules": [ { "where": { "a": "1" }, "set": { "rarity": 5 } } ] }""",
        "rule where 'a' is not a list of texts | A rule sets 'rarity' to something that is not a text")]
    // A mark
    [InlineData("""{ "marks": ["rare"] }""", "'marks' is not an object")]
    [InlineData("""{ "marks": { "rarity": "rare", "size": { "big": "#E0B040" } } }""",
        "'marks' gives 'rarity' something that is not an object | The mark of 'size' = 'big' is not an object")]
    [InlineData("""{ "marks": { "rarity": { "rare": { "nameKey": "m:rare" }, "common": { "color": "gold" }, "odd": { "color": "#E0B04" } } } }""",
        "'color' is missing | The mark of 'rarity' = 'rare': 'color' is not #RRGGBB or #AARRGGBB | The mark of 'rarity' = 'common': 'color' is not #RRGGBB or #AARRGGBB | The mark of 'rarity' = 'odd': 'color' is not #RRGGBB or #AARRGGBB")]
    [InlineData("""{ "marks": { "rarity": { "rare": { "color": "#E0B040", "nameKey": 5 } } } }""", "'nameKey' is not a text")]
    // Read, but not accepted by the core (CollectionChecks)
    [InlineData("""{ "levels": [ { "id": "l", "keep": ["b"] } ] }""",
        "Level 'l' names an unknown dimension 'b' | Level 'l' neither keeps nor drops 'a' (say any or max)")]
    public void Each_problem_is_told_word_for_word(string fields, string errors)
    {
        Assert.Equal(errors, Errors(fields));
    }

    [Fact]
    public void Text_that_is_not_json_is_told_with_the_parsers_message()
    {
        var error = Assert.Single(Bad("{ not json"));

        Assert.StartsWith("Not valid JSON: ", error);
        Assert.True(error.Length > "Not valid JSON: ".Length);
    }

    [Theory]
    [InlineData("game:x-{a}-{b}", "x-")]
    [InlineData("game:{a}-x", "")]
    [InlineData("game:x", "")]
    public void A_patterns_prefix_is_the_text_before_its_first_name(string code, string prefix)
    {
        Assert.Equal(prefix, VariantPattern.Parse(code, [])!.Prefix);
    }

    [Fact]
    public void A_pattern_fits_whole_codes_only_and_takes_each_value_between_dashes()
    {
        var pattern = VariantPattern.Parse("game:x-{a}-{b}", [])!;

        Assert.Equal(["a", "b"], pattern.Names);
        var match = pattern.Regex.Match("x-1-two");
        Assert.True(match.Success);
        Assert.Equal(("1", "two"), (match.Groups["a"].Value, match.Groups["b"].Value));
        Assert.False(pattern.Regex.IsMatch("y-x-1-2"));
        Assert.False(pattern.Regex.IsMatch("x-1-2-3"));
        Assert.False(pattern.Regex.IsMatch("x-1"));
    }

    [Fact]
    public void A_bad_pattern_is_null_and_adds_its_errors_after_the_earlier_ones()
    {
        List<string> errors = ["earlier"];

        Assert.Null(VariantPattern.Parse("game:x-{a}-{a}", errors));
        Assert.Equal(["earlier", "'{a}' comes twice in the code 'game:x-{a}-{a}'"], errors);
        Assert.NotNull(VariantPattern.Parse("game:x-{a}", errors));
        Assert.Equal(2, errors.Count);
    }
}
