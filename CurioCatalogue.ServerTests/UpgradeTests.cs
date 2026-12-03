using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Text.Json.Nodes;
using CurioCatalogue.Adapters;
using CurioCatalogue.Core;
using Newtonsoft.Json;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using Vintagestory.Common;

namespace CurioCatalogue.ServerTests;

/// <summary>
/// What players have today must still work after an update: the golden stacks of every released version
/// (<c>Golden/v&lt;version&gt;/</c>, made by that release's own code; docs/tests.md, Golden stacks), read by the current code.
/// The expected values are the capture's inputs (what went into each item), never what the current code reads from it. A stack's
/// ids are replaced by the codes' ids in this world first (<see cref="GoldenStacks.Read"/>), as a world's own ids would be.
/// "Reads" also has to mean "works": one action each on the real item classes, chests and grid (as in
/// <see cref="BookFlowTests"/> and <see cref="CraftingTests"/>).
/// </summary>
[Collection(ServerCollection.Name)]
public class UpgradeTests(GameServerFixture server) : BookTestBase(server)
{
    // The actions use the stacks of one set by name: the 0.1.1 one (a later set gets its own actions when it is made).
    const string V011 = "0.1.1";

    public static IEnumerable<object[]> AllStacks() =>
        GoldenStacks.Versions().SelectMany(v => GoldenStacks.Load(v).Stacks.Select(s => new object[] { v, s.Name }));

    public static IEnumerable<object[]> AllVersions() => GoldenStacks.Versions().Select(v => new object[] { v });

    // ---- reading: what the current code makes of each stack, against what went into it

    /// <summary>What a book or invoice holds, as one comparable text; the expected one is made from the inputs, the observed one from the item.</summary>
    record Seen(string Code, string Mode, int Sheets, string Name, IReadOnlyList<string> Entries, string Album, string Wants = "")
    {
        public override string ToString() => $"{Code} {Mode} sheets={Sheets} name=[{Name}] album=[{Album}] wants=[{Wants}]\n  " + string.Join("\n  ", Entries);
    }

    /// <summary>
    /// What the item should read as. An album's inputs give only what was collected; what is missing, the total and "full" follow the
    /// collection of this world (domain.md, An album follows its collection), so a game or a config that adds or drops a piece does
    /// not turn a correct read red: missing = the members now, less the pieces collected; a collected piece no longer a member is gone.
    /// </summary>
    Seen Expected(GoldenStack golden)
    {
        var inputs = golden.Inputs;
        if (inputs.Book is { } book)
        {
            // The books keep their entries sorted by text, so does the observed side.
            var entries = book.Entries.Select(e => e.ToString());
            string album = "";
            if (book.Album is { } a)
            {
                var (_, members, collected) = InThisWorld(a);
                entries = members.Where(m => !collected.Contains(m));
                album = $"{a.Collection}: collected {collected.Count} of {members.Count}, full {collected.Count == members.Count}";
            }
            return new Seen(inputs.Code, book.Mode, book.Sheets, book.Name, entries.Order(StringComparer.Ordinal).ToList(), album);
        }
        var invoice = inputs.Invoice ?? throw new InvalidOperationException($"{golden.Name}: inputs have neither book nor invoice");
        return new Seen(inputs.Code, invoice.Kind, 0, "", invoice.Lines.Select(e => e.ToString()).ToList(), "", invoice.Wants ?? "");
    }

    /// <summary>
    /// An album's inputs against the collection of this world: its level, the lines of the level's members (each by its first item),
    /// and those of the members it collected that are members still (domain.md, An album follows its collection). A member is
    /// collected when the album took any of its items (a seashell of any colour at the level <c>types</c>).
    /// </summary>
    (CollectionLevel Level, IReadOnlyList<string> Members, IReadOnlySet<string> Collected) InThisWorld(GoldenAlbum a)
    {
        var collection = Mod.Collections.Defined(a.Collection) ?? throw new InvalidOperationException($"no collection {a.Collection}");
        // 0.1 knew one level and stored none: the first.
        var level = a.Level == null ? collection.Levels[0] : collection.Level(a.Level) ?? throw new InvalidOperationException($"{a.Collection} has no level {a.Level}");
        var taken = a.Collected.Select(e => e.ToString()).ToHashSet();
        var members = level.Members.Select(m => (Line: Line(m.Fillers[0], m.Stacks[0], 1),
            Collected: m.Fillers.Select((key, i) => Line(key, m.Stacks[i], 1)).Any(taken.Contains))).ToList();
        return (level, members.Select(m => m.Line).ToList(), members.Where(m => m.Collected).Select(m => m.Line).ToHashSet());
    }

