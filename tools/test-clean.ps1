# Run in a disposable repository. Even the eligible run is only previewed.
#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'scratch.ps1')

Invoke-CuoScratch 'clean' {
    param($root)
    $script = Join-Path $root 'tools/clean.ps1'
    $runs = Join-Path $root '.acceptance'
    $report = '{"finishedAtUtc":"2026-01-01","build":{"artifact":"test"},"cases":[{"name":"case","verdict":"PASS"}]}'
    foreach ($sub in 'tools', 'src/App/bin', 'artifacts/playtest/old', 'artifacts/release/candidate', '.acceptance') {
        [void][IO.Directory]::CreateDirectory((Join-Path $root $sub))
    }
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'clean.ps1') -Destination $script
    [IO.File]::WriteAllText((Join-Path $runs 'loose.log'), 'run')
    [IO.File]::WriteAllText((Join-Path $root '.gitignore'), "bin/`r`nartifacts/")
    [IO.File]::WriteAllText((Join-Path $root 'notes.md'), 'A record mentions PREFIX-run-suffix.')
    git -C $root init -q
    if ($LASTEXITCODE) { throw 'Cannot initialize the cleanup fixture.' }

    try {
        foreach ($name in 'prefix', 'prefix-run', 'run-suffix', 'ready', 'run-backup', 'held', 'broken', 'partial', 'fresh', 'cold', 'interrupted', 'restarting') {
            $dir = Join-Path $runs $name
            $folder = [IO.Directory]::CreateDirectory((Join-Path $dir 'report'))
            $path = Join-Path $folder.FullName 'report.json'
            $content = switch ($name) {
                'broken' { '{' }
                'partial' { '{}' }
                default { $report }
            }
            [IO.File]::WriteAllText($path, $content)
            if ($name -in 'cold', 'interrupted', 'restarting') {
                $second = [IO.Directory]::CreateDirectory((Join-Path $dir 'continued/report'))
                if ($name -ne 'restarting') {
                    $continued = if ($name -eq 'interrupted') { $report.Replace('{"finished', '{"interruption":"timeout","finished') } else { $report }
                    [IO.File]::WriteAllText((Join-Path $second.FullName 'report.json'), $continued)
                }
                foreach ($entry in Get-ChildItem -LiteralPath (Join-Path $dir 'continued') -Recurse) {
                    $entry.LastWriteTime = (Get-Date).AddDays(-60)
                }
                $second.Parent.LastWriteTime = (Get-Date).AddDays(-60)
            }
            if ($name -ne 'fresh') {
                foreach ($item in $path, $folder.FullName, $dir) {
                    (Get-Item -LiteralPath $item).LastWriteTime = (Get-Date).AddDays(-60)
                }
            }
        }
        git -C $root add -- notes.md .gitignore .acceptance/held
        if ($LASTEXITCODE) { throw 'Cannot prepare the cleanup fixture.' }
        $inventory = @(& $script -Inventory)
        foreach ($name in 'loose.log', 'bin', 'candidate', 'old', 'fresh') {
            if ($name -notin $inventory.Name) { throw "Inventory missed $name." }
        }
        if (($inventory | Measure-Object Files -Sum).Sum -ne 15) { throw 'Inventory miscounted files.' }
        $expected = @{
            prefix = 'Cited'; 'prefix-run' = 'Cited'; 'run-suffix' = 'Cited'; 'run-backup' = 'Protected'
            held = 'Tracked'; broken = 'Invalid report'; partial = 'Incomplete'; fresh = 'Recent'; ready = $null
            cold = $null; interrupted = 'Incomplete'; restarting = 'No report'
        }
        $actual = @(& $script)
        if ($actual.Count -ne $expected.Count) { throw 'Incomplete run inventory.' }
        foreach ($row in $actual) {
            if ($row.BlockedBy -ne $expected[$row.Name]) { throw "Unexpected result for $($row.Name) ($($row.BlockedBy))." }
        }
        foreach ($name in 'prefix', 'held', '../tools', 'run-backup', 'broken', 'partial', 'fresh') {
            try {
                & $script -Run @('ready', $name) -Apply -WhatIf
                throw "Allowed $name"
            } catch {
                if ($_.Exception.Message -notmatch '^(Cannot recycle|Not a direct acceptance run)') { throw }
            }
        }
        & $script -Run ready -Apply -WhatIf
        if (!(Test-Path -LiteralPath (Join-Path $runs 'ready/report/report.json'))) { throw 'Preview removed the fixture.' }
        [IO.File]::Delete((Join-Path $root 'notes.md'))
        try {
            & $script -Run ready -Apply -WhatIf
            throw 'An unreadable tracked file did not block cleanup.'
        } catch {
            if ($_.Exception.Message -notlike 'Cannot check references in notes.md*') { throw }
        }
    } finally {
        Get-ChildItem -LiteralPath (Join-Path $root '.git/objects') -File -Recurse -Force |
            ForEach-Object { $_.IsReadOnly = $false }
    }
}
'Cleanup checks passed.'
