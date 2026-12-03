using Xunit.Abstractions;

namespace CurioCatalogue.CompatTests;

/// <summary>
/// The game server with our mod, the pinned other mods (<see cref="PinnedMods"/>) and our test mods (<see cref="TestMods"/>), one
/// for all tests of this project.
/// </summary>
public sealed class CompatServerFixture : GameServerFixture
{
    public CompatServerFixture(IMessageSink diagnostics) : base([.. PinnedMods.Fetch(), .. TestMods.All()], diagnostics)
    {
        // The test mod's ccores reads codes that are both an ore block and its item, and warns of each. The registry is built at its
        // first use: built here, so the warnings are declared once and not left to whichever test comes first.
        int mark = LogMark();
        OnMain(() => Api.ModLoader.GetModSystem<CurioCatalogueModSystem>().Collections.All.Count);
        ExpectProblems(mark, "collection 'ccores': ");
    }
}

[CollectionDefinition(Name)]
public class CompatCollection : ICollectionFixture<CompatServerFixture>
{
    public const string Name = "game server with other mods";
}