    static string Line(Entry e) => Line(e.Key, e.Sample, e.Count);

    static string Line(ItemKey key, object sample, int count) => new GoldenEntry(key.Code, ((ItemStack)sample).Attributes.GetString("type"), count).ToString();

    Seen Observed(ItemStack stack)
    {
        string code = stack.Collectible.Code.ToString();
        if (stack.Collectible is ItemLedger book)
        {
            if (book.IsAlbum)
            {
                // What an album misses is its level less what it collected: read through the migration of format 1.
                var a = Mod.Store.ReadAlbum(stack);
                var level = (Mod.Store.CollectionOf(a) is { } c ? a.LevelIn(c) : null) ?? throw new InvalidOperationException($"no collection or level for {a.CollectionId}");
                var missing = a.Missing(level);
                var progress = a.Progress(level);
                return new Seen(code, book.LedgerMode.ToString(), a.Sheets, a.Name,
                    missing.Select(m => Line(m.Fillers[0], m.Stacks[0], 1)).Order(StringComparer.Ordinal).ToList(),
                    $"{a.CollectionId}: collected {progress.Collected} of {progress.Total}, full {missing.Count == 0}");
            }
            var ledger = Mod.Store.ReadLedger(stack, book.LedgerMode);
            return new Seen(code, ledger.Mode.ToString(), ledger.Sheets, ledger.Name, ledger.Entries.Values.Select(Line).Order(StringComparer.Ordinal).ToList(), "");
        }
        var invoice = Mod.Store.ReadInvoice(stack, ((ItemInvoice)stack.Collectible).InvoiceKind);
        return new Seen(code, invoice.Kind.ToString(), 0, "", invoice.Entries.Select(Line).ToList(), "", invoice.From is { } from ? $"{from.CollectionId}/{from.Level}" : "");
    }

    void CheckRead(string version, string name)
    {
        var golden = GoldenStacks.Load(version).Stacks.Single(s => s.Name == name);
        var read = GoldenStacks.Read(World, golden);
        // "Not newer": the stored version is one this build writes or an older one, so the item is not refused.
        // The set's own `v` is not compared with a number: a later set holds the version its release wrote (docs/development.md, At each release).
        Assert.False(LedgerStore.IsNewer(read), $"{name}: stored data is newer than LedgerStore.Version");
        Assert.Equal(Expected(golden).ToString(), Observed(read).ToString());
    }

    [Theory]
    [MemberData(nameof(AllStacks))]
    public void Every_golden_stack_is_read_as_what_went_into_it(string version, string name)
    {
        game.OnMain(() => { CheckRead(version, name); return 0; });
    }

    /// <summary>
    /// The reader must replace every id, also where the capture's world and this one happen to agree (the tapestry block has 2053
    /// in both): the same stack, moved into a world where no id is the same (every id shifted, in the bytes and in the map), reads the same.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllStacks))]
    public void Every_golden_stack_reads_the_same_from_a_world_where_no_id_agrees(string version, string name)
    {
        const int Shift = 1_000_000;
        var golden = GoldenStacks.Load(version).Stacks.Single(s => s.Name == name);
        var stack = new ItemStack(Convert.FromBase64String(golden.Bytes));
        ShiftIds(stack, Shift);
        var moved = golden with
        {
            Bytes = Convert.ToBase64String(stack.ToBytes()),
            Ids = golden.Ids.ToDictionary(p => { var (cls, id) = (p.Key.Split(':')[0], int.Parse(p.Key.Split(':')[1])); return $"{cls}:{id + Shift}"; }, p => p.Value),
        };
        game.OnMain(() =>
        {
            var read = GoldenStacks.Read(World, moved);
            Assert.Equal(Expected(golden).ToString(), Observed(read).ToString());
            return 0;
        });
    }

