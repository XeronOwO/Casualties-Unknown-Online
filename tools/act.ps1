# act.ps1 - the ONLY way to enter a step, and the thing that makes work impossible without it.
#
# It prints the step's two rule files IN FULL, then writes the marker that `require-active-step.ps1` demands: the build
# (Directory.Build.targets), the deploy and the acceptance driver all refuse while no fresh marker names their step. So the rules are
# not a document to remember - they are the key the work needs.
#
# Usage: tools/act.ps1 -Step 7                 (print the rules, arm the step)
#        tools/act.ps1 -Step 13 -Then "..."    (print the rules, arm, then run one command)

param(
    [Parameter(Mandatory = $true)]
    [int]$Step,
    [string]$Then,
    [string]$Confirm,
    # THE INTENT. A step is entered with a one-line statement of what is about to be done and which of the step's rules
    # binds it; the step refuses to arm without one. The failure this exists for (2026-11-07): the rules were printed,
    # then the agent acted on a hypothesis whose chain it had never read (user, 2026-11-07: "you never read the code to
    # lay out the full chain; you started from a hunch, so the edit was bound to be wrong", translated).
    # Stating the intent before the rules print is not a promise; it is the plan the rules are read against.
    [string]$Intent,
    # THE WORK ITEM'S OWN RULES (2026-11-29). The card in the root AGENTS.md asks the item to carry the list of rules it
    # will be held to; this is where that list is recorded and checked. Entering a step now needs -Rules with at least
    # three clauses, each a checkable constraint for THIS item (not a restatement of the step). -Verdicts answers the
    # list at the item's end, one verdict per clause, and a missing or short answer refuses. The failure it answers: the
    # rules were printed every round and the item was still worked wrong, because nothing in the round ever said which
    # clauses it was actually keeping.
    [string]$Rules,
    [string]$Verdicts,
    # THE PRECHECK (2026-11-29). The rule "zero clients before a src edit" was known and broken twice in one afternoon:
    # the item's list did not say WHEN the check happened, so nothing could tell an edit made after it from an edit made
    # without it. -Precheck records the count at this moment and one line naming the chain's file:line; the commit hook
    # then refuses while any src file is newer than this timestamp (tools/check-item-rules.ps1).
    [string]$Precheck,
    [string]$MarkerPath = '.acceptance/active-step.txt'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$rulesDir = Join-Path $repo 'docs/development/rules'
$recordPath = Join-Path $repo '.acceptance/step-reads.txt'
# Parsed here, outside the intent gate, so a step 0 entry (where the gate does not run) still records the item's list.
$ruleList = @()
if (-not [string]::IsNullOrWhiteSpace($Rules)) {
    $ruleList = @($Rules -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_.Length -ge 12 })
}

# THE ROUND BOUNDARY. A round starts when step 0 is printed: the record is truncated first, so a line left by an earlier
# round can never open a gate (measured 2026-11-05: a commit moved backlog files on a record whose own header still said
# two days earlier). Every other step refuses until the round is open - "read at the moment you enter" needs a "now".
$roundHeader = '^# step-reads for the current round'
$roundOpen = $false
if (Test-Path -LiteralPath $recordPath) {
    $roundOpen = [bool](@(Get-Content -LiteralPath $recordPath -Encoding utf8 | Where-Object { $_ -match $roundHeader }).Count)
}

if ($Step -eq 0) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'check-step-read.ps1') -NewRound
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
    Write-Host 'act: a NEW ROUND starts here - every earlier step record is void. Re-enter each step you will touch.'
}
elseif (-not $roundOpen) {
    Write-Host 'act: REFUSED - no round is open, so this step would be recorded on a record that outlives its round.'
    Write-Host '  A round starts when step 0 is printed:'
    Write-Host '    powershell -ExecutionPolicy Bypass -File tools/act.ps1 -Step 0'
    exit 2
}

