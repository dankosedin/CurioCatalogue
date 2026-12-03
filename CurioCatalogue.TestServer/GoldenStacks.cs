using System.Text.Json;
using Vintagestory.API.Common;

namespace CurioCatalogue.TestServer;

/// <summary>
/// The reader of the golden sets (docs/tests.md, Golden stacks): the sets under <c>CurioCatalogue.ServerTests/Golden</c>, in the
/// format of <c>GoldenFormat.cs</c>, which the capture writes. Compiled only by <c>TestServer.props</c>: the folder is the test
/// assembly's metadata <c>GoldenRoot</c>.
/// </summary>
internal static class GoldenStacks
{
    /// <summary>The folder of the sets (<c>CurioCatalogue.ServerTests/Golden</c>), written into the test assembly by its project file.</summary>
    static string Root => TestPaths.Get("GoldenRoot");

    /// <summary>The versions that have a set, e.g. "0.1.1".</summary>
    public static IReadOnlyList<string> Versions() => Directory.GetDirectories(Root, "v*").Select(d => Path.GetFileName(d)[1..]).Order().ToList();

    static string Folder(string version) => Path.Combine(Root, "v" + version);

    public static GoldenSet Load(string version) =>
        JsonSerializer.Deserialize<GoldenSet>(File.ReadAllText(Path.Combine(Folder(version), GoldenFiles.Stacks)), GoldenFiles.Read)
        ?? throw new InvalidOperationException($"golden set {version} is empty");

    /// <summary>The config file the release wrote, as text.</summary>
    public static string ConfigText(string version) => File.ReadAllText(Path.Combine(Folder(version), GoldenFiles.Config));

    /// <summary>
    /// The stack as the current code meets it: read from the bytes, and every numeric id of the capture's world replaced by the id
    /// the same code has in this world (<see cref="GoldenIds.Replace"/>). Main thread.
    /// </summary>
    public static ItemStack Read(IWorldAccessor world, GoldenStack golden)
    {
        var stack = new ItemStack(Convert.FromBase64String(golden.Bytes));
        GoldenIds.Replace(world, stack, golden.Ids, golden.Name);
        // Only the stack itself is resolved, as a world resolves a slot's stack when it loads (vsapi InventoryBase.cs:290#ResolveBlockOrItem); the
        // stacks nested in its attributes stay unresolved, as the game leaves them (TreeAttribute.cs:736#ResolveBlockOrItem): the current code must resolve them.
        stack.ResolveBlockOrItem(world);
        return stack;
    }
}