    static void ShiftIds(ItemStack stack, int shift)
    {
        stack.Id += shift;
        ShiftIn(stack.Attributes, shift);
    }

    static void ShiftIn(Vintagestory.API.Datastructures.ITreeAttribute tree, int shift)
    {
        foreach (var (_, value) in tree)
        {
            switch (value)
            {
                case Vintagestory.API.Datastructures.ITreeAttribute sub: ShiftIn(sub, shift); break;
                case Vintagestory.API.Datastructures.TreeArrayAttribute { value: { } array }: foreach (var t in array) ShiftIn(t, shift); break;
                case Vintagestory.API.Datastructures.ItemstackAttribute { value: { } inner }: ShiftIds(inner, shift); break;
            }
        }
    }

    [Theory]
    [MemberData(nameof(AllStacks))]
    public void An_invoice_keeps_where_and_when_it_was_made(string version, string name)
    {
        // Shown in its tooltip and window (invoice-info-origin). Not in the inputs of 0.1.1, so the expected values are taken from
        // the bytes by the game's own tree, at the keys 0.1.1 wrote ("pos", "created"), not by LedgerStore.
        var golden = GoldenStacks.Load(version).Stacks.Single(s => s.Name == name);
        if (golden.Inputs.Invoice == null) return;
        var raw = new ItemStack(Convert.FromBase64String(golden.Bytes)).Attributes.GetTreeAttribute(LedgerStore.RootKey);
        var pos = raw.GetTreeAttribute("pos");
        var expected = (pos.GetInt("x"), pos.GetInt("y"), pos.GetInt("z"), raw.GetDouble("created"));
        Assert.True(expected.Item4 > 0, $"{name}: the set holds no time of making");
        var seen = game.OnMain(() =>
        {
            var stack = GoldenStacks.Read(World, golden);
            var invoice = Mod.Store.ReadInvoice(stack, ((ItemInvoice)stack.Collectible).InvoiceKind);
            return (invoice.Position.X, invoice.Position.Y, invoice.Position.Z, invoice.CreatedTotalDays);
        });
        Assert.Equal(expected, seen);
    }

    // ---- the tooltip: what the player reads about an old item is built from it without an error

    /// <summary>The text of our lang key in English (the server's language), as <c>Lang</c> fills it.</summary>
    static string En(string key, params object[] args) => LangText("en", key.StartsWith(CurioCatalogueModSystem.ModId + ":") ? key[(CurioCatalogueModSystem.ModId.Length + 1)..] : key, args);

    /// <summary>A value of <see cref="EnLine"/> that may be any text.</summary>
    static readonly object AnyText = new();

    /// <summary>A line of our lang key with these values; null for a number not known here (any whole number), <see cref="AnyText"/> for any text.</summary>
    static Regex EnLine(string key, params object?[] args)
    {
        var marks = args.Select((_, i) => $"\u0001{i}\u0001").ToArray<object>();
        string pattern = Regex.Escape(En(key, marks));
        for (int i = 0; i < args.Length; i++)
            pattern = pattern.Replace(Regex.Escape($"\u0001{i}\u0001"),
                args[i] == AnyText ? ".+" : args[i] is { } known ? Regex.Escape(known.ToString()!) : @"-?\d+");
        return new Regex("^" + pattern + "$");
    }

    /// <summary>
    /// The name (<c>GetHeldItemName</c>) and the tooltip (<c>GetHeldItemInfo</c>) of every golden stack, as the client builds them on a
    /// mouse-over (here on the server, in English, as <see cref="TooltipTests"/>). The values come from the inputs: the name, the
    /// sheets, an album's progress against this world's collection, a ledger's entries, an invoice's lines with their counts. The
    /// rest of the wording is <see cref="TooltipTests"/>'s. No line may be a lang key left unfilled.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllStacks))]
    public void Every_golden_stack_has_its_name_and_tooltip(string version, string name)
    {
        var golden = GoldenStacks.Load(version).Stacks.Single(s => s.Name == name);
        var inputs = golden.Inputs;
        var (title, info, maxSheets, entryLimit, progressKey, collectionName, progress) = game.OnMain(() =>
        {
            var stack = GoldenStacks.Read(World, golden);
            var text = new StringBuilder();
            stack.Collectible.GetHeldItemInfo(new DummySlot(stack), text, World, false);
            string? key = null, collection = null;
            (int, int)? counts = null;
            if (inputs.Book?.Album is { } a)
            {
                var (level, members, collected) = InThisWorld(a);
                key = level.Definition.ProgressKey ?? "curiocatalogue:ledger-info-progress";
                collection = Mod.Collections.Defined(a.Collection)!.Definition.NameKey;
                counts = (collected.Count, members.Count);
            }
            return (stack.GetName(), text.ToString().Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries),
                Mod.Config.MaxSheets, Mod.Config.SoftEntryLimit, key, collection, counts);
        });

