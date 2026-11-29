# check-item-rules.ps1 - the mechanical half of "the work item carries its own list of rules".
#
# The rule (root AGENTS.md, the card, clause 0) is: at the start of an item, write the rules that item will be held to
# into the item's first note; at the end, walk the list and mark each one kept or broken. `tools/act.ps1` records the
# list with `-Rules` and answers it with `-Verdicts` into `.acceptance/work-item-rules.json`.
#
# Printed rules alone did not hold: on 2026-11-29 one item broke five of them (a source edit with two clients running,
# a wait on a clock, an instruction file over its byte ceiling, a stale test anchor, an inference written as a
# measurement) while every step's rules had been printed.
#
# This script makes the un-answered list fail where it is reached:
#   -WorkingTree  the pre-commit hook refuses while the recorded list has fewer verdicts than clauses;
#   -Commit       same, named for the commit path.
#
# Exit 0 means the guard does not apply: no list was recorded this round, so the commit is not an item's end.

param(
    [switch]$WorkingTree,
    [switch]$Commit
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$record = Join-Path $repo '.acceptance/work-item-rules.json'

if (-not (Test-Path -LiteralPath $record)) { exit 0 }

$data = Get-Content -LiteralPath $record -Encoding utf8 -Raw | ConvertFrom-Json
$clauses = @($data.rules | Where-Object { $_ })
$verdicts = @($data.verdicts | Where-Object { $_ })

if ($clauses.Count -eq 0) { exit 0 }
if ($verdicts.Count -eq $clauses.Count) {
    $broken = @($verdicts | Where-Object { $_ -match '(?i)^broken' })
    if ($broken.Count -gt 0) {
        Write-Host ("item-rules: {0} clause(s) are answered broken; the commit carries them, it does not hide them:" -f $broken.Count)
        for ($i = 0; $i -lt $clauses.Count; $i++) {
            if ($verdicts[$i] -match '(?i)^broken') { Write-Host ("  - {0} -> {1}" -f $clauses[$i], $verdicts[$i]) }
        }
    }

    exit 0
}

$where = if ($Commit) { 'this commit' } else { 'this commit' }
Write-Host ("item-rules: REFUSED - {0} ends a work item whose list is not answered: {1} clause(s), {2} verdict(s)." -f $where, $clauses.Count, $verdicts.Count)
Write-Host '  Answer the list before committing: tools/act.ps1 -Step N -Verdicts "kept; broken (the break); ..."'
Write-Host '  The clauses this item was held to:'
$clauses | ForEach-Object { Write-Host "    - $_" }
exit 1
