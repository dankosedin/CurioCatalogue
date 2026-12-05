using CurioCatalogue.Core;
using static CurioCatalogue.Core.Tests.DefinedCollectionTests;

namespace CurioCatalogue.Core.Tests;

/// <summary>
/// Definitions that cannot be built (<see cref="CollectionChecks"/>, run by <see cref="DefinedCollection.Build"/>), on the seashells
/// and butterflies of <see cref="DefinedCollectionTests"/>.
/// </summary>
public class CollectionChecksTests
{
    // Keyed by the text the errors must contain. The theory takes only the key: a row of plain strings is a test case of its
    // own, so Stryker sees which lines each row covers (rows of definitions made one test case, its coverage of one row).
    private static readonly Dictionary<string, CollectionDefinition> BadDefinitions = new()
    {
        { "unknown dimension 'colour'", Seashells with { Levels = [new LevelDef("x", ["type"], D(("colour", Drop.Any)), [])] } },
        { "neither keeps nor drops 'color'", Seashells with { Levels = [new LevelDef("x", ["type"], D(), [])] } },
        { "Level 'x' keeps no dimension", Seashells with { Levels = [new LevelDef("x", [], D(("type", Drop.Any), ("color", Drop.Any)), [])] } },
        { "both keeps and drops 'type'", Seashells with { Levels = [new LevelDef("x", ["type", "color"], D(("type", Drop.Max)), [])] } },
        { "No levels", Seashells with { Levels = [] } },
        { "No dimensions", Seashells with { Dimensions = [] } },
        { "Dimension 'type' is defined twice", Seashells with { Dimensions = [.. Seashells.Dimensions, Seashells.Dimensions[0]] } },
        { "Level 'type' is defined twice", Seashells with { Levels = [.. Seashells.Levels, Seashells.Levels[0]] } },
        { "Level 'x': layout 'l' is defined twice", Seashells with
            { Levels = [new LevelDef("x", ["type", "color"], D(), [new LayoutDef("l", [], new Arrangement.InOrder()), new LayoutDef("l", [], new Arrangement.InOrder())])] } },
        { "unknown dimension 'shape'", Seashells with
            { Levels = [new LevelDef("x", ["type", "color"], D(), [new LayoutDef("l", ["shape"], new Arrangement.InOrder())])] } },
        // Five members at most, in the level's order.
        { "Level 'x', layout 'l': 'color' is not one value in members scallop, sundial, turritella, clam, conch", Seashells with
            { Levels = [new LevelDef("x", ["type"], D(("color", Drop.Any)), [new LayoutDef("l", [], new Arrangement.Table("type", "color"))])] } },
        { "no integer x and y in members scallop-latte, scallop-plain, scallop-seafoam, scallop-darkpurple, scallop-cinnamon", Seashells with
            { Levels = [new LevelDef("x", ["type", "color"], D(), [new LayoutDef("l", [], new Arrangement.Shape())])] } },
        // R1a (G3.5): the table must tell the members of a group apart, else two share a cell and one is unseen.
        { "members scallop-latte, scallop-plain, scallop-seafoam, scallop-darkpurple, scallop-cinnamon fall into one cell of the table 'type' x 'type'", Seashells with
            { Levels = [new LevelDef("x", ["type", "color"], D(), [new LayoutDef("l", [], new Arrangement.Table("type", "type"))])] } },
        { "lists 'plain' twice", Seashells with { Dimensions = [new DimensionDef("type", ShellTypes), new DimensionDef("color", ["plain", "plain"])] } },
        { "A rule names an unknown dimension 'colour'", Seashells with
            { Rules = [new AttributeRule(new Dictionary<string, IReadOnlyList<string>> { ["colour"] = ["plain"] }, V())] } },
        // K7 (T3): max with no list of values would follow the source's order, for variants the world's item ids.
        { "drops 'color' as max, but the dimension lists no values", Seashells with
            { Dimensions = [new DimensionDef("type", ShellTypes), new DimensionDef("color", [])],
              Levels = [new LevelDef("x", ["type"], D(("color", Drop.Max)), [])] } },
        // K7: an album with no level chosen stores "".
        { "A level has an empty id", Seashells with { Levels = [new LevelDef("", ["type", "color"], D(), [])] } },
        // L4a: a type in two species would be in two frames, by the order of the map's entries.
        { "maps 'monarch' of 'type' more than once (danaus-plexippus, limenitis-archippus)", Butterflies with
            { Dimensions = [Butterflies.Dimensions[0], ButterflySpecies with
                { Map = Map(("danaus-plexippus", ["monarch"]), ("limenitis-archippus", ["viceroy", "monarch"])) }] } },
        { "maps 'monarch' of 'type' more than once", Butterflies with
            { Dimensions = [Butterflies.Dimensions[0], ButterflySpecies with { Map = Map(("danaus-plexippus", ["monarch", "monarch"])) }] } },
        { "derives from an unknown dimension 'kind'", Butterflies with
            { Dimensions = [Butterflies.Dimensions[0], ButterflySpecies with { From = "kind" }] } },
        { "derives from 'family', which does not come before it", Butterflies with
            { Dimensions = [Butterflies.Dimensions[0], ButterflySpecies with { From = "family" }, Butterflies.Dimensions[2]] } },
        { "derives from 'species', which does not come before it", Butterflies with
            { Dimensions = [Butterflies.Dimensions[0], ButterflySpecies with { From = "species" }] } },
        { "Dimension 'species' derives from 'type' but has no map", Butterflies with
            { Dimensions = [Butterflies.Dimensions[0], ButterflySpecies with { Map = null }] } },
        { "has a map but derives from no dimension", Butterflies with
            { Dimensions = [Butterflies.Dimensions[0], ButterflySpecies with { From = null }] } },
        // A level that keeps neither the type nor the species says what it does with the family's source.
        { "neither keeps nor drops 'species'", Butterflies with
            { Levels = [new LevelDef("x", ["family"], D(("type", Drop.Any), ("rarity", Drop.Any)), [])] } },
    };

    public static TheoryData<string> Whys => new(BadDefinitions.Keys);

    [Theory]
    [MemberData(nameof(Whys))]
    public void A_bad_definition_is_invalid_and_says_why(string why)
    {
        var errors = Errors(DefinedCollection.Build(BadDefinitions[why], ShellPoints));

        Assert.Contains(errors, e => e.Contains(why));
    }

    [Fact]
    public void Members_sharing_a_cell_are_told_once_not_in_every_group()
    {
        // Grouped by type, every group of colours falls into one cell of type x type.
        var definition = Seashells with
            { Levels = [new LevelDef("x", ["type", "color"], D(), [new LayoutDef("l", ["type"], new Arrangement.Table("type", "type"))])] };

        var errors = Errors(DefinedCollection.Build(definition, ShellPoints));

        Assert.Single(errors, e => e.Contains("fall into one cell"));
    }
}
