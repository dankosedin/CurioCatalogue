# Mutation testing with Stryker.NET: which mutants of our code the unit tests let survive. How to read the report and what to do
# with a survivor: docs/mutation.md.
#
# Each mutated project has its stryker-config.json in the folder of the test project that tests it (scope and noise filters there).
# The mod needs the game's DLLs (VINTAGE_STORY); the core and PageGen do not.
#
# Usage: tools/mutation.ps1 [-Project core|pagegen|mod] [-Since <git ref>] [-Out <folder>] [-Threshold <percent>]
#   -Since  mutates only the .cs files changed since the merge base with the ref (uncommitted and new files included).
#   -Out    default: TestResults/mutation (git-ignored).
#   -Threshold  also exit code 1 if a project's score is below it (100: no mutant survived or uncovered). CI's gate.
# Writes <Out>/<project>/ (Stryker's reports and run.log) and <Out>/report.md. Exit code 1 if a Stryker run fails or a score
# is below the threshold.

param(
    [ValidateSet('core', 'pagegen', 'mod')][string[]]$Project = @('core', 'pagegen', 'mod'),
    [string]$Since,
    [string]$Out,
    [ValidateRange(0, 100)][double]$Threshold = 0
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path -Parent $PSScriptRoot
if (-not $Out) { $Out = Join-Path $repoRoot 'TestResults/mutation' }
$Out = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)

$targets = @{
    'core'    = @{ Source = 'CurioCatalogue.Core';    Tests = 'CurioCatalogue.Core.Tests';    Scope = '\.cs$' }
    'pagegen' = @{ Source = 'CurioCatalogue.PageGen'; Tests = 'CurioCatalogue.PageGen.Tests'; Scope = '\.cs$' }
    # The same scope as "mutate" in CurioCatalogue.Tests/stryker-config.json: -Since replaces that list.
    'mod'     = @{ Source = 'curiocatalogue';         Tests = 'CurioCatalogue.Tests';         Scope = '^(Adapters/.*|CurioCatalogueConfig)\.cs$' }
}
if ($Project -contains 'mod' -and -not $env:VINTAGE_STORY) { throw 'Set VINTAGE_STORY to the game folder (docs/onboarding.md).' }