# THE INTENT GATE (2026-11-07). A step is entered with the plan it is about to execute and the rule clause that binds
# it; without that line the step neither prints nor arms. The failure it answers: the rules were printed, then the edit
# was made from a hypothesis whose chain had never been read (user, 2026-11-07: "you never read the code to lay out the
# full chain; you started from a hunch, so the edit was bound to be wrong", translated).
# Answering the item's list is not entering the step for work, so it skips the intent gate: on 2026-11-29 the gate
# refused the verdict call itself (exit 5) and the list stayed unanswered.
if (-not $Confirm -and $Step -gt 0 -and [string]::IsNullOrWhiteSpace($Verdicts)) {
    if ([string]::IsNullOrWhiteSpace($Intent) -or $Intent.Trim().Length -lt 40) {
        Write-Host 'act: REFUSED - state the intent first: -Intent "class: <doc|code|commit|batch|answer> rule: <the constraint that binds it> ...".'
        Write-Host '  One line, at least 40 characters; the step will not print or arm without it.'
        exit 5
    }

    # THE CONSTRAINT LINE (2026-11-29). The plan alone let a round read the rules and never take them: the work item's
    # plan was written, the constraint it is bound by was not. An intent now carries both, because the card in the root
    # AGENTS.md asks for the constraint before the hand moves, and this is the one place the intent is recorded.
    if ($Intent -notmatch '(?i)class:' -or $Intent -notmatch '(?i)rule:') {
        Write-Host 'act: REFUSED - the intent carries the plan, not the constraint it is bound by.'
        Write-Host '  Write both: -Intent "class: doc rule: a cited reading has its copy in the repository, and the page is sized for its reader ..."'
        Write-Host '  class is one of: doc, code, commit, batch, answer. rule names the constraint this step obeys.'
        exit 6
    }

    # THE ITEM'S RULES (2026-11-29). The constraint line binds the STEP; this binds the ITEM, one clause per rule the
    # item will be held to, and it is written to a record the commit hook reads. The failure it answers: a step could be
    # entered with a plausible constraint and the item still broke five rules, because the item never had a list to keep.
    # A step that continues an item whose list is already recorded is not opening a new item: the clauses come from the
    # step that wrote them, so the gate below asks only when no list exists yet (2026-11-29: a precheck re-run on a
    # recorded item was refused for a list it already had).
    $recordedClauses = 0
    $recordedRulesPath = Join-Path $repo '.acceptance/work-item-rules.json'
    if (Test-Path -LiteralPath $recordedRulesPath) {
        try {
            $recordedClauses = @((Get-Content -LiteralPath $recordedRulesPath -Raw -Encoding utf8 | ConvertFrom-Json).rules | Where-Object { $_ }).Count
        }
        catch {
            $recordedClauses = 0
        }
    }

    if ($ruleList.Count -lt 3 -and $recordedClauses -lt 3 -and [string]::IsNullOrWhiteSpace($Verdicts)) {
        Write-Host 'act: REFUSED - the step states the constraint it is bound by, not the rules this ITEM will be held to.'
        Write-Host '  Write -Rules "<clause>; <clause>; <clause>" with at least three clauses, each at least 12 characters,'
        Write-Host '  one per rule this item can break; at the end, answer them with -Verdicts "<kept|broken>; ...".'
        exit 7
    }
}

$committed = Get-ChildItem -LiteralPath $rulesDir -Filter ('{0:D2}-*.md' -f $Step) | Where-Object { $_.Name -notlike '*.local.md' } | Select-Object -First 1
if ($null -eq $committed) {
    Write-Host "act: no rule file for step $Step"
    exit 2
}

$local = Join-Path $rulesDir ($committed.BaseName + '.local.md')
$content = Get-Content -LiteralPath $committed.FullName -Encoding utf8
$sha = (Get-FileHash -LiteralPath $committed.FullName -Algorithm SHA256).Hash.Substring(0, 12)
$tokenPath = Join-Path $repo '.acceptance/step-token.json'

