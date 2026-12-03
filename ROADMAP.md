# Roadmap

What may come after 0.1.0, and roughly when. Why the mod exists and what it will not do: `DESIGN.md`.

**Horizons:**
- **Next:** what we work on, grouped by release, in this order within a release.
- **Later:** wanted; order not decided.
- **Maybe:** ideas without promises, often because the design space or the research is too large to judge yet.
- **When pigs fly:** ideas we would rather not build; only on strong demand.
- **Done:** at the very bottom; what was released, with links to its plans.

**Update** when an idea comes up (put it under a horizon, with a line on why) or a decision moves it. When an idea gets its own plan
in `docs/plans/`, replace its line with a link. When a release or a plan is done, move its section to Done. Priorities follow
playtests and players' feedback.

## Next

### 0.3: recipes, invoices and hygiene

Decided by the author (29.11.2026): the hygiene that has piled up, recipes into a bill of materials (with template entries and
books as a sum type, which change the data model together) and invoices, which the new planner touches anyway. Four plans,
all written before any step is taken, in this order: recipes, invoices, config and the client, the release.

**Plan 1. Recipes into a bill of materials** (the killer feature of the bill of materials):
- **from the handbook:** a button on a recipe's page puts its ingredients into the bill of materials; pages of other mods' items
  need a Harmony patch of the handbook (`docs/modding.md`, Handbook);
- **into raw materials:** "5 barrels" becomes boards and hoops; needs a choice when an item has several recipes;
- **template entries** ("any boards"): vanilla ingredients are often wildcards, so expanding recipes needs them. The deepest
  change to the core (exact `ItemKey` matching, which stack a transfer takes), so it is done early, with this feature.
- **The planner for it** (R1, G8): `Transfer.PlanWhatFits` takes an option whole from one key and a key to one line
  (`InvoicePoster.FullyMoved` relies on it). A third planner, crediting by line index, comes with template lines (the
  architect's probe: "5 planks" from 3 oak and 2 pine, or an exact and a template line on one item, are not planned right today).
- **Books as a sum type** (28.10.2026): `LedgerBook | MaterialsBook | Album` instead of one `Ledger` with a `Mode` and an `AlbumInfo`
  that only an album has. An album then cannot be asked for an invoice at all, and the `InvalidOperationException`s in `Ledger`
  go. A deep change of the core and of how books are stored: done together with template entries, which change the data model
  anyway (README warns that the model may change). Review, 28.10.2026: then also the variant (`book-album-*`) as the only sign of
  an album (today the `album` attribute tree says it too, `docs/architecture.md` rejected two sources), and a typed sample instead
  of `Entry.Sample` as `object` with casts to `ItemStack` all over the adapters.
- **Editing a bill of materials in its window:** add, remove, change counts. An album is never edited (its collection decides).
- **A new window for the bill of materials** (the album view plan, A2, 07.11.2026): a compact header as the album's (the name with
  a pencil, the sheets as parchment, facts as elements), with what a bill of materials needs (counts, sorting by count, editing).

**Plan 2. Invoices:**
- **Names from the book.** A want list from the album "Danko's tapestries" is called "Want list for: Danko's tapestries"; the same
  for invoices from a named book.
