# Upgrade test: 0.2.0 → 0.3.0

Does a world made with 0.2.0 survive the update to 0.3.0? One such plan per release, made by copying the previous one; the
old ones stay as a record. The functional plan (`functional.md`) checks the new version itself; this one checks only the move.

**Read** before the release. **Update** while 0.3.0 is made: whenever a change touches stored data, a recipe or item code, a
config key or a lang key, add its case here in the same PR (the changelog's section for 0.3.0 is the checklist).

## Fixtures: the worlds of 0.2.0 and 0.1.1

Made by `CurioCatalogue.GoldenCapture` with the **release zip** (not a dev build), then kept untouched; every pass starts from a
fresh copy. Two worlds: players may come from 0.2.0 or straight from 0.1.1. The 0.2.0 world holds the cases below; the 0.1.1
world is described in `upgrade-0.1-to-0.2.md` ("Fixture").

Keep each as a backup outside the game's data folder (copy it in for a pass, never open the original). The 0.2.0 world holds:

- the books (all in one chest, as the capture player's inventory cannot be kept): a ledger that learnt a chest, a bill of
  materials, the same book recoloured with black leather, a ledger aged with acid, a ledger of 32 sheets with 3 spent, one named
  `Комора № 1`, a tapestry album with 3 pieces collected, a tapestry album with every piece, and albums of crystals, seashells
  and butterflies;
- the invoices (an intake list, a pick list, a want list of the partly full tapestry album, a want list of the seashell album),
  each in a chest and on the ground, and some of them and a ledger on a shelf (ground items despawn after a while: look soon
  after loading);
- a chest with copper, tin and iron ingots, sticks, planks and a seashell to post the invoices on;
- `ModConfig\curiocatalogue.json` as 0.2.0 wrote it on its first start, with no changes; the same file is in the golden set, so
  U2 checks that one.

The places of the blocks are in `fixture-layout.txt` next to the world (blocks float 6 above the spawn: fly there in creative).

The golden stacks of 0.2.0 (`CurioCatalogue.ServerTests/Golden/v0.2.0/`) are the same items as the fixture's, one per line, and
what each covers:

| Golden stack | The fixture's item | Covers |
|---|---|---|
| `ledger` | the ledger that learnt a chest | entries by type |
| `intake-list`, `pick-list` | the invoices of the ledger and the bill | an invoice's kind and lines |
| `materials` | the bill of materials | entries by count |
| `recoloured` | the book recoloured with black leather | the cover (the item's code) |
| `aged` | the ledger aged with acid | the aged cover |
| `spent` | the ledger of 32 sheets with 3 spent | sheets below the maximum |
| `named` | `Комора № 1` | a custom name, Cyrillic |
| `album-partial`, `want-list` | the tapestry album with 3 pieces and its want list | the album's format 2 (member ids, level), the want list's `wants` and members |
| `album-full` | the tapestry album with every piece | full album |
| `album-crystals` | the album of crystals | a level other than the first (`rocks`) |
| `album-seashells`, `want-list-seashells` | the album of seashells and its want list | members of several items: lines that take a shell of any colour |
| `album-butterflies` | the album of butterflies | the fourth collection |
| `curiocatalogue.json` | `ModConfig\curiocatalogue.json` | the config file 0.2.0 wrote, through the mod's loader |

The golden stacks of 0.1.1 (`Golden/v0.1.1/`, table in `upgrade-0.1-to-0.2.md`) stay checked too.

The golden stacks cover the data of the items; the fixtures cover the world around them. A case in the table below goes to the
golden set when it is about the data of an item, and stays a manual case when it is about the world (drawing, lying in a chest,
the server).

If a fixture is lost, make it again with the release zip from its GitHub release and write down here what was in it.

## Run

1. Copy the 0.2.0 fixture world; put the 0.3.0 release zip (not a dev build) in `Mods` instead of 0.2.0. Keep the old config.
2. Start the game, load the world. Check `server-main.log` and `client-main.log` first (see the table).
3. Go through the cases; then run a short pass of the functional plan on the same world (A1, A2, W1, L1, I1).
4. Repeat 2–3 on the dedicated server with the same world (S): the world on the server, the zip on both sides.
5. Copy the 0.1.1 fixture world, with its own config, and run U1, U3, U4, U5, U7 and U10 on it.

## Cases

| # | Case | Expected |
|---|---|---|
| U1 | Load the world | Loads; no `[CurioCatalogue]` errors or warnings about unknown items, no "Failed to parse grid recipe", no "cannot be resolved" |
| U2 ⚙ | Config of 0.2.0 | Read as it is; keys new in 0.3.0 appear with defaults; the old values are kept |
| U3 ⚙ | Look at every book from the fixture (tooltip, window) | Same counts, entries, name and cover colour as before, unless a change below says otherwise |
| U4 ⚙ | Open every album's window | Collected pieces and the missing ones as before, at the same level; the collection counts match |
| U5 | Post an invoice from the fixture (each kind), with its book in the off-hand | Works as in 0.2.0, unless a change below says otherwise |
| U6 | Both want lists from the fixture | Fill from the chest; the seashell line takes the shell of another colour; they finish normally |
| U7 | Books and invoices lying in the world (chest, shelf, ground, inventory) | Drawn correctly, not as error items; nothing disappeared |
| U8 | Craft a book out of an old book | Crafts; the result is a valid book |
| U9 | Old recipes | All still craft: first ledger, restoring a large book, the four albums, recolouring, aging |
| U10 ⚙ | The format version `v` of the old books | Read and still work; if 0.3.0 changed the format, they are converted without losing anything |
| U11 | Save, quit, load again | Everything from U3 is still there |
| U12 | The other direction: the 0.3.0 world on 0.2.0 | Not supported; check only that 0.2.0 says "newer version" for a changed book and does not wipe it, if 0.3.0 changed the format |

A case marked ⚙ is also checked on every pull request by `UpgradeTests` on the golden stacks of 0.2.0 and 0.1.1 (`docs/tests.md`,
Golden stacks): the data read, the name and tooltip built, and the config file each release wrote. The windows and the world
around the items are the pass by hand. The actions (posting, filling, taking, recharging) are checked automatically only on the
0.1.1 stacks: a change that touches one adds its action on the 0.2.0 stacks, and its case gets the ⚙.

## Changes in 0.3.0 that need a case

Fill in while 0.3.0 is made. Take each line from the changelog or the PR and say which case above covers it, or add one.

| Change | Touches stored data, recipes, item codes, config or lang? | Case |
|---|---|---|

**The rule for the table:** a change that touches stored data, a recipe, an item code, a config key or a lang key gets its line in the same PR as
the change, and each line names a case. If the case is about an item's data, it is also made automatic: a stack of the golden set (the old sets are
never edited; a new item kind appears in the set of the release that has it) and a check in `UpgradeTests`, marked ⚙ above. A format change raises
`LedgerStore.Version` and keeps every old set green (`docs/tests.md`, Golden stacks). The table is read at the release: an empty
line is a change nobody covered.

## Outcome

The results go into the release pull request's description (`functional.md`, Results).