if ($Confirm) {
    # Confirming a read: the token comes from the FIRST line of the last full print. Nothing is printed here on purpose -
    # the whole text already went out in the print command, and a confirm must not become a second, smaller read.
    if (-not (Test-Path -LiteralPath $tokenPath)) {
        Write-Host "act: REFUSED - no read-token was stamped; print the step first."
        exit 3
    }
    $saved = Get-Content -LiteralPath $tokenPath -Encoding utf8 -Raw | ConvertFrom-Json
    if ($saved.step -ne $Step -or $saved.sha -ne $sha -or $saved.token -ne $Confirm) {
        Write-Host "act: REFUSED - the token does not match the last full print of step $Step. Print it again and read it whole."
        exit 3
    }
    $lines = @()
    if (Test-Path -LiteralPath $recordPath) { $lines = @(Get-Content -LiteralPath $recordPath -Encoding utf8) }
    $entry = '{0:D2}  {1}  {2}' -f $Step, $sha, $committed.Name
    $lines = @($lines | Where-Object { $_ -notmatch ('^{0:D2}\s' -f $Step) }) + $entry
    Set-Content -LiteralPath $recordPath -Encoding utf8 -Value $lines
    Write-Host "act: step $Step recorded for the commit hook (read-token confirmed)."
    if ($Then) {
        Write-Host "act: running: $Then"
        & powershell -NoProfile -ExecutionPolicy Bypass -Command $Then
        exit $LASTEXITCODE
    }
    exit 0
}

# THE READ TOKEN. The first line of the print carries a value that exists nowhere else; the record is written only when
# that value is passed back with -Confirm. A piped or truncated print (`| Select-Object -Last 8`) never carries it, so
# the shortcut cannot produce a record - the commit hook then reports the step missing, instead of trusting a print.
$token = -join (1..4 | ForEach-Object { '{0:x2}' -f (Get-Random -Minimum 0 -Maximum 256) })
$tokenDir = Split-Path -Parent $tokenPath
if (-not (Test-Path -LiteralPath $tokenDir)) { New-Item -ItemType Directory -Path $tokenDir | Out-Null }
[pscustomobject]@{ step = $Step; sha = $sha; token = $token; intent = $Intent.Trim(); at = [datetime]::UtcNow.ToString('o', [System.Globalization.CultureInfo]::InvariantCulture) } |
    ConvertTo-Json | Set-Content -LiteralPath $tokenPath -Encoding utf8

Write-Host "===== step $Step [read-token $token] - $($committed.Name) ($($content.Count) lines) ====="
$content | ForEach-Object { Write-Host $_ }
Write-Host "===== step $Step - $(Split-Path -Leaf $local) ====="
if (Test-Path -LiteralPath $local) {
    Get-Content -LiteralPath $local -Encoding utf8 | ForEach-Object { Write-Host $_ }
    Write-Host "===== end of step $Step ($($content.Count) + $((Get-Content -LiteralPath $local).Count) lines) ====="
}
else {
    Write-Host '(no local sibling on this checkout)'
}

# The intent is recorded beside the rules it was written against, and printed after them so the transcript pairs the plan
# with the rules that bind it. A gated build/deploy/driver can read .acceptance/step-intent.txt to echo what was planned.
$intentPath = Join-Path $repo '.acceptance/step-intent.txt'
$intentLines = @()
if (Test-Path -LiteralPath $intentPath) {
    $intentLines = @(Get-Content -LiteralPath $intentPath -Encoding utf8 | Where-Object { $_ -and $_ -notmatch '^#' -and $_ -notmatch ('^{0}\|' -f $Step) })
}
$intentLines += ('{0}|{1}|{2}|{3}' -f $Step, $sha, [datetime]::UtcNow.ToString('o', [System.Globalization.CultureInfo]::InvariantCulture), $Intent.Trim())
Set-Content -LiteralPath $intentPath -Encoding utf8 -Value (@('# written by tools/act.ps1 - the plan each step was entered with') + $intentLines)
Write-Host "act: INTENT for step ${Step}: $($Intent.Trim())"

