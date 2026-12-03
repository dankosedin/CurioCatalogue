namespace CurioCatalogue.Tests;

/// <summary>A hand-edited config is put right on load, with a line in the log for each correction (code review 28.10.2026).
/// The admin reads those lines, so they are checked word for word.</summary>
public class ConfigTests
{
    [Fact]
    public void Defaults_are_the_documented_ones_and_need_no_correction()
    {
        // The guide's config section names these defaults (docs/guide/README.md, Configuration).
        var config = new CurioCatalogueConfig();

        Assert.Equal((32, 500, false, false), (config.MaxSheets, config.SoftEntryLimit, config.ConsumeSheets, config.Diagnostics));
        Assert.Equal(["durability"], config.ExtraIgnoredAttributes);
        Assert.Equal(["tapestries"], config.Collections.Keys);
        Assert.Empty(config.Correct());
    }

    [Fact]
    public void Limits_below_one_become_one()
    {
        var config = new CurioCatalogueConfig { MaxSheets = 0, SoftEntryLimit = -5 };

        var fixes = config.Correct();

        Assert.Equal((1, 1), (config.MaxSheets, config.SoftEntryLimit));
        Assert.Equal(["MaxSheets 0 is below 1, using 1", "SoftEntryLimit -5 is below 1, using 1"], fixes);
        Assert.Empty(new CurioCatalogueConfig { MaxSheets = 1, SoftEntryLimit = 1 }.Correct());
    }

    [Fact]
    public void Missing_lists_become_empty()
    {
        // "ExtraIgnoredAttributes": null in the file reads as null: the game uses JsonConvert.DeserializeObject with default settings
        // (decompiled Vintagestory.Common.APIBase.LoadModConfig), which sets an explicit null over the default.
        var config = new CurioCatalogueConfig
        {
            ExtraIgnoredAttributes = null!,
            Collections = new() { ["tapestries"] = new() { Exclude = null!, Add = null! }, ["ores"] = null! },
        };

        var fixes = config.Correct();

        Assert.Equal([
            "ExtraIgnoredAttributes is null, using an empty list",
            "Collections.tapestries.Exclude is null, using an empty list",
            "Collections.tapestries.Add is null, using an empty list",
            "Collections.ores is null, using the defaults",
        ], fixes);
        Assert.Empty(config.ExtraIgnoredAttributes);
        Assert.Empty(config.Collections["tapestries"].Exclude);
        Assert.Empty(config.Collections["tapestries"].Add);
        Assert.False(config.Collections["ores"].Disabled);
    }

    [Fact]
    public void Missing_collections_become_none()
    {
        var config = new CurioCatalogueConfig { Collections = null! };

        Assert.Equal(["Collections is null, using none"], config.Correct());
        Assert.Empty(config.Collections);
    }

    [Fact]
    public void A_null_inside_a_collections_list_is_dropped()
    {
        // K7 (R1, C1): [ "aid-*", null ] in the file (a stray comma) reads with the null kept (Newtonsoft's default), and a null
        // pattern would throw when the collection is built.
        var config = Newtonsoft.Json.JsonConvert.DeserializeObject<CurioCatalogueConfig>(
            """{ "Collections": { "tapestries": { "Exclude": [ "aid-*", null ], "Add": [ null ] } } }""")!;

        var fixes = config.Correct();

        Assert.Equal([
            "Collections.tapestries.Exclude has an empty entry (null), dropped",
            "Collections.tapestries.Add has an empty entry (null), dropped",
        ], fixes);
        Assert.Equal(["aid-*"], config.Collections["tapestries"].Exclude);
        Assert.Empty(config.Collections["tapestries"].Add);
    }

    [Fact]
    public void The_tapestry_settings_of_0_1_move_into_the_collections_section_and_are_cleared()
    {
        var config = new CurioCatalogueConfig { TapestryExclude = ["aid-*", "symptoms*"], TapestryAdd = ["mymod-banner", "mymod-pennant"] };
        config.Collections["tapestries"].Exclude = ["glider*"];
        config.Collections["tapestries"].Add = ["mymod-flag"];

        var moved = config.MoveLegacy();

        Assert.Equal([
            "TapestryExclude [aid-*, symptoms*] moved to Collections.tapestries.Exclude",
            "TapestryAdd [mymod-banner, mymod-pennant] moved to Collections.tapestries.Add",
        ], moved);
        Assert.Equal(["glider*", "aid-*", "symptoms*"], config.Collections["tapestries"].Exclude);
        Assert.Equal(["mymod-flag", "mymod-banner", "mymod-pennant"], config.Collections["tapestries"].Add);
        Assert.Null(config.TapestryExclude);
        Assert.Null(config.TapestryAdd);
        Assert.Empty(config.MoveLegacy()); // once
    }

    [Fact]
    public void The_tapestry_settings_of_0_1_move_into_a_section_that_is_null_or_has_null_lists()
    {
        // MoveLegacy runs before Correct, so it meets a hand-edited file as it is.
        var nullSection = new CurioCatalogueConfig { Collections = new() { ["tapestries"] = null! }, TapestryExclude = ["aid-*"] };
        var nullLists = new CurioCatalogueConfig { TapestryExclude = ["aid-*"], TapestryAdd = ["mymod-banner"] };
        nullLists.Collections["tapestries"].Exclude = null!;
        nullLists.Collections["tapestries"].Add = null!;

        Assert.Single(nullSection.MoveLegacy());
        Assert.Equal(2, nullLists.MoveLegacy().Count);

        Assert.Equal(["aid-*"], nullSection.Collections["tapestries"].Exclude);
        Assert.Equal(["aid-*"], nullLists.Collections["tapestries"].Exclude);
        Assert.Equal(["mymod-banner"], nullLists.Collections["tapestries"].Add);
    }

    [Fact]
    public void Without_the_settings_of_0_1_nothing_is_added()
    {
        var config = new CurioCatalogueConfig { Collections = [] };

        Assert.Empty(config.MoveLegacy());
        Assert.Empty(config.Collections); // no section made for tapestries
    }

    [Fact]
    public void Empty_tapestry_settings_of_0_1_are_cleared_without_a_line_for_the_log()
    {
        // H14 of K7: 0.1.1 writes both as empty lists, so every upgraded server would log two moves of nothing.
        var config = new CurioCatalogueConfig { TapestryExclude = [], TapestryAdd = [] };

        Assert.Empty(config.MoveLegacy());
        Assert.Null(config.TapestryExclude);
        Assert.Null(config.TapestryAdd);
        Assert.Empty(config.Collections["tapestries"].Exclude);
    }

    [Fact]
    public void The_legacy_keys_leave_the_file_once_moved()
    {
        var config = new CurioCatalogueConfig { TapestryExclude = ["aid-*"] };
        config.MoveLegacy();

        var json = Newtonsoft.Json.JsonConvert.SerializeObject(config);

        Assert.DoesNotContain("TapestryExclude", json);
        Assert.DoesNotContain("TapestryAdd", json);
        Assert.Contains("\"Exclude\":[\"aid-*\"]", json);
    }
}
