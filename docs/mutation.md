# Mutation testing

A mutation breaks the code on purpose; a test that stays green does not check what was broken. Line coverage
(`tools/coverage.ps1`) says what no test touches; mutation says what tests touch but do not check.

**Read** before checking a test by a mutation and before marking a survivor. **Update when** the script, the config or the
scope change, or a new kind of equivalent mutant or noise appears.

## Which way when

| Code | Way |
|---|---|
| under unit tests: `CurioCatalogue.Core`, `CurioCatalogue.PageGen`, the mod's `Adapters/` and `CurioCatalogueConfig.cs` | Stryker.NET (`tools/mutation.ps1`) |
| what only the server and compatibility tests reach, the GUI | by hand |

Stryker cannot judge the server tests: the game loads the mod from its own output (`docs/tests.md`), so it never sees the
mutated assembly, and a server per mutant would be too slow. The GUI has no unit tests.

**By hand:** break the thing the test is meant to catch, see the test fail, restore. In the plan write
"mutation-checked (what was broken)".

## The script

```
tools/mutation.ps1                          # all three
tools/mutation.ps1 -Project core            # one or several of core, pagegen, mod
tools/mutation.ps1 -Since origin/main       # only the files changed since the merge base, uncommitted and new ones included
```

- The tool is `dotnet-stryker`, pinned in `.config/dotnet-tools.json`; the script restores it.
- Each mutated project has a `stryker-config.json` in the folder of its test project: scope and noise filter. The mod's scope
  is also in the script (`$targets`), which `-Since` needs: change both.
- The mod needs `VINTAGE_STORY`, as its build does.
- Output in `TestResults/mutation/` (git-ignored): `report.md` and, per project, Stryker's HTML and JSON reports
  (`<project>/reports/`) and `<project>/run.log`. A run rewrites `report.md` with only the projects of that run.
- Stryker puts its mutated assembly into the test project's output for the run. If a run is interrupted, rebuild with
  `dotnet build --no-incremental` before trusting a test result.

## Reading `report.md`

- The table: per project and file. **Score** = detected (killed or timed out) out of detected, survived and uncovered.
- **Survived:** tests run the line and stay green. **No coverage:** no test of that project runs it. Both are listed as
  `File.cs:line [mutator] replacement`, paths relative to the mutated project. The HTML report shows them in the source.
- **Ignored** is not checked: cut by the config, by a disable comment, outside the scope, or inside a block already removed.
- **Compile error** is a mutant that does not compile. **Safe Mode** methods, listed at the end, lost *all* their mutants to
  one such error: for them the score says nothing, check by hand.

## A survivor has one of three outcomes

1. **A gap:** write the test that kills it, in the project that tests that file.
2. **Dead or redundant code:** remove or simplify it, with no change in behaviour (every test passes unchanged).
3. **An equivalent mutant or noise** (no test could, or should, tell the difference): a comment on the line before, with the
   reason in words:
   ```csharp
   // Stryker disable once Statement : the key is in `used`, these sources are never read again
   ```
   The mutator is Stryker's short name, mostly the first word of the one in the report (`Equality`, `Statement`, `String`).
   Check that the next run lists the mutant as ignored.

A survivor that shows a **real bug** (behaviour the player would see) goes to the author; it is not fixed on the way.

A mutant of an adapter that only a server test could kill is not a gap of the unit tests: disable it with
"covered by <server test>" only after that test was run with the mutation made by hand and failed.

## Noise

- Messages of exceptions are cut in the configs (`ignore-methods`: `*Exception.ctor`).
- Texts of the collection checks' errors cannot be cut there: `ignore-methods` with `errors.Add` also drops the mutant that
  removes the call, i.e. the check itself (tried 03.12.2026). Disable such a `String` mutant on its line.
