using System.Text.RegularExpressions;

namespace CurioCatalogue.Tests;

// The guide's settings (docs/guide/, both languages) are the config's: a renamed, added or removed setting fails here.
public class GuideTests
{
    // The settings of 0.1 are only moved on load (MoveLegacy): the guide mentions them, but lists no bullet for them.
    private static readonly string[] Legacy = [nameof(CurioCatalogueConfig.TapestryExclude), nameof(CurioCatalogueConfig.TapestryAdd)];

    public static TheoryData<string, string> Guides() => new()
    {
        { "README.md", "## Configuration" },
        { "README.uk.md", "## Налаштування" },
    };

    private static string[] Lines(string file) => File.ReadAllLines(Path.Combine(AssetsTests.RepoRoot(), "docs", "guide", file));

    private static string[] Section(string file, string heading)
    {
        var section = Lines(file).SkipWhile(line => line != heading).Skip(1).TakeWhile(line => !line.StartsWith("## ")).ToArray();
        Assert.True(section.Length > 0, $"{file} has no section \"{heading}\"");
        return section;
    }

    private static IEnumerable<string> Settings(Type config) => config.GetProperties().Select(p => p.Name);

    /// <summary>The names written as code that look like a setting: `MaxSheets`, not `type` or `["aid-*"]`.</summary>
    private static IEnumerable<string> Names(string text) => Regex.Matches(text, "`([A-Z][A-Za-z]+)`").Select(m => m.Groups[1].Value);

    private static string[] Sorted(IEnumerable<string> names) => names.Distinct().Order(StringComparer.Ordinal).ToArray();

    [Theory]
    [MemberData(nameof(Guides))]
    public void Every_setting_has_its_bullet(string file, string heading)
    {
        var bullets = Section(file, heading).Select(line => Regex.Match(line, "^- `([^`]+)`")).Where(m => m.Success)
            .Select(m => m.Groups[1].Value);

        Assert.Equal(Sorted(Settings(typeof(CurioCatalogueConfig)).Except(Legacy)), Sorted(bullets));
    }

    [Theory]
    [MemberData(nameof(Guides))]
    public void The_collections_bullet_names_every_setting_of_a_collection(string file, string heading)
    {
        var bullet = Assert.Single(Section(file, heading), line => line.StartsWith($"- `{nameof(CurioCatalogueConfig.Collections)}`"));
        var named = Names(bullet).Except(Legacy).Except([nameof(CurioCatalogueConfig.Collections)]);

        Assert.Equal(Sorted(Settings(typeof(CollectionSettings))), Sorted(named));
    }

    [Theory]
    [InlineData("README.md")]
    [InlineData("README.uk.md")]
    public void The_guide_names_no_unknown_setting(string file)
    {
        var known = Settings(typeof(CurioCatalogueConfig)).Concat(Settings(typeof(CollectionSettings))).ToHashSet();

        Assert.Empty(Names(string.Join('\n', Lines(file))).Where(name => !known.Contains(name)));
    }
}
