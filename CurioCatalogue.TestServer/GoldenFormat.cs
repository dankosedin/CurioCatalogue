using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;

namespace CurioCatalogue.TestServer;

// The format of a golden set (docs/tests.md, Golden stacks; plan docs/archive/plans-0.2/2026-11-04-backward-compat.md, Decisions
// "B1: the answers", Format and Ids), shared by the capture that writes it (CurioCatalogue.GoldenCapture) and the reader of the
// tests (GoldenStacks). The game's types only: the capture compiles against an old release's DLLs (TestServer.Game.props).
// The tests start from Bytes, replace each id by the id its code has in the test world (GoldenIds.Replace), and compare what the
// current code reads with Inputs. Attributes is for people and never parsed (ToJsonToken is not strict JSON).
// A field added here for a later capture is optional (null when an old set lacks it): old sets are never captured again.

/// <summary>One golden set: the stacks of one release, and what they were made with.</summary>
internal sealed record GoldenSet(string About, string GameVersion, string ModVersion, string ZipSha256, string Captured, IReadOnlyList<GoldenStack> Stacks);

/// <summary>One stack as the release wrote it, and what went into it.</summary>
/// <param name="Bytes"><c>ItemStack.ToBytes</c>, base64, with the numeric ids of the capture's world.</param>
/// <param name="Ids">The code of every numeric id the bytes hold (<c>"item:4505"</c>, <c>"block:2053"</c>), nested stacks and those in tree arrays included.</param>
/// <param name="Attributes">For people; never read.</param>
internal sealed record GoldenStack(string Name, string Code, string Bytes, IReadOnlyDictionary<string, string> Ids, string Attributes, GoldenInputs Inputs);

/// <summary>What went into an item, written by the capture's scenario (never read back from the item): the expected values of the golden tests.</summary>
/// <param name="Made">How it was made, for people.</param>
/// <param name="Code">The item's code the way of making gives (the cover is part of it).</param>
internal sealed record GoldenInputs(string Made, string Code, GoldenBook? Book = null, GoldenInvoice? Invoice = null);

/// <param name="Mode">A <c>LedgerMode</c>: Types, Counts, Album.</param>
/// <param name="Entries">Sorted by code and type; for an album, the members still missing, each by its first item.</param>
internal sealed record GoldenBook(string Mode, int Sheets, string Name, IReadOnlyList<GoldenEntry> Entries, GoldenAlbum? Album = null);

/// <param name="Collected">The items taken in, sorted; for an album of 0.1.1, with <see cref="GoldenBook.Entries"/>, every member of the collection.</param>
/// <param name="Level">The level the album was made at (0.2.0 on); null in 0.1.1, which had one level and stored none.</param>
internal sealed record GoldenAlbum(string Collection, IReadOnlyList<GoldenEntry> Collected, bool Full, string? Level = null);

/// <param name="Kind">An <c>InvoiceKind</c>: Incoming, Outgoing, WantList.</param>
/// <param name="Lines">In the invoice's order; a want list's line by its member's first item.</param>
/// <param name="Wants">A want list of 0.2.0 on: the collection and level whose members its lines ask for (any of a member's items will
/// do), <c>"seashells/types"</c>; null in 0.1.1, whose want lists asked for exactly their items.</param>
internal sealed record GoldenInvoice(string Kind, IReadOnlyList<GoldenEntry> Lines, string? Wants = null);

/// <summary>An item as the books know it here: its code and its <c>type</c> attribute (a tapestry's piece), and how many.</summary>
internal sealed record GoldenEntry(string Code, string? Type, int Count) : IComparable<GoldenEntry>
{
    public static GoldenEntry Of(ItemStack stack, int count) => new(stack.Collectible.Code.ToString(), stack.Attributes.GetString("type"), count);

    public int CompareTo(GoldenEntry? other) => other == null ? 1
        : string.CompareOrdinal(Code, other.Code) is var c and not 0 ? c
        : string.CompareOrdinal(Type, other.Type) is var t and not 0 ? t
        : Count.CompareTo(other.Count);