# THE ITEM'S RULES, recorded and printed beside the intent. The step's constraint says what class of work this is; this
# says which rules the ITEM will be held to, and it is the record the commit hook reads. The failure it answers: every
# round printed the rules and the item still broke five of them, because no round ever wrote down what its own item was
# bound by or answered the list at the end.
$itemRulesPath = Join-Path $repo '.acceptance/work-item-rules.json'
if (-not [string]::IsNullOrWhiteSpace($Verdicts)) {
    if (-not (Test-Path -LiteralPath $itemRulesPath)) {
        Write-Host 'act: REFUSED - no item rules were recorded this round, so there is nothing to answer.'
        exit 8
    }

    $record = Get-Content -LiteralPath $itemRulesPath -Encoding utf8 -Raw | ConvertFrom-Json
    $clauses = @($record.rules)
    $answers = @($Verdicts -split ';' | ForEach-Object { $_.Trim() } | Where-Object { $_ })
    if ($answers.Count -ne $clauses.Count) {
        Write-Host ("act: REFUSED - the item's list has {0} clause(s) and the verdicts answer {1}." -f $clauses.Count, $answers.Count)
        exit 8
    }

    for ($i = 0; $i -lt $answers.Count; $i++) {
        if ($answers[$i] -notmatch '(?i)^(kept|broken)\b') {
            Write-Host ("act: REFUSED - verdict {0} is '{1}'; say kept, or broken and the break." -f ($i + 1), $answers[$i])
            exit 8
        }

        # A verdict with no parenthesised reading is the same word the list was supposed to stop being: "kept" alone is
        # what every broken clause also said before it was found out (2026-11-29). The bracket carries where it held or
        # what broke, so the reader can open the place instead of trusting the word.
        if ($answers[$i] -notmatch '\(([^)]{10,})\)') {
            Write-Host ("act: REFUSED - verdict {0} has no reading in brackets: write kept (where it held), or broken (what broke)." -f ($i + 1))
            exit 8
        }
    }

    # A PSCustomObject from ConvertFrom-Json has only the properties the file carried, so a new one is built here rather
    # than assigned (assigning answeredAt threw "cannot find the property" on 2026-11-29 and the answer was never stored).
    [pscustomobject]@{
        step = $record.step
        at = $record.at
        rules = $clauses
        verdicts = $answers
        # The precheck is the record that makes "an edit after the check" answerable, so answering the list keeps it.
        precheck = $record.precheck
        answeredAt = [datetime]::UtcNow.ToString('o', [System.Globalization.CultureInfo]::InvariantCulture)
    } | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $itemRulesPath -Encoding utf8
    Write-Host 'act: the item rules are answered:'
    for ($i = 0; $i -lt $answers.Count; $i++) {
        Write-Host ("  {0}. {1} -> {2}" -f ($i + 1), $clauses[$i], $answers[$i])
    }

    exit 0
}

# A step that continues an item keeps the list the item was opened with: writing an empty list here is how the 04:08
# precheck erased four answered clauses and left the hook nothing to ask about (2026-11-29).
$recordedRules = @()
if (Test-Path -LiteralPath $itemRulesPath) {
    try {
        $recordedRules = @((Get-Content -LiteralPath $itemRulesPath -Raw -Encoding utf8 | ConvertFrom-Json).rules | Where-Object { $_ })
    }
    catch {
        $recordedRules = @()
    }
}

$precheckRecord = $null
if (-not [string]::IsNullOrWhiteSpace($Precheck)) {
    # A precheck that names no line is a sentence, not a chain: the four lines end where a file and a line number say so,
    # and asking for two of them here is what tells a chain from a promise (2026-11-29: the earlier prechecks carried
    # prose only, and nothing could check whether the chain had been read).
    $anchors = [regex]::Matches($Precheck, '[A-Za-z0-9_./\\-]+\.(?:cs|md|ps1|json):\d+')
    if ($anchors.Count -lt 2 -and $Precheck -notmatch '(?i)\btools only\b') {
        Write-Host 'act: REFUSED - the precheck names no chain: give at least two file:line anchors (the origin, the line that produces it, a caller).'
        Write-Host '  A chain with no line numbers is the same promise in longer words.'
        exit 9
    }

    $running = @(Get-Process -Name CasualtiesUnknown -ErrorAction SilentlyContinue).Count
    $srcDirty = @(& git status --porcelain -- src 2>$null | Where-Object { $_ })
    $precheckRecord = [pscustomobject]@{
        at = [datetime]::UtcNow.ToString('o', [System.Globalization.CultureInfo]::InvariantCulture)
        clients = $running
        note = $Precheck.Trim()
        srcDirty = $srcDirty.Count
    }

    if ($srcDirty.Count -gt 0) {
        # A check recorded over an edit cannot tell which came first, so the record says so and the list must answer for
        # it: the difference between "checked, then edited" and "edited, then checked" is the whole point (2026-11-29).
        Write-Host ("act: {0} src file(s) were already dirty when the precheck was taken - say so in a verdict." -f $srcDirty.Count)
    }

    Write-Host ("act: precheck recorded at {0}: {1} client(s) running; chain: {2}" -f $precheckRecord.at, $running, $precheckRecord.note)
    if ($running -ne 0) {
        Write-Host "act: WARNING - $running client(s) run while this item's source will be edited; the commit hook will refuse it."
    }
}