        Assert.All(info.Prepend(title), line => Assert.DoesNotContain(CurioCatalogueModSystem.ModId + ":", line));
        string path = inputs.Code.Split(':')[1];
        if (inputs.Book is { } book)
        {
            // The kind's name: "item-book-ledger-*" for book-ledger-normal-teal.
            string kind = En("item-book-" + path.Split('-')[1] + "-*");
            Assert.Equal(book.Name.Length > 0 ? book.Name : collectionName != null ? En("album-name", En(collectionName)) : kind, title);
            Assert.Contains(En("ledger-info-sheets", book.Sheets, maxSheets), info);
            if (progress is { } p)
                Assert.Contains(info, l => EnLine(progressKey!, p.Item1, p.Item2, null, null).IsMatch(l));
            else
                Assert.Contains(En("ledger-info-entries", book.Entries.Count, entryLimit), info);
            return;
        }

        var lines = inputs.Invoice!.Lines;
        Assert.Equal(En("item-" + path), title);
        // Where and when it was made, then a line per entry ("3 Г— Tin ingot") up to five, then how many more.
        int origin = Array.FindIndex(info, l => EnLine("invoice-info-origin", null, null, null, null).IsMatch(l));
        Assert.True(origin >= 0, $"{name}: no origin line in\n  {string.Join("\n  ", info)}");
        const int Shown = 5; // ItemInvoice.TooltipLines
        var shown = info.Skip(origin + 1).Take(Math.Min(lines.Count, Shown)).ToList();
        Assert.Equal(Math.Min(lines.Count, Shown), shown.Count);
        for (int i = 0; i < shown.Count; i++)
            Assert.Matches(EnLine("invoice-info-line", lines[i].Count, AnyText), shown[i]);
        Assert.All(shown, l => Assert.DoesNotContain(En("unknown-item", "").Trim(), l));
        if (lines.Count > Shown) Assert.Contains(En("invoice-info-more", lines.Count - Shown), info);
    }

    // ---- reading with the config the release wrote

    static string ConfigFile => Path.Combine(GamePaths.ModConfig, CurioCatalogueModSystem.ConfigFileName);

    [Theory]
    [MemberData(nameof(AllVersions))]
    public void The_config_a_release_wrote_loads_cleanly_keeps_its_keys_and_the_books_read_with_it(string version)
    {
        // The file a player's update finds is the one the release wrote (the mod writes it back every time, ConfigFileTests):
        // its values win over the new defaults, and what the update adds is filled in with defaults.
        string golden = GoldenStacks.ConfigText(version);
        string? original = File.Exists(ConfigFile) ? File.ReadAllText(ConfigFile) : null;
        int mark = game.LogMark();
        try
        {
            Directory.CreateDirectory(GamePaths.ModConfig);
            File.WriteAllText(ConfigFile, golden);
            var loaded = game.OnMain(() => (CurioCatalogueConfig)typeof(CurioCatalogueModSystem)
                .GetMethod("LoadConfig", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [game.Api])!);
            Assert.Empty(LogProblems.Since(game, mark));
            var written = JsonNode.Parse(File.ReadAllText(ConfigFile))!.AsObject();

            // Every key the release wrote is still a setting with the same value: a renamed or dropped setting loses its key at the write-back.
            var old = JsonNode.Parse(golden)!.AsObject();
            foreach (var (key, value) in old)
            {
                // 0.2 moved the tapestry lists into Collections.tapestries (the file loses the old keys, the values stay).
                if (key is "TapestryExclude" or "TapestryAdd")
                {
                    Assert.False(written.ContainsKey(key), $"{key} of {version} was not moved out of the file");
                    Assert.True(JsonNode.DeepEquals(value, written["Collections"]!["tapestries"]![key["Tapestry".Length..]]),
                        $"{key}: {version} wrote {value?.ToJsonString()}, now {written["Collections"]!["tapestries"]!.ToJsonString()}");
                    continue;
                }
                Assert.True(written.ContainsKey(key), $"the setting {key} of {version} is not a setting any more");
                Assert.True(JsonNode.DeepEquals(value, written[key]), $"{key}: {version} wrote {value?.ToJsonString()}, now {written[key]?.ToJsonString()}");
            }
            // A setting the release did not know has its default.
            var defaults = JsonNode.Parse(JsonConvert.SerializeObject(new CurioCatalogueConfig()))!.AsObject();
            foreach (var (key, value) in defaults.Where(p => !old.ContainsKey(p.Key)))
                Assert.True(JsonNode.DeepEquals(value, written[key]), $"{key}: new since {version}, expected its default {value?.ToJsonString()}, got {written[key]?.ToJsonString()}");

            // The books read the same with that config.
            var names = GoldenStacks.Load(version).Stacks.Select(s => s.Name).ToList();
            game.OnMain(() => WithConfig(c => JsonConvert.PopulateObject(JsonConvert.SerializeObject(loaded), c,
                // Replace: a list setting takes the release's list, not the release's added to the default one.
                new JsonSerializerSettings { ObjectCreationHandling = ObjectCreationHandling.Replace }), () =>
            {
                foreach (var name in names) CheckRead(version, name);
                return 0;
            }));
        }
        finally
        {
            if (original != null) File.WriteAllText(ConfigFile, original);
            else File.Delete(ConfigFile);
        }
    }

    [Fact]
    public void An_album_of_0_1_1_keeps_its_progress_when_the_collection_grows()
    {
        // Albums follow their collection (domain.md, Albums and collections): a mod adds a piece, the album's snapshot of 0.1.1 (the
        // stored "members") tells it from a piece already collected. Without the snapshot the new piece would count as collected.
        var golden = GoldenStacks.Load(V011).Stacks.Single(s => s.Name == "album-partial").Inputs.Book!;
        var seen = game.OnMain(() => WithConfig(c => c.Collections["tapestries"].Add = [.. c.Collections["tapestries"].Add, "cc-new-piece"], () =>
        {
            var book = Observed(Golden("album-partial"));
            return (book.Album, book.Sheets, book.Entries.Contains("game:tapestry-north:cc-new-piece x1"), book.Entries.Count);
        }));
        Assert.Equal((
            $"tapestries: collected {golden.Album!.Collected.Count} of {golden.Album.Collected.Count + golden.Entries.Count + 1}, full False",
            golden.Sheets, true, golden.Entries.Count + 1), seen);
    }

    [Theory]
    [InlineData("album-partial")]
    [InlineData("album-full")]
    public void An_album_of_0_1_1_is_written_back_as_format_2_with_every_piece_it_collected(string name)
    {
        // Format 1 is migrated on read; the next server write (here a rename, as the window's request does) stores format 2:
        // what was collected, by member id, with no snapshot and no missing entries (docs/decisions.md, Collections).
        var golden = GoldenStacks.Load(V011).Stacks.Single(s => s.Name == name);
        var collected = golden.Inputs.Book!.Album!.Collected.Select(e => e.Type!).Order(StringComparer.Ordinal).ToList();
        var (raw, read) = game.OnMain(() =>
        {
            var stack = GoldenStacks.Read(World, golden);
            Mod.Store.WriteAlbum(stack, Mod.Store.ReadAlbum(stack) with { Name = "renamed" });
            var tree = stack.Attributes.GetTreeAttribute(LedgerStore.RootKey);
            var album = tree.GetTreeAttribute("album");
            var ids = album["collected"] is Vintagestory.API.Datastructures.TreeArrayAttribute { value: { } lines }
                ? lines.Select(l => l.GetString("id")).ToList() : [];
            return ((tree.GetAsInt("v"), tree["entries"] == null, album["members"] == null, album.GetString("level"), album["unplaced"] == null, ids),
                Observed(stack));
        });

        Assert.Equal((LedgerStore.Version, true, true, "pieces", true), (raw.Item1, raw.Item2, raw.Item3, raw.Item4, raw.Item5));
        // A tapestry member's id is its piece's name (K2): every piece collected in 0.1.1, none more, none lost.
        Assert.Equal(collected, raw.ids);
        var expected = Expected(golden);
        Assert.Equal((expected with { Name = "renamed" }).ToString(), read.ToString());
    }

    [Fact]
    public void An_album_of_0_1_1_written_while_its_collection_is_off_keeps_every_piece_for_when_it_is_on()
    {
        // QA K7 (Q8). The server switched tapestries off; the album of 0.1.1 is written meanwhile (a rename): format 2 with the
        // pieces unplaced. Switched on again, it reads as 0.1.1 had it.
        var golden = GoldenStacks.Load(V011).Stacks.Single(s => s.Name == "album-partial");
        var stack = game.OnMain(() => WithConfig(c => c.Collections["tapestries"].Disabled = true, () =>
        {
            var s = GoldenStacks.Read(World, golden);
            Mod.Store.WriteAlbum(s, Mod.Store.ReadAlbum(s) with { Name = "renamed" });
            return s;
        }));
        var read = game.OnMain(() => Observed(stack));

        Assert.Equal((Expected(golden) with { Name = "renamed" }).ToString(), read.ToString());
    }

    // ---- working: one action on each kind of golden item (the set of 0.1.1)

    ItemStack Golden(string name) => GoldenStacks.Read(World, GoldenStacks.Load(V011).Stacks.Single(s => s.Name == name));

    [Fact]
    public void An_intake_list_of_0_1_1_is_posted_on_a_real_chest_into_a_ledger_of_0_1_1()
    {
        // The list (3 tin ingots, the tapestry ambush2) with the ledger in the off-hand; the chest holds them. Posting moves them
        // to the player, adds the lines to the book and gives the sheet back (domain.md, Invoices).
        var client = FakeClient.Join(game, "upg-post");
        var seen = game.OnMain(() =>
        {
            var player = client.Player;
            var (pos, chest) = TestBlocks.Place(game, "chest-east");
            ((IBlockEntityContainer)chest).Inventory[0].Itemstack = Vanilla("ingot-tin", 3);
            ((IBlockEntityContainer)chest).Inventory[1].Itemstack = Tapestry("ambush2");
            var offhand = player.Entity.LeftHandItemSlot;
            offhand.Itemstack = Golden("ledger");
            var hand = player.InventoryManager.ActiveHotbarSlot;
            hand.Itemstack = Golden("intake-list");

            Click(player, hand, pos);

            var book = Observed(offhand.Itemstack!);
            return (book.Sheets, string.Join(", ", book.Entries), Inventory(player), Contents(chest));
        });
        Assert.Equal((9, "game:ingot-copper x1, game:ingot-iron x1, game:ingot-tin x1, game:tapestry-north:ambush1 x1, game:tapestry-north:ambush2 x1",
            "ingot-tin x3, tapestry-north:ambush2 x1", ""), seen);
    }

    [Fact]
    public void A_pick_list_of_0_1_1_is_filled_from_a_real_chest_into_a_bill_of_materials_of_0_1_1()
    {
        // The pick list (2 copper ingots, an iron ingot) with the bill of materials (2 copper, 4 iron) in the off-hand: the book
        // wants what is still missing (copper done, 3 iron) and gets the sheet back (domain.md, Invoices; BookFlowTests, L3).
        var client = FakeClient.Join(game, "upg-pick");
        var seen = game.OnMain(() =>
        {
            var player = client.Player;
            var (pos, chest) = TestBlocks.Place(game, "chest-east");
            ((IBlockEntityContainer)chest).Inventory[0].Itemstack = Vanilla("ingot-copper", 2);
            ((IBlockEntityContainer)chest).Inventory[1].Itemstack = Vanilla("ingot-iron", 1);
            var offhand = player.Entity.LeftHandItemSlot;
            offhand.Itemstack = Golden("materials");
            var hand = player.InventoryManager.ActiveHotbarSlot;
            hand.Itemstack = Golden("pick-list");

            Click(player, hand, pos);

            var book = Observed(offhand.Itemstack!);
            return (book.Sheets, string.Join(", ", book.Entries), Inventory(player), Contents(chest));
        });
        Assert.Equal((9, "game:ingot-iron x3", "ingot-copper x2, ingot-iron x1", ""), seen);
    }

    [Fact]
    public void A_want_list_of_0_1_1_is_filled_from_a_real_chest()
    {
        // The list names every piece the partial album lacked; the chest has two of them and a piece the list does not name.
        var client = FakeClient.Join(game, "upg-want");
        int lines = GoldenStacks.Load(V011).Stacks.Single(s => s.Name == "want-list").Inputs.Invoice!.Lines.Count;
        var seen = game.OnMain(() =>
        {
            var player = client.Player;
            var (pos, chest) = TestBlocks.Place(game, "chest-east");
            var slots = ((IBlockEntityContainer)chest).Inventory;
            slots[0].Itemstack = Tapestry("nightfall1");
            slots[1].Itemstack = Tapestry("ambush1"); // the album has it already: not on the list
            slots[2].Itemstack = Tapestry("holy2");
            var hand = player.InventoryManager.ActiveHotbarSlot;
            hand.Itemstack = Golden("want-list");

            Click(player, hand, pos);

            return (Observed(hand.Itemstack!).Entries.Count, Inventory(player), Contents(chest));
        });
        Assert.Equal((lines - 2, "tapestry-north:holy2 x1, tapestry-north:nightfall1 x1", "tapestry-north:ambush1 x1"), seen);
    }

    [Fact]
    public void An_album_of_0_1_1_takes_a_new_tapestry_and_leaves_one_it_has()
    {
        var client = FakeClient.Join(game, "upg-album");
        var seen = game.OnMain(() =>
        {
            var player = client.Player;
            var (pos, chest) = TestBlocks.Place(game, "chest-east");
            var slots = ((IBlockEntityContainer)chest).Inventory;
            slots[0].Itemstack = Tapestry("nightfall1");
            slots[1].Itemstack = Tapestry("ambush1"); // collected in the golden album
            var hand = player.InventoryManager.ActiveHotbarSlot;
            hand.Itemstack = Golden("album-partial");
            int missingBefore = Observed(hand.Itemstack).Entries.Count;

            Click(player, hand, pos);

            var after = Observed(hand.Itemstack!);
            // The total follows this world's collection (Expected), not the 88 pieces of the capture's game.
            int total = Pieces.Members.Count;
            return (missingBefore - after.Entries.Count, after.Album.Replace($" of {total},", " of all,"), after.Sheets, Inventory(player), Contents(chest));
        });
        Assert.Equal((1, "tapestries: collected 4 of all, full False", 7, "tapestry-north:nightfall1 x1", "tapestry-north:ambush1 x1"), seen);
    }

    [Fact]
    public void A_ledger_of_0_1_1_with_spent_sheets_is_recharged_in_the_grid()
    {
        // ledger-recharge: the book and parchment; the sheets added are the parchment used (29 + 2), as C4 of CraftingTests.
        var client = FakeClient.Join(game, "upg-recharge");
        var seen = game.OnMain(() =>
        {
            var player = client.Player;
            var grid = (InventoryCraftingGrid)player.InventoryManager.GetOwnInventory(GlobalConstants.craftingInvClassName);
            grid[0].Itemstack = Golden("spent");
            grid[0].MarkDirty();
            grid[1].Itemstack = Vanilla("paper-parchment", 2);
            grid[1].MarkDirty();
            string? recipe = grid.MatchingRecipe?.Name?.Path;

            var mouse = player.InventoryManager.MouseItemSlot;
            var op = new ItemStackMoveOperation(World, EnumMouseButton.Left, 0, EnumMergePriority.AutoMerge) { ActingPlayer = player };
            grid.ActivateSlot(9, mouse, ref op);
            var taken = mouse.Itemstack ?? throw new InvalidOperationException("nothing crafted");
            return (recipe, Describe(taken), Observed(taken).Sheets, grid[1].Empty);
        });
        Assert.Equal(("ledger-recharge", "book-ledger-normal-darkgreen x1", 31, true), seen);
    }
}