    public override string ToString() => $"{Code}{(Type == null ? "" : ":" + Type)} x{Count}";
}

/// <summary>The files of a set and how they are written and read.</summary>
internal static class GoldenFiles
{
    public const string Stacks = "stacks.json";
    public const string Config = "curiocatalogue.json";

    /// <summary>As the capture writes a set: readable, names in Cyrillic left as they are.</summary>
    public static readonly JsonSerializerOptions Write = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>
    /// As the tests read a set. Disallow: a field a later capture writes (a new input) and these records do not know fails the
    /// load instead of going unchecked.
    /// </summary>
    public static readonly JsonSerializerOptions Read = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };
}

/// <summary>
/// The numeric ids in a stack (docs/modding.md, Stacks and item identity): its own, and those of the stacks in its attributes (trees,
/// arrays of trees, stack attributes). The capture names them (<see cref="Named"/>); the tests replace them by the ids their codes
/// have in the test world (<see cref="Replace"/>). Both walk the same places. Main thread (the ids are looked up in the world).
/// </summary>
internal static class GoldenIds
{
    /// <summary>The key of an id in <see cref="GoldenStack.Ids"/>: <c>"item:4505"</c>, <c>"block:2053"</c>.</summary>
    public static string Key(EnumItemClass cls, int id) => $"{cls.ToString().ToLowerInvariant()}:{id}";

    /// <summary>The code of every id in a stack read from bytes, resolved in the capture's world only to name them.</summary>
    public static SortedDictionary<string, string> Named(IWorldAccessor world, string name, ItemStack stack)
    {
        var ids = new SortedDictionary<string, string>(StringComparer.Ordinal);
        Walk(stack, inner =>
        {
            inner.ResolveBlockOrItem(world);
            string key = Key(inner.Class, inner.Id);
            string code = inner.Collectible?.Code?.ToString() ?? throw new InvalidOperationException($"{name}: {key} is not in this world");
            if (ids.TryGetValue(key, out var known) && known != code) throw new InvalidOperationException($"{name}: {key} is both {known} and {code}");
            ids[key] = code;
        });
        return ids;
    }

    /// <summary>
    /// Every id of a stack read from bytes replaced by the id the same code has in this world: as a world keeps its ids for ever, a
    /// player's book always meets its own world's ids. Nothing is resolved here.
    /// </summary>
    public static void Replace(IWorldAccessor world, ItemStack stack, IReadOnlyDictionary<string, string> ids, string name) =>
        Walk(stack, inner =>
        {
            string key = Key(inner.Class, inner.Id);
            if (!ids.TryGetValue(key, out var code)) throw new InvalidOperationException($"{name}: the set has no code for {key}");
            var location = new AssetLocation(code);
            CollectibleObject collectible = (inner.Class == EnumItemClass.Block ? world.GetBlock(location) : (CollectibleObject?)world.GetItem(location))
                ?? throw new InvalidOperationException($"{name}: {code} ({key}) is not in this world");
            inner.Id = collectible.Id;
        });

    /// <summary>The stack and every stack nested in its attributes, outer first.</summary>
    static void Walk(ItemStack stack, Action<ItemStack> visit)
    {
        visit(stack);
        InTree(stack.Attributes, visit);
    }

    static void InTree(ITreeAttribute tree, Action<ItemStack> visit)
    {
        foreach (var (_, value) in tree)
        {
            switch (value)
            {
                case ITreeAttribute sub: InTree(sub, visit); break;
                case TreeArrayAttribute { value: { } array }: foreach (var item in array) InTree(item, visit); break;
                case ItemstackAttribute { value: { } inner }: Walk(inner, visit); break;
            }
        }
    }
}
internal static class DeliberateBreak { static System.Type T => typeof(CurioCatalogue.TestServer.BookTestBase); }