$rulesToWrite = if ($ruleList.Count -gt 0) { $ruleList } else { $recordedRules }

[pscustomobject]@{
    step = $Step
    at = [datetime]::UtcNow.ToString('o', [System.Globalization.CultureInfo]::InvariantCulture)
    rules = $rulesToWrite
    verdicts = @()
    precheck = $precheckRecord
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $itemRulesPath -Encoding utf8
Write-Host "act: this item is held to $($rulesToWrite.Count) rule(s), and the commit hook will ask for the verdicts:"
$rulesToWrite | ForEach-Object { Write-Host "  - $_" }

# THE BEHAVIOUR DIGEST. The rules above are long; what the work will be held to is short. Printed last, after the rules
# and the intent, so the first thing in view when the work starts is the action-level form (2026-11-07: the user asked
# for the rules to carry weight during the work, not to be a dead letter).
$behaviourPath = Join-Path $rulesDir 'behaviour.md'
if (Test-Path -LiteralPath $behaviourPath) {
    Write-Host '===== the behaviours this step is judged by - behaviour.md ====='
    Get-Content -LiteralPath $behaviourPath -Encoding utf8 | ForEach-Object { Write-Host $_ }
}

$marker = Join-Path $repo $MarkerPath
$dir = Split-Path -Parent $marker
if (-not (Test-Path -LiteralPath $dir)) { New-Item -ItemType Directory -Path $dir | Out-Null }
# The marker accumulates: a round walks several steps, and each one stays armed for the window. One entry per line, newest last.
$entries = @()
if (Test-Path -LiteralPath $marker) {
    $entries = @(Get-Content -LiteralPath $marker -Encoding utf8 | Where-Object { $_ -and $_ -notmatch '^#' -and $_ -match '^\d+\|' })
}
$entries = @($entries | Where-Object { $_ -notmatch ('^{0}\|' -f $Step) })
$entries += ('{0}|{1}|{2}' -f $Step, $sha, [datetime]::UtcNow.ToString('o', [System.Globalization.CultureInfo]::InvariantCulture))
Set-Content -LiteralPath $marker -Encoding utf8 -Value (@('# written by tools/act.ps1 - the marker require-active-step.ps1 demands') + $entries)
Write-Host "act: step $Step is armed ($sha); build, deploy and the acceptance driver accept it for 45 minutes."
# The rule that keeps getting broken at the moment this print is made: the print is run through a pipe to save room, the
# read-token line is cut, and the step is an unread step. Say it where the hand is, every time.
Write-Host 'act: print this whole - a piped print loses the token line and the step counts as unread.'

# The record follows the LAST print of the step: an unconfirmed print removes any earlier entry, so a truncated read can
# never ride on an honest one from earlier in the round.
$lines = @()
if (Test-Path -LiteralPath $recordPath) { $lines = @(Get-Content -LiteralPath $recordPath -Encoding utf8) }
$lines = @($lines | Where-Object { $_ -notmatch ('^{0:D2}\s' -f $Step) })
Set-Content -LiteralPath $recordPath -Encoding utf8 -Value $lines
Write-Host "act: step $Step is ARMED but NOT recorded - pass the read-token from the FIRST line of this print:"
Write-Host "act:   powershell -ExecutionPolicy Bypass -File tools/act.ps1 -Step $Step -Confirm <token from the first line>"
Write-Host 'act: a piped or truncated print loses that line, so it cannot make a record.'

if ($Then) {
    Write-Host "act: running: $Then"
    & powershell -NoProfile -ExecutionPolicy Bypass -Command $Then
    exit $LASTEXITCODE
}

exit 0

