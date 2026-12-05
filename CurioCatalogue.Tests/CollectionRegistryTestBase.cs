using NSubstitute;
using Newtonsoft.Json.Linq;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;

namespace CurioCatalogue.Tests;

/// <summary>What the tests of the registry share: our tapestry definition, assets of other domains, the logged lines.</summary>
public abstract class CollectionRegistryTestBase
{
    private protected readonly GameWorld game = new();

    protected readonly StackKeys keys;
    protected readonly Block tapestry;
    protected readonly List<DefinitionAsset> assets = [];

    protected CollectionRegistryTestBase()
    {
        keys = new StackKeys(game.World, ["durability"]);
        tapestry = game.Block("tapestry-north");
        // Assumption: the tapestry block lists its pictures in the "sizes" attribute, name → "WxH"
        // (assets/survival/blocktypes/cloth/tapestry.json; modding.md, Vanilla content we rely on).
        tapestry.Attributes = new JsonObject(JToken.Parse("{ sizes: { ambush: '3x1', 'aid-arm': '1x2', notice: '1x1' } }"));
        // Our own definition, as shipped.
        Add("curiocatalogue", "tapestries", File.ReadAllText(Path.Combine(AssetsTests.AssetsFolder, "config", "curiocatalogue", "collections", "tapestries.json")));
    }

    protected void Add(string domain, string id, string json)
    {

        assets.Add(new DefinitionAsset(new AssetLocation(domain, $"{CollectionRegistry.DefinitionsPath}{id}.json"), json));
    }

    protected CollectionRegistry Registry(CollectionSettings? tapestries = null, Dictionary<string, CollectionSettings>? settings = null) =>
        new(game.World, keys, settings ?? new() { [CollectionRegistry.TapestriesId] = tapestries ?? new() }, () => assets);

    protected ItemStack Tapestry(string type)
    {
        var stack = new ItemStack(tapestry);
        stack.Attributes.SetString("type", type);
        return stack;
    }

    /// <summary>The tapestries' one level, the pieces; null when there is no tapestry collection.</summary>
    protected static CollectionLevel? Pieces(CollectionRegistry registry) => registry.Defined(CollectionRegistry.TapestriesId)?.Levels.Single();

    /// <summary>The lines the registry logged as errors: the format and its arguments, joined.</summary>
    protected List<string> Errors() => Logged(nameof(ILogger.Error));

    protected List<string> Warnings() => Logged(nameof(ILogger.Warning));

    /// <summary>A problem's text as <see cref="Errors"/> and <see cref="Warnings"/> give it (ProblemLog's format, then the text).</summary>
    protected static string Line(string text) => "[CurioCatalogue] {0} " + text;

    protected List<string> Logged(string method) => game.Api.Logger.ReceivedCalls()
        .Where(c => c.GetMethodInfo().Name == method)
        .Select(c => string.Join(" ", c.GetArguments().SelectMany(a => a is object?[] arguments ? arguments : [a]).Select(a => a?.ToString())))
        .ToList();

    protected const string Ores = """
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

    protected void Codes(params string[] codes)
    {
        var all = codes.Select(c => (CollectibleObject)game.Item(c)).ToList();
        all.Add(game.Item("ingot-iron"));
        game.World.Collectibles.Returns(all);
    }

    // L4a: a dimension derived by a table, and one derived from it; the level keeps the source and says nothing of them.
    protected const string Moths = """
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
}
