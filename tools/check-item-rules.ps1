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

# THE PRECHECK (2026-11-29). "Zero clients before a src edit" was known and broken twice in one afternoon, and no
# artefact could tell an edit made after the check from an edit made without it. The check now carries a timestamp and
# the client count; an edited src file whose mtime is newer than that timestamp means the edit came after the check or
# without one, and the commit is refused with the files named.
if (-not (Test-Path -LiteralPath (Join-Path $repo 'src'))) { exit 0 }
Push-Location -LiteralPath $repo
try {
    $srcPaths = @(git status --porcelain -- src 2>$null | ForEach-Object { $_.Substring(3).Trim().Trim('"') } | Where-Object { $_ })
    if ($srcPaths.Count -gt 0) {
        if ($null -eq $data.precheck) {
            Write-Host 'item-rules: REFUSED - this commit carries src/ edits and no precheck was recorded for the item.'
            Write-Host '  Record it before the first edit: tools/act.ps1 -Step 7 -Precheck "the chain: file:line -> caller -> player"'
            exit 1
        }

        $clients = [int]$data.precheck.clients
        if ($clients -ne 0) {
            Write-Host ("item-rules: REFUSED - the precheck recorded {0} running client(s); a src edit needs zero." -f $clients)
            $srcPaths | Select-Object -First 8 | ForEach-Object { Write-Host "    $_" }
            exit 1
        }

        $preAt = [datetime]::Parse([string]$data.precheck.at, [System.Globalization.CultureInfo]::InvariantCulture, [System.Globalization.DateTimeStyles]::RoundtripKind)
        $newer = @($srcPaths | Where-Object {
            $item = Get-Item -LiteralPath $_ -ErrorAction SilentlyContinue
            $item -and $item.LastWriteTimeUtc -gt $preAt
        })
        if ($newer.Count -gt 0) {
            Write-Host ("item-rules: REFUSED - {0} src file(s) were written after the precheck at {1}; the edit came after the check or without one." -f $newer.Count, $preAt.ToString('o'))
            $newer | Select-Object -First 8 | ForEach-Object { Write-Host "    $_" }
            Write-Host '  Run the precheck again once the chain is written, then edit.'
            exit 1
        }
    }
}
finally {
    Pop-Location
}

# THE CHAIN'S ANCHORS MUST EXIST (2026-11-29). tools/act.ps1 refuses a precheck with fewer than two `file:line`
# anchors; this side checks the thing those anchors name. A chain that points at a line the tree does not have is the
# same prose in a different shape, and it is exactly what a hurried precheck writes. This runs before the clause count:
# the 04:08 precheck erased the list by writing an empty one, and an empty list must not switch the check off.
if ($null -ne $data.precheck -and $data.precheck.note) {
    $anchors = [regex]::Matches([string]$data.precheck.note, '(?<path>[A-Za-z0-9_./\\-]+\.(?:cs|md|ps1|json)):(?<line>\d+)')
    foreach ($anchor in $anchors) {
        $rel = $anchor.Groups['path'].Value -replace '\\', '/'
        $full = Join-Path $repo $rel
        if (-not (Test-Path -LiteralPath $full)) {
            Write-Host ("item-rules: REFUSED - the precheck names {0}, which the tree does not have; a chain is not a sentence." -f $rel)
            exit 1
        }

        $lastLine = @(Get-Content -LiteralPath $full -ErrorAction SilentlyContinue).Count
        if ([int]$anchor.Groups['line'].Value -gt $lastLine) {
            Write-Host ("item-rules: REFUSED - the precheck names {0}:{1}, but that file has {2} line(s); the anchor was not read." -f $rel, $anchor.Groups['line'].Value, $lastLine)
            exit 1
        }

        # THE ANCHOR MUST BE THE LINE IT NAMES (2026-11-29). A line number that exists can still point at a blank line, a
        # comment or a brace - an anchor picked to satisfy the shape rather than to name the chain. So the line itself has
        # to be code: after trimming it is not empty, does not start a comment, carries at least one identifier of four
        # characters or more, and is not a line that only closes a scope.
        if ($rel -match '\.cs$') {
            $code = (Get-Content -LiteralPath $full -TotalCount ([int]$anchor.Groups['line'].Value))[-1]
            $trimmed = ([string]$code).Trim()
            $isComment = $trimmed.StartsWith('//', [System.StringComparison]::Ordinal) -or $trimmed.StartsWith('/*', [System.StringComparison]::Ordinal) -or $trimmed.StartsWith('*', [System.StringComparison]::Ordinal)
            $bearsName = [regex]::IsMatch($trimmed, '[A-Za-z_][A-Za-z0-9_]{3,}')
            $onlyBrace = $trimmed -match '^[{}();,]*$'
            if ($trimmed.Length -eq 0 -or $isComment -or $onlyBrace -or -not $bearsName) {
                Write-Host ("item-rules: REFUSED - the precheck names {0}:{1} - '{2}' - and that is not the line the chain runs through." -f $rel, $anchor.Groups['line'].Value, $trimmed)
                Write-Host '  Name the line that produces the behaviour: a statement, a condition, a call.'
                exit 1
            }
        }
    }
}

# A CHECK TAKEN OVER AN EDIT SAYS NOTHING ABOUT ORDER (2026-11-29). tools/act.ps1 records how many src files were
# already dirty at that moment; when that count is not zero the list must say so, because "checked, then edited" and
# "edited, then checked" are the two things the whole precheck exists to tell apart.
if ($null -ne $data.precheck -and $null -ne $data.precheck.srcDirty -and [int]$data.precheck.srcDirty -gt 0) {
    if (@($verdicts | Where-Object { $_ -match '(?i)\bdirty\b' }).Count -eq 0) {
        Write-Host ("item-rules: REFUSED - the precheck was recorded over {0} dirty src file(s) and no verdict says so." -f [int]$data.precheck.srcDirty)
        Write-Host '  Say it: broken (the precheck was taken over a dirty src: the order cannot be shown).'
        exit 1
    }
}

# A GATE LINE REMOVED IN SECRET (2026-11-29). "No gate weakened" was the clause nobody could check: a commit could drop
# an assertion, pass every remaining test, and the list would still say kept. So the staged diff is read here - when a
# marker or an assertion line leaves a gate test, one verdict must carry the word gate and say what went and why. The
# check does not judge whether the removal was right; it refuses a silent one.
$gateRemoved = @()
Push-Location -LiteralPath $repo
try {
    $gateRemoved = @(& git diff --cached --numstat 2>$null | Where-Object {
        $_ -match '^(?<added>\d+|-)\t(?<removed>\d+|-)\t(?<path>.+)$' -and
        $Matches['path'] -match 'NormativeGates' -and
        $Matches['removed'] -ne '-' -and [int]$Matches['removed'] -gt 0
    } | ForEach-Object { $_ -replace '\t', '  ' })
}
finally {
    Pop-Location
}

if ($gateRemoved.Count -gt 0) {
    if (@($verdicts | Where-Object { $_ -match '(?i)\bgate' }).Count -eq 0) {
        Write-Host ("item-rules: REFUSED - {0} gate file(s) lost line(s) in this commit and no verdict mentions a gate:" -f $gateRemoved.Count)
        $gateRemoved | Select-Object -First 6 | ForEach-Object { Write-Host "    $_" }
        Write-Host '  Say it: broken (a gate line went: which, why, and what it covered).'
        exit 1
    }
}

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
