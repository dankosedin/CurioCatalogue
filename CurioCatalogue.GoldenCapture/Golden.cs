using System.Text.Json;
using Vintagestory.API.Common;
using Vintagestory.API.Config;

namespace CurioCatalogue.GoldenCapture;

/// <summary>
/// Writes a golden set in the format of <c>CurioCatalogue.TestServer/GoldenFormat.cs</c>, which the tests read (<c>GoldenStacks</c>).
/// </summary>
static class Golden
{
    const string About = "Golden stacks: items made by this release of the mod in a test server, read by UpgradeTests (docs/tests.md, Golden stacks). " +
        "Bytes: ItemStack.ToBytes, base64, with the numeric ids of the capture's world; Ids: the code of each of them. Inputs: what went into each item, the expected values. " +
        "Attributes: for people only. Never edit or capture a set again.";

    /// <summary>The stack as it is now, for the set (main thread: the ids are resolved in the world).</summary>
    public static GoldenStack Of(IWorldAccessor world, string name, ItemStack stack, GoldenInputs inputs)
    {
        byte[] bytes = stack.ToBytes();
        var ids = GoldenIds.Named(world, name, new ItemStack(bytes));
        return new GoldenStack(name, stack.Collectible.Code.ToString(), Convert.ToBase64String(bytes), ids, stack.Attributes.ToJsonToken(), inputs);
    }

    public static void Write(string folder, GameServerFixture server, IReadOnlyList<GoldenStack> stacks, byte[] config)
    {
        var set = new GoldenSet(About, GameVersion.ShortGameVersion, server.Api.ModLoader.GetMod("curiocatalogue").Info.Version,
            TestPaths.Get("ReleaseSha256").ToLowerInvariant(), DateTime.Now.ToString("yyyy-MM-dd"), stacks);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, GoldenFiles.Stacks), JsonSerializer.Serialize(set, GoldenFiles.Write) + "\n");
        File.WriteAllBytes(Path.Combine(folder, GoldenFiles.Config), config); // untouched
    }
}
