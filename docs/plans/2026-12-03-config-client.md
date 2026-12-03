# Config and the client

Started 03.12.2026. `ROADMAP.md`, 0.3, plan 3: the server's settings reach the clients, the settings get ConfigLib's window,
every player message is built by the client in its language and with its key bindings, and the book's window gets a hotkey.
The code review of these changes is part of the release's code review (plan 4).

## How to work on this plan

As in the previous plans: one step per short session with the project skill `/step <id>` (`.claude/skills/step/`). Each step
says **Branch**, **After**, **Model**, **Author** (a decision or in-game work only the author can do; "none" means the session
goes ahead on its own) and **Done when**. A session that stops in the middle writes one line under "Where we stopped".

The agent does not run the game: what only the game client can show is the author's, with exact steps written by the agent;
what depends on the server and the client disagreeing is checked on the dedicated server (`VintageStory-ServerData`). Each step
updates `docs/testing/functional.md`, `CHANGELOG.md` and the upgrade table of 0.3 (`docs/testing/upgrade-0.2-to-0.3.md`) in its
own commit, where they apply.

## Steps

- [ ] **N1. Researched.** From our code, the game's and ConfigLib's (an integration target: read on a copy):
      - **the settings packet:** which fields of the config are gameplay (sent) and which the client's own; how the
        `Collections` packet of K6 is sent on join, to be extended; what the client does before the packet comes;
      - **ConfigLib:** the asset `config/configlib-patches.json` and the paths it takes; two writers of one file (our write-back
        on start, ConfigLib's); what ConfigLib does with a file that does not parse; the event it raises after saving
        (`configlib:curiocatalogue:config-saved`) and on which side; what a change on a running server needs (one `Reconfigure()`
        that rebuilds what the config feeds; the settings packet sent again to the players online);
      - **the messages:** every message the mod sends a player (`ItemLedger`, `ItemInvoice`, `ModNetwork`, `EmptyHandGesture`,
        `HandOut` and what plans 1 and 2 add), with what each needs from the server; how the client names a bound key
        (the `invoice-made` and `wantlist-made` messages name "Shift" as written while the tooltip follows a rebinding);
      - **the hotkey:** the keys vanilla binds by default and which are free; how a mod registers a hotkey and opens a window
        from it on the client.
      Questions for the author: the default key, out of the free ones found.
      Branch: `docs/config-client-research`. After: the plan's own commit. Model: opus. Author: picks the key.
      Done when: the facts with sources and the answer in Decisions; ConfigLib's surprises in `docs/modding.md`.
- [ ] **N2. The server's settings sent to clients.** One packet on join with the gameplay settings; the client uses it instead
      of its file (album progress, missing lists, tooltips, the recharge recipe as the server has them). README stops asking
      admins to hand out the same file. The album header uses the packet's `MaxSheets` (H2 of R1; Decisions of
      `2026-12-03-release-0.3.md`, Q3).
      Branch: `feat/config-client`. After: N1. Model: sonnet. Author: the in-game check on the dedicated server (a setting
      changed on the server only, seen by the client).
      Done when: server tests of the packet's content pass, mutation-checked (a field not sent); the case in `functional.md`
      passed; both READMEs and the guide (config section) changed.
- [ ] **N3. Settings in ConfigLib's window.** The asset with the scalars that apply at once (`MaxSheets`, `SoftEntryLimit`,
      `ConsumeSheets`, `Diagnostics`); the listener that calls `Reconfigure()` and sends the settings packet again; the
      collections stay in the file, which says they need a restart. No code dependency on ConfigLib. A test that every path in
      the asset exists in the config class.
      Branch: `feat/config-client`. After: N2. Model: sonnet. Author: the in-game check with ConfigLib (single player and the
      dedicated server).
      Done when: tests pass, mutation-checked (a path renamed in the config class); the case in `functional.md` passed;
      ConfigLib named in both READMEs, the guide and the compatibility section of the description.
- [ ] **N4. Every message built by the client.** The server sends a code, numbers and stacks in one `Outcome` packet; the
      client builds the text in its language and names keys by its bindings. All messages, not only those that name a key.
      Branch: `feat/config-client`. After: N1, I4 of plan 2, M8 of plan 1 (their messages move too). Model: opus. Author: the
      in-game check (`uk` client on the `en` dedicated server; a rebound key).
      Done when: server tests check codes and arguments instead of texts, mutation-checked; no player text left translated on
      the server; `docs/architecture.md` (principle 2) and `docs/critical.md` ("Item names on the server") say the new rule;
      the cases in `functional.md` passed.
- [ ] **N5. A hotkey for the book's window.** Opens the window of the book in the main hand, else in the off-hand, else
      nothing; the key of N1, rebindable.
      Branch: `feat/config-client`. After: N1. Model: sonnet. Author: the in-game check.
      Done when: the case in `functional.md` passed; both READMEs and the guide (gestures) name the key; lang keys in every
      `lang/*.json`.

## Decisions

Decided by the author, 03.12.2026, before the steps:
- **The settings packet** carries every gameplay setting (`MaxSheets`, `SoftEntryLimit`, `ConsumeSheets`, item identity; the
  collections already since K6); `Diagnostics` and what is only the client's look stay the client's.
- **ConfigLib** shows at first only the scalars that apply at once; the collections stay in the file, with a note that they
  need a restart.
- **All messages** are built by the client, not only those that name a key.
- **The hotkey** opens the book in the main hand, then the off-hand, then nothing; it has a default key, chosen in N1.

## Where we stopped