Push-Location $repoRoot
try {
    dotnet tool restore | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'dotnet tool restore failed.' }

    $changed = $null
    if ($Since) {
        $base = git merge-base $Since HEAD
        if ($LASTEXITCODE -ne 0) { throw "No merge base with '$Since'." }
        $changed = @(git diff --name-only --diff-filter=d $base) + @(git ls-files --others --exclude-standard)
    }

    New-Item -ItemType Directory -Force $Out | Out-Null
    $failed = $false
    $below = @()
    $summary = @('| Project | File | Score % | Killed | Timeout | Survived | No coverage | Ignored | Compile error |',
                 '|---|---|---:|---:|---:|---:|---:|---:|---:|')
    $details = @()

    foreach ($name in $Project) {
        $target = $targets[$name]
        $dir = Join-Path $Out $name
        if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }

        $strykerArgs = @('stryker', '--output', $dir)
        if ($Since) {
            $prefix = "$($target.Source)/"
            $files = @($changed | Where-Object { $_.StartsWith($prefix) } | ForEach-Object { $_.Substring($prefix.Length) } |
                Where-Object { $_ -match $target.Scope })
            if ($files.Count -eq 0) { $details += '', "## $name", '', "No file of its scope changed since $Since."; continue }
            foreach ($f in $files) { $strykerArgs += '--mutate', $f }
        }

        New-Item -ItemType Directory -Force $dir | Out-Null
        $log = Join-Path $dir 'run.log'
        $watch = [Diagnostics.Stopwatch]::StartNew()
        Push-Location (Join-Path $repoRoot $target.Tests)
        try { dotnet @strykerArgs | Tee-Object -FilePath $log | Out-Host; $code = $LASTEXITCODE }
        finally { Pop-Location }
        $seconds = [int]$watch.Elapsed.TotalSeconds

        $json = Join-Path $dir 'reports/mutation-report.json'
        if ($code -ne 0 -or -not (Test-Path $json)) {
            $failed = $true
            $details += '', "## $name", '', "Stryker failed (exit code $code), see $name/run.log."
            continue
        }

        $report = Get-Content -Raw -Encoding UTF8 $json | ConvertFrom-Json
        $total = @{}
        $rows = @()
        $left = @()
        foreach ($property in ($report.files.PSObject.Properties | Sort-Object Name)) {
            $file = $property.Name -replace '\\', '/'
            $at = $file.IndexOf("/$($target.Source)/")
            if ($at -ge 0) { $file = $file.Substring($at + $target.Source.Length + 2) }
            # Stryker lists every file it compiled, the ones outside "mutate" with only ignored mutants: keep the scope's.
            if ($file -notmatch $target.Scope) { continue }
            $count = @{}
            foreach ($m in $property.Value.mutants) {
                $count[$m.status]++
                $total[$m.status]++
                if ($m.status -eq 'Survived' -or $m.status -eq 'NoCoverage') {
                    $replacement = ("$($m.replacement)" -replace '\s+', ' ').Trim()
                    if ($replacement.Length -gt 120) { $replacement = $replacement.Substring(0, 117) + '...' }
                    $left += [pscustomobject]@{ File = $file; Line = [int]$m.location.start.line; Status = $m.status
                        Text = "- $($file):$($m.location.start.line) [$($m.mutatorName)] ``$replacement``" }
                }
            }
            $rows += [pscustomobject]@{ File = $file; Count = $count }
        }

        function Row([string]$label, [string]$file, $count) {
            $detected = [int]$count['Killed'] + [int]$count['Timeout']
            $valid = $detected + [int]$count['Survived'] + [int]$count['NoCoverage']
            if ($valid -eq 0 -and [int]$count['CompileError'] -eq 0) { return }
            $score = if ($valid -eq 0) { '-' } else { (100 * $detected / $valid).ToString('0.0', [Globalization.CultureInfo]::InvariantCulture) }
            "| $label | $file | $score | $([int]$count['Killed']) | $([int]$count['Timeout']) | $([int]$count['Survived']) | $([int]$count['NoCoverage']) | $([int]$count['Ignored']) | $([int]$count['CompileError']) |"
        }
        $summary += Row "**$name**" "**all** ($seconds s)" $total
        $detected = [int]$total['Killed'] + [int]$total['Timeout']
        $valid = $detected + [int]$total['Survived'] + [int]$total['NoCoverage']
        # Compared unrounded: one survivor among thousands is below 100.
        if ($valid -gt 0 -and 100 * $detected / $valid -lt $Threshold) { $below += "$name ($($valid - $detected) of $valid mutants survived or uncovered)" }
        foreach ($r in $rows) { $summary += Row $name $r.File $r.Count }

        foreach ($status in 'Survived', 'NoCoverage') {
            $list = @($left | Where-Object { $_.Status -eq $status } | Sort-Object File, Line)
            $details += '', "## $($name): $status ($($list.Count))", ''
            $details += @($list | ForEach-Object Text)
        }
        # Stryker drops every mutation of a method where one of them does not compile ("Safe Mode"): those methods go unchecked.
        # The log names the file in the warning before each such line; methods of files outside the scope are left out.
        $unsafe = @()
        $inFile = $null
        foreach ($line in Get-Content -Encoding UTF8 $log) {
            if ($line -match 'An unidentified mutation in (.+?) resulted in a compile error') {
                $inFile = $Matches[1] -replace '\\', '/'
                $at = $inFile.IndexOf("/$($target.Source)/")
                if ($at -ge 0) { $inFile = $inFile.Substring($at + $target.Source.Length + 2) }
            }
            elseif ($line -match 'Safe Mode! Stryker will remove all mutations in (\S+)') {
                $method = $Matches[1]
                if ($inFile -match $target.Scope) { $unsafe += "$method ($inFile)" }
            }
        }
        $unsafe = @($unsafe | Sort-Object -Unique)
        if ($unsafe.Count -gt 0) { $details += '', "## $($name): methods not mutated (Safe Mode)", '', ($unsafe -join ', ') }
    }

    $reportPath = Join-Path $Out 'report.md'
    $title = if ($Since) { "# Mutation report (files changed since $Since)" } else { '# Mutation report' }
    @($title, '') + $summary + $details | Set-Content -Encoding utf8 $reportPath
    $summary | Out-Host
    Write-Host "Report: $reportPath"
    if ($below) { Write-Host "Below the threshold of $Threshold %: $($below -join '; ')" }
    if ($failed -or $below) { exit 1 }
}
finally {
    Pop-Location
}
