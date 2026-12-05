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
"mutation-checked (what was broken)". Restore so that the file's time changes (an edit, or `touch` after a copy):
`Copy-Item` of a backup keeps the backup's old time, MSBuild keeps the mutated assembly, and the next test run tests the
mutant (X4d, 04.12.2026).

## The script

```
tools/mutation.ps1                          # all three
tools/mutation.ps1 -Project core            # one or several of core, pagegen, mod
tools/mutation.ps1 -Since origin/main       # only the files changed since the merge base, uncommitted and new ones included
tools/mutation.ps1 -Threshold 100             # exit code 1 if a project's score is below it
```

- The tool is `dotnet-stryker`, pinned in `.config/dotnet-tools.json`; the script restores it.
- Each mutated project has a `stryker-config.json` in the folder of its test project: scope and noise filter. The mod's scope
  is also in the script (`$targets`), which `-Since` needs: change both.
- The mod needs `VINTAGE_STORY`, as its build does.
- Output in `TestResults/mutation/` (git-ignored): `report.md` and, per project, Stryker's HTML and JSON reports
  (`<project>/reports/`) and `<project>/run.log`. A run rewrites `report.md` with only the projects of that run.
- Stryker puts its mutated assembly into the test project's output for the run. If a run is interrupted, rebuild with
  `dotnet build --no-incremental` before trusting a test result.

## In CI

The job `mutation` of a pull request mutates the core and PageGen whole, with a threshold of 100 %: every mutant is killed or
has a disable comment with its reason. Whole, not `-Since`: a pull request that only weakens a test changes no source file, and
`-Since` would mutate nothing. The mod is not in CI: run `tools/mutation.ps1 -Project mod` when its `Adapters/` or config, or
their tests, change.

## Reading `report.md`

- The table: per project and file, only the files of the project's scope (Stryker's own report lists every file it compiled).
  **Score** = detected (killed or timed out) out of detected, survived and uncovered.
- **Survived:** tests run the line and stay green. **No coverage:** no test of that project runs it. Both are listed as
  `File.cs:line [mutator] replacement`, paths relative to the mutated project. The HTML report shows them in the source.
- **Ignored** is not checked: cut by the config, by a disable comment, outside the scope, or inside a block already removed.
- **Compile error** is a mutant that does not compile. **Safe Mode** methods, listed at the end with their files (of the
  scope only), lost *all* their mutants to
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
   Not always: `Min() to Max()` (also `Math.Min`) is `Linq`, `??=` is `Assignment`, `Null coalescing` is `NullCoalescing`.
   Several in one comment: `// Stryker disable once Equality,Conditional : …`.
   Check that the next run lists the mutant as ignored: its reason is the mutant's `statusReason` in
   `<project>/reports/mutation-report.json` (and in the HTML report), not in `run.log`.
   - `disable once` covers the next statement or member. A mutant inside a lambda of a fluent chain is not reached by a comment
     in the chain: take the line out into a statement of its own (a local function), or wrap it in `// Stryker disable <Mutator>`
     … `// Stryker restore <Mutator>`.
   - Kinds met so far: a `break` whose removal only adds steps that change nothing (a take of 0); a cache (`??=`); `First()`
     where the element always exists (checked by `CollectionChecks`); an early return the end of the method repeats; a format
     that equals the default (`"R"`); a branch that an invariant of the data never reaches (say which); `+` to `-` of an
     offset that is always 0, `*` to `/` by a constant 1; `Max()` of the same numbers in another order (X3, 03.12.2026);
     `?? ""` where a library never gives null (say how it was checked: a probe test, run and deleted); a default that the
     reader treats like any unknown value (X3b, 03.12.2026); a null (or a guard against one) that comes only together with an
     error already added, where any error drops the whole result (the definitions' reader); a `catch` kept as a guard that
     no input reaches (say which inputs were tried); `Block` of a `catch` is disabled by a comment before the `try`, as a
     comment inside the `catch` does not reach it (X4a, 04.12.2026); the order of a sort that only makes the bytes stable
     (any fixed order does; X4c, 04.12.2026); an argument for the game's and other mods' hooks that vanilla does not read
     and a unit test cannot give (`ActingPlayer`: no `IPlayer` outside the game); `Sum()` to `Max()` of a group that has one
     element (a line of a want list or an album takes one item); `Append` to `Prepend` where the order does not matter
     (X4d, 04.12.2026).
   - The report keeps a reason up to the end of its first line: put the gist there.
   - A disable comment is a claim, and it hides the mutant from the tests: check it before writing it. A fallback "that always
     matches" did not (`StripOuter(…, "li")`, X3b): the run without the comment showed it.
   - `disable once` covers *every* mutant of that mutator in the statement, the ones tests kill too. Take the equivalent part
     out into a statement of its own first (`Slideshow.Tick`: `passed`), so the rest of the line stays mutated.
   - A guard that a called method repeats (`if (page.Count > 0) NewPage()`, where `NewPage` does nothing on an empty page)
     is redundant code, not an equivalent mutant: remove the outer one (X3). So is `next < 0 ? count : next` after a search
     that returns -1: let the search return the count (`Description.IndexOfHeading`, X3b). So is a check of an adapter's
     function that the core's caller makes anyway: `Transfer` asks a player slot's capacity only of an empty slot or one of
     the same merge class, so the capacity no longer asks whether the game would merge (`InvoicePoster`, X4d).

A survivor that shows a **real bug** (behaviour the player would see) goes to the author; it is not fixed on the way.

A mutant of an adapter that only a server test could kill is not a gap of the unit tests: disable it with
"covered by <server test>" only after that test was run with the mutation made by hand and failed.

## Noise

- Messages of exceptions are cut in the configs (`ignore-methods`: `*Exception.ctor`).
- Diagnostics are cut in the mod's config (`ignore-methods`: `ModLog.Debug`): the call and its text. They are lines for the
  author with `Diagnostics` on, not behaviour; problems a player or an admin reads go through `ProblemLog` and are mutated
  (X4b, 04.12.2026).
- Texts of the collection checks' errors cannot be cut there: `ignore-methods` with `errors.Add` also drops the mutant that
  removes the call, i.e. the check itself (tried 03.12.2026). A test of such an error checks its whole text (the author of a
  definition reads it), which kills the `String` mutants too (X2, 03.12.2026); disable one on its line only when it cannot.
- Constants (`const`) are not mutated at all: a mutant on such a line is of something else on it.

## Traps of the report

- **A theory whose rows are not plain values** (`MemberData` of records, e.g. definitions) is one test case to the test runner,
  and Stryker keeps the coverage of one row only: lines that the other rows reach show as **No coverage**. Key the rows by a
  string and look the object up in the test (`CollectionChecksTests`): each row is then a case of its own (X2, 03.12.2026).