- **No coordinates on an invoice** (players' round, 31.10.2026): its tooltip shows where it was made (coordinates from spawn)
  to whoever holds it, which leaks a base's place on servers that hide coordinates. Show the chest's label if it has one,
  else nothing.
- **Partial posting for every invoice,** as the want list already does: what is there and fits moves, the invoice stays shorter.
  Open: by default or with another gesture (today "missing, nothing moves" is a useful signal for an outgoing invoice); a partly
  posted incoming invoice records only what moved.

**Plan 3. Config and the client:**
- **The server's config sent to clients** (review, 28.10.2026). Each side reads its own `ModConfig` file and the game does not
  sync them (vsapi `ICoreAPI.cs:146#StoreModConfig`). The client then builds its own tapestry collection, item identity and sheet limits: album
  progress, missing lists, tooltips and the recharge recipe differ from what the server does. Fix: one packet on join with the
  gameplay settings, used by the client instead of its file. Until then README asks admins to hand out the same file.
- **Settings in ConfigLib's window** (the author, 04.11.2026; research in the collections design plan, C5). A soft integration
  with no code dependency: an asset `config/configlib-patches.json` with `"file": "curiocatalogue.json"` (ConfigLib edits our
  file in place), the scalars first (`MaxSheets`, `SoftEntryLimit`, `ConsumeSheets`, `Diagnostics`), and a listener on the game's
  event bus (`configlib:curiocatalogue:config-saved`) that rebuilds what the config feeds. After the server's config sent to
  clients (above): ConfigLib does not change the file a client reads. A test that every path in the asset exists in
  the config class. To check first: two writers of one file (our write-back on start, ConfigLib's) and what ConfigLib does
  with a file that does not parse. Needs one `Reconfigure()` that rebuilds what the config feeds, and a second look at what a
  restart still has to do: `Disabled`, `Exclude` and `Add` of a collection need one today (the recipes are changed once, at
  `AssetsFinalize`), and the settings packet would be sent again to the players online (R1, G8).
- **All player messages built by the client,** in its language and with its key bindings: the server sends a code, numbers and
  stacks (as `ModNetwork.MissingItemsRefusal` does). Today the server translates our texts itself (`docs/architecture.md`,
  principle 2); only rebound keys show wrong. Partial posting (plan 2) touches these messages anyway. Review, 28.10.2026: messages
  are spread over `ItemLedger`, `ItemInvoice`, `ModNetwork` and `EmptyHandGesture`; one `Outcome` packet (handing out new items
  is one helper since F2 of the fixes plan, `HandOut`). Code review of
  0.1.1: the messages after making a list (`invoice-made`, `wantlist-made`) name "Shift" as written, while the tooltip follows a
  rebinding; research how the client could name the key there.
- **A hotkey for the book's window** (review, 28.10.2026): today it opens only on right click into the air, which is hard to
  find in a cellar or at a workbench.

**Plan 4. The release** (written last: it gathers the steps of the other three):
- **The golden stacks of 0.2.0, first** (the author, 11.11.2026): captured from the release zip of 0.2.0 before the sum type changes
  how books are stored, with what the code review of the backward-compatibility plan (B6, 04.11.2026) left for that capture:
  - **One file for the golden format:** the capture's records and id walk (`Golden.cs`) and the reader's (`GoldenStacks.cs`)
    use only the game's types, so they can be one shared file; decided when the capture is rewritten for 0.2.0.
  - **The tooltip of every golden stack** built by a test (`GetHeldItemInfo`, as `TooltipTests`): today U3 and U4 check the data
    the tooltip and the window show, not that they are built from an old item without an error.
  - **The capture built by CI** (not run): one cached download of the release zip, so that a change to a shared fixture file
    that breaks the capture shows in the pull request, not at the release.
- **A refactor by principle 8 before plans 1 and 2** (code review of 0.2, R1, G7): `AlbumDialog`, `AlbumPageElement`,
  `DefinedCollection`, `AlbumPages` and the helpers of `ItemInvoice` have grown past what is read whole; split them (one job
  each) as their own change, before recipes and invoices land in them. The server's config line in the log names the album
  header too (a small change in the same pass).
- **A clean log over the whole test run** (code review of the server tests, T18, 03.11.2026): today the server tests check the log of the
  start and of a few actions; an error the mod logs in the middle of another test (e.g. `InvoicePoster`'s "Planned to move …") goes
  unseen. A check at the end of the run, with the tests that make the mod log on purpose declaring their lines. First find out how xUnit
  reports a failure in a collection fixture's `Dispose` and whether `dotnet test` turns red on it.
- **The guide's config keys checked** (G6 of the mod description plan, 12.11.2026): `docs/guide/` lists every key of
  `ModConfig/curiocatalogue.json`, written by hand; a test that the keys named there are the fields of the config class, so a new or
  renamed setting cannot go unseen.
- **Wrappers in `docs/tests.md`** (22.11.2026): it says concrete game classes without virtual members are wrapped "behind a small
  interface of our own", but the only such wrapper is a delegate (`ModSystemBlockReinforcement.IsLockedForInteract` passed as
  `Func<BlockPos, IPlayer, bool>` into `ContainerAccess`). Fix the doc, or the code if an interface is the intended rule.
- **The dedicated server pass of 0.2** (R4f of the 0.2 release plan, skipped): the main gestures with a `uk` client, a switched-off
  collection, a claimed chest as a real access check; taken into the functional pass of 0.3.
- Then as for 0.2: code review, texts, screenshots, the in-game pass, the players' round, the release.

### After 0.3

1. **Custom collections.** The player writes what a full set is (search in the book's window, the handbook) and turns the book into
   an album of that collection: progress, taking only new items, want lists. Covers everything the mod has no built-in collection
   for. New: the collection lives in the item, not in `CollectionRegistry`. Brings **search in the book's window** with it.
   To decide before its core (code review of 0.2, R1, G8): a want list stores only the collection id and the member ids, so one
   made from a custom album loses "any of" at another player, whose game lacks that collection (decide the want list's format
   first); and a collection builder out of `CollectionRegistry.Build`, which builds only from a registered definition today.
   Also by item 1: the by-id lookups (title, source, layout key, tooltip) are rerouted to the collection the item carries (G7).
2. **Chests on boats** (an entity's inventory). The author loves boats. Costlier than it looks (review, 28.10.2026): "a container"
   is a block position everywhere (the network request, `InvoiceMaker` / `InvoicePoster`, `ContainerAccess`, hints as a
   `BlockBehavior`, the invoice's saved position). First a `ContainerTarget` (block | entity) behind `ContainerReader` and
   `ContainerAccess`; the access rule for an entity's inventory needs research.

## Later

**Albums and collections**
- **Exhibits:** record a collection where it is displayed, without moving it: tapestries on walls, butterflies on shelves and in
  display cases, other wall-hung things, and mods that add display blocks. A lot of work: many block kinds. Pieces displayed by
  others count too: the collection is the items, the album only a way to look at it. Butterflies lie mostly in such blocks: a
  collector on the author's server keeps them both in chests and on wall plaques (Butterfly Displays, 04.11.2026); vanilla shelves,
  display cases and all three butterfly display mods are `BlockEntityDisplay` inventories (the collections design plan, C3).
  Plants too: a planted berry bush or fruit tree is "a cutting on the wall", it keeps the cutting's type and traits (the author,
  04.11.2026; the collections design plan, C4).
- **More collections,** from players' feedback. Noted by the author (31.10.2026): **fish**, **fruit trees** and **berry
  bushes**. Open for each: what one piece is (a species? a fruit or a sapling?) and whether it can lie in a chest at all.
  Suggested in the ModDB comments of 0.2 (20.11.2026): **clothing sets** (open: what a set is, a vanilla one or a mod's, and whether
  the collection is the set's pieces or the sets) and **flowers** (open: which flowers, and whether a picked flower is an item
  that keeps its kind, as the cutting of a plant does, see Exhibits above).
- **Can the tapestry collection be completed?** (review, 28.10.2026) Some pieces in the game's `sizes` have index `-1` and are not
  in `tapestryGroups` (lore tapestries: `aid-*`, `glider`, `symptoms` and others). If survival never gives them, "the collection
  is complete" is out of reach, while README promises 88 pieces. Research in game and in the worldgen schematics, together with
  butterflies (done in 0.2) and decorating a complete album.
- **Tapestries of other mods** (found 02.11.2026, plan 2026-11-02-server-tests, T17). The album counts what extends `sizes` of
  `game:tapestry`, but the mods that add tapestries today add blocks of their own, class `BlockTapestry` with their own `sizes`:
  Craftable Companion (`craftablecompanion:tapestry-*`, one 2×2 picture sold by the artisan) and Astria Porta
  (`astriaporta:astriaportatapestry-*`, two pictures found in its ruins). Open: count every `BlockTapestry` block (one collection,
  or one per mod?), what such a stack drops as, and whether players want it. A pinned compatibility test then. The `tapestry` source would take the prefix of the names from the
  block's `FirstCodePart` and the flat image's path from the block's texture (today both are the game's: `game:tapestry-{value}`,
  `game:textures/block/cloth/tapestry/`; R1, G3.1).
- **Decorating a complete album:** golden corners or a seal on the cover for a full collection, a decorated page for a complete
  picture, maybe steps (25 / 50 / 100 %). On the book itself it depends on our own book model (see Spin-off ideas); in the window it does not.

**Books**
- **The ledger's last operations, with undo,** instead of editing it by hand. Open: undo forgets that an invoice was posted; items
  that moved stay where they are.

- **Books from the creative inventory** (review, 28.10.2026). They have no data: a book has 0 sheets, an album follows no
  collection and says "the collection is complete". Defaults with sheets would break how the handbook shows the recipes, so 0.1.0
  leaves it as it is. Open: hide them from the creative inventory, or defaults that keep the handbook working. Lists: out of the creative inventory in 0.2 (item 7, F3);
  a blank list is refused and cancels to nothing since 0.1.1.

**Containers**
- **More vanilla containers** for invoices: cabinets, shelves and other blocks with an inventory that we now refuse as "not supported yet".

**Interface**
- **Highlighting in a container's window:** with an invoice in hand, the slots it lists; with an album, what is new for the
  collection; with a want list, what it asks for. One mechanism for all three.
- **Knowing what the album lacks without carrying the book** (first ModDB comment, 29.10.2026: "must I carry the book to check
  a piece?"). The highlighting above needs the book in the inventory, which costs the materials for the book and an inventory slot,
  too much to carry only for a hint. Wanted: the same hint ("in the album: have / missing") for a cheap price. Ideas to weigh
  (not decided):
  - **a list of the want lists** the player has made, readable somewhere other than the inventory;
  - **a dynamic page in the handbook** with the state of the collections (needs a Harmony patch of the handbook, `docs/modding.md`;
    the handbook knows only recipes today);
  - **a cheap thing that gives the hint,** e.g. a worn item or a one-time resource instead of the whole book ("magic"); open whether
    it takes an inventory slot or a clothing slot, and what it needs to be made.
  Open: where the album's data comes from when the book is not in the inventory (the data lives in the item, `DESIGN.md`).

- **A new window for the ledger** (the album view plan, A2, 07.11.2026): the album gets a window of its own in 0.2, the ledger
  keeps today's. Its turn: a compact header as the album's (the name with a pencil, the sheets as parchment, facts as elements),
  and what else a ledger's window needs, designed for it.

**Access and ownership**
- **Locks on books.** Protect the book itself, e.g. a guild ledger on a shelf: everyone reads, only the owner and those allowed post
  and edit. Open: what is protected (reading, changing, making invoices), how access is given (a vanilla padlock, owner = who put
  it on, as with chests), how the lock looks.

**Technical**
- **Tests for the client code** (review, 28.10.2026; narrowed by the coverage review, 03.11.2026: the gestures, crafting hooks and tooltips
  of the item classes now have server tests): the windows (`Gui/`), the hints over containers (`LedgerHintsBehavior`), `HandbookIndexFix` and
  the client side of the gestures run only in game (A1, A8, A9, C7–C9, T1 of `functional.md`). Pull their decisions out into testable code
  first (as the invoice's fate in the 0.1.0 fixes).
- **Known log noise per test project** (the same review): `LogProblems.KnownNoise` is shared by the server and the compatibility tests.
  When a second pinned mod brings noise of its own, give each fixture its own list, so another mod's pattern cannot hide our warning.
- **`HandbookIndexFix` touches shared index entries** (review, 28.10.2026): it replaces the sample stack of every ingredient entry
  that one of our recipes uses, so another mod's clutter-based recipe may show a plain sample in the handbook. A known risk; look
  at it when someone reports it or when the game changes the index.
- **The review procedure, next ideas** (`docs/review.md`): tests from the C# expert as proof of a bug; a security role first in
  line for outside pull requests (calls out of the game, processes, build scripts, new dependencies) before anyone builds them;
  a check that the code does what `DESIGN.md`, the READMEs and the lang texts say.

## Maybe

- **Rarity in the album:** a frame by rarity in the stamp-album view, as real stamp and coin catalogues show it. Large design space:
  computed from the game (loot table weights, butterfly spawn by climate; needs research) or set in the collection's config.
  Rarity is a property of a cell, not a dimension; perhaps a sort key. Several tiers (e.g. rare, epic, legendary), decided with
  the feature (the author, 04.11.2026). Butterflies carry it in their assets: six steps of spawn chance (the collections design
  plan, C3); 0.2 shows them as a layout of the butterfly album by those steps (the album polish plan, L4a). The mark on a cell is a coloured corner, the tier its colour (the album view plan, A2, 07.11.2026); a frame or a foil
  effect, as on MTG cards, are ideas for the feature.
- **Butterflies by species:** a second level of the butterfly album, 109 members, any form of a species fills one (male,
  female, a colour morph, a season). Data only once the species is a dimension (the album polish plan, L4a, 11.11.2026). With it an "other" bucket for the butterflies of mods that the family map does not
  list: today each gets a tab of its own (R1, G3.9).
- **An album that improves:** one cell per kind holding the best specimen, with a quality order: e.g. per berry bush type the
  cutting with the most good traits and no bad ones; a better one found replaces the one kept (the author, 04.11.2026). Another
  kind of album beside "is it collected"; the berry bush traits in the collections design plan, C4.
- **Catch and Release: Butterflies** (integration target): an album of live butterflies, `game:creature-butterfly-{type}`, which
  that mod's net gives and its cages hold. A collection of its own, never mixed with the dead one (the collections design plan,
  Decisions). Not on the author's server (04.11.2026).
- **Parcels:** our own container, in several sizes. Posting an invoice packs the items into it instead of the inventory, and the
  invoice goes with the parcel; at the destination a book posts it and unpacks. Put on a cart or into a boat, trade becomes physical.
  A strong idea; the priority is for later. The mod still sets no prices: trading stays between players. Research: an item with
  contents (as baskets, `IHeldBag`) in boats, display blocks and other mods.
- **Losing the sheet with a lost invoice** (hardcore, on top of `ConsumeSheets`).
- **Items lying on the ground** as a container: nothing to click on, each item entity has its own access check; little use.
- **Books in schematics: research, not a planned change** (03.11.2026, while building the screenshot studio). A book's
  entries are item stacks in a tree array (`entries: [ {stack, count} ]`, also the album's `members`); when a schematic is
  pasted (WorldEdit, worldgen structures, perhaps other mods' blueprints), the game remaps item ids only in nested trees,
  not in arrays (vsapi `Collectible.OnLoadCollectibleMappings`). So a book carried in a schematic into a world with
  another mod set may point at other items. Checked only with the same mods (it works). To find out: does it happen in
  game with a different mod set; which ways of moving blocks between worlds players use; whether `ItemLedger` and
  `ItemInvoice` should remap their own entries (`OnStore`/`OnLoadCollectibleMappings`) or store them otherwise.

## When pigs fly

- **Album copies** (album + parchment) or **a shared album** synced by the server; the want list covers co-op. A shared album
  would also break "the data lives in the item".
- **Better Crates.** A crate holds one kind of item, which is too little for collections. Revisit after partial posting, template
  entries and recipes from the handbook (0.3): taking a bill of materials from such crates may then be in big demand. A possible
  way: a list of storage classes in the config (default `BEBetterCrate`), so server admins add storage without a release.
- **Our items in a vanilla crate.** Shift+RMB on a container is ours, and the crate takes items with that gesture. Giving it back to
  the game for crates would make our gestures inconsistent.
- **An animation of taking items** from a container, to make the move felt (`DESIGN.md`, Main ideas). Lowest of all.

## Spin-off ideas

- **Bookcrafting** (a separate mod): books made from what they are crafted of, wooden boards of the planks' wood and clasps of the
  nails' metal (all 14 vanilla metals; our recipe takes only iron, meteoric iron and steel), with their own model and textures by
  attributes cached on the client (as vanilla `ItemShield`). Collectors love looks, and books that players use earn them; a separate
  mod gives them to players who write books too, and keeps model risks (other mods' rendering) out of this mod, which can pick the
  model up. Would also let the cover colour become an attribute (`docs/architecture.md`, Assets).

## Done

### 0.2: collections

Released 2026-11-19 (the date of its `CHANGELOG.md` section). Its plans:
- [backward compatibility](docs/plans/2026-11-04-backward-compat.md) and [the fixes](docs/plans/2026-11-04-fixes-0.2.md);
- [collections designed](docs/plans/2026-11-04-collections-design.md), [the core](docs/plans/2026-11-07-collections-core.md);
- [the stamp-album view](docs/plans/2026-11-04-album-view.md), [the vanilla collections](docs/plans/2026-11-09-vanilla-collections.md)
  (ore crystals, seashells, butterflies) and [their polish](docs/plans/2026-11-09-album-polish.md);
- [the description](docs/plans/2026-11-04-mod-description.md) and [the release](docs/plans/2026-11-04-release-0.2.md)
  (code review, texts, screenshots, the in-game pass, the players' round, tapestries by size).

### 0.1.1: fixes

[The 0.1.1 plan](docs/plans/2026-10-31-release-0.1.1.md): the aged covers' handbook pages, English names of the invoices, small fixes.
Released 01.11.2026.
