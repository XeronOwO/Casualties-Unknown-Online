#Requires -Version 5.1

<#
.SYNOPSIS
Drive a newly launched local client from a dedicated launch directory, never by image path.
.DESCRIPTION
Use `launch --out-dir $runDir --pids $runDir/pids.json` with a fresh directory. Reused clients
and clients not started by that launch are intentionally excluded. No OS input or forced exit.
Use `-Help` to show this usage. Recipe values accept comma-separated `key=value` pairs; commas
inside brackets, braces, parentheses or quotes remain part of the value.
.PARAMETER RunDir
Fresh directory created by the acceptance launch command, containing its PID receipt and launch log.
.PARAMETER Role
The launched client to drive: host, guest or alt.
.PARAMETER Action
An action supported by the in-process acceptance driver.
.PARAMETER Control
Control ID for click or set-text actions.
.PARAMETER Recipe
Name of a source recipe under tools/acceptance/recipes.
.PARAMETER Values
Recipe arguments as comma-separated key=value pairs. Nested or quoted commas are preserved.
.PARAMETER Declare
Name of a driver declaration to install before recipe use.
.PARAMETER X
Unity window-relative horizontal coordinate for pointer actions.
.PARAMETER Y
Unity window-relative vertical coordinate for pointer actions.
.PARAMETER Text
Text sent to the selected control or console action.
.PARAMETER Argument
Optional filter used by diagnostic log actions.
.PARAMETER Help
Print this usage without requiring a launch receipt or client selection.
.EXAMPLE
./tools/acceptance/drive-client.ps1 -RunDir $runDir -Role host -Action state
.EXAMPLE
./tools/acceptance/drive-client.ps1 -RunDir $runDir -Role guest -Action set-text -Control ip.display_name -Text 'Guest Two'
.EXAMPLE
./tools/acceptance/drive-client.ps1 -RunDir $runDir -Role host -Action start-run
.EXAMPLE
./tools/acceptance/drive-client.ps1 -RunDir $runDir -Role guest -Action recipe -Recipe virtual-input -Values mode=move,x=120,y=80,button=0
.EXAMPLE
./tools/acceptance/drive-client.ps1 -Help
#>
[CmdletBinding(DefaultParameterSetName = 'Run')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Run')][string]$RunDir,
    [Parameter(Mandatory, ParameterSetName = 'Run')][ValidateSet('host','guest','alt')][string]$Role,
    [Parameter(Mandatory, ParameterSetName = 'Run')][ValidateSet('ping','pid','state','open-window','close-window','click','set-text','start-run',
        'select-character','pick-character','leave-world','leave-world-intent','continue-run','console','console-ui','console-enter','console-state','console-accept','console-arrow',
        'block-force','block-reconcile-now','minigame-frames','log-path','log-tail','log-offset','log-since','recipe','declare','quit','pointer')][string]$Action,
    [string]$Control, [string]$Recipe, [string[]]$Values, [string]$Declare,
    [int]$X = -1, [int]$Y = -1, [string]$Text, [string]$Argument,
    [Parameter(Mandatory, ParameterSetName = 'Help')][Alias('h')][switch]$Help
)

if ($Help) {
    Get-Help -Name $PSCommandPath -Detailed | Out-String -Width 120
    return
}

$ErrorActionPreference = 'Stop'
$recipeValues = @()
foreach ($value in $Values) {
    if ([string]::IsNullOrWhiteSpace($value)) { continue }
    $start = 0
    $depth = 0
    $quote = [char]0
    $escaped = $false
    for ($index = 0; $index -lt $value.Length; $index++) {
        $character = $value[$index]
        if ($escaped) { $escaped = $false; continue }
        if ($quote -ne [char]0) {
            if ($character -eq '\') { $escaped = $true; continue }
            if ($character -eq $quote) { $quote = [char]0 }
            continue
        }
        if ($character -eq '"' -or $character -eq "'") { $quote = $character; continue }
        if ($character -eq '[' -or $character -eq '{' -or $character -eq '(') { $depth++; continue }
        if ($character -eq ']' -or $character -eq '}' -or $character -eq ')') { if ($depth -gt 0) { $depth-- }; continue }
        if ($character -eq ',' -and $depth -eq 0 -and $value.Substring($index + 1) -match '^\s*[A-Za-z_][A-Za-z0-9_-]*=') {
            $recipeValues += $value.Substring($start, $index - $start).Trim()
            $start = $index + 1
        }
    }
    if ($start -lt $value.Length) { $recipeValues += $value.Substring($start).Trim() }
}

$receipt = Get-Item -LiteralPath (Join-Path $RunDir 'pids.json')
$log = Get-Item -LiteralPath (Join-Path $RunDir 'launch.log')
$launch = Get-Content -LiteralPath $receipt.FullName -Raw -Encoding UTF8 | ConvertFrom-Json
$client = $launch.$Role
$ids = if ($Role -eq 'host') { @($client.pid) } else { @($client.pids) }
if (@($ids).Count -ne 1 -or -not $ids) { throw "Expected exactly one $Role PID in the receipt." }
$target = [int]$ids[0]
$lines = Get-Content -LiteralPath $log.FullName -Encoding UTF8
if (-not ($lines -match "^\d{2}:\d{2}:\d{2} $Role started$") -or
    -not ($lines -match "^\d{2}:\d{2}:\d{2} $Role PID $target first bottom placement verified$") -or
    (-not $client.box -and -not ($lines -match " $Role launch dispatched \(PID $target\)$"))) {
    throw 'No matching fresh launch and verified placement. Do not drive a reused client.'
}
$game = Get-Process -Id $target
$started = $game.StartTime.ToUniversalTime()
if ($game.ProcessName -ne 'CasualtiesUnknown' -or $started -lt $log.CreationTimeUtc -or $started -gt $receipt.LastWriteTimeUtc) {
    throw 'Process identity or creation time does not match the launch.'
}
$url = [uri]$client.url
if (-not $url.IsLoopback -or $url.Scheme -ne 'ws') { throw 'Expected a local driver endpoint.' }
$configuration = $launch.toolConfiguration
if ($configuration -isnot [string] -or $configuration -cnotin @('Debug', 'Release')) {
    throw 'The launch receipt does not identify a supported acceptance tool configuration.'
}
$driver = Join-Path $PSScriptRoot "../../tests/CasualtiesUnknownOnline.AcceptanceSuite/bin/$configuration/net10.0/CasualtiesUnknownOnline.AcceptanceSuite.exe"
if (-not (Test-Path -LiteralPath $driver -PathType Leaf)) { throw "Build the $configuration acceptance suite first." }
function Invoke-Drive([string]$Verb, [string[]]$Options) {
    if ($game.HasExited) { throw 'The launched client has exited.' }
    $result = & $driver drive --url $client.url --action $Verb --timeout-ms 10000 @Options
    if ($LASTEXITCODE -ne 0) { throw "Driver refused ${Verb}: $result" }
    $result
}

# The launcher already checked box membership before logging the verified PID.
# Check the live driver as well, in case a later client has taken over its port.
$identity = Invoke-Drive pid | ConvertFrom-Json
if ($identity.pid -ne $target) { throw 'The driver belongs to a different client.' }
if ($Action -eq 'pid') { return $identity | ConvertTo-Json -Compress }
if ($Action -eq 'pointer') {
    if ($X -lt 0 -or $Y -lt 0) { throw 'Specify -X and -Y in Unity screen coordinates.' }
    foreach ($mode in 'move','press','release') {
        Invoke-Drive recipe @('--recipe','virtual-input','--arg',"mode=$mode",'--arg',"x=$X",'--arg',"y=$Y",'--arg','button=0')
    }
    return
}
$options = @()
if ($Action -eq 'set-text' -and (-not $Control -or -not $PSBoundParameters.ContainsKey('Text'))) {
    throw 'Specify -Control and -Text for set-text.'
}
if ($PSBoundParameters.ContainsKey('Text')) { $options += @('--text', $Text) }
if ($PSBoundParameters.ContainsKey('Argument')) { $options += @('--argument', $Argument) }
if ($Control) { $options += @('--control', $Control) }
if ($Recipe) { $options += @('--recipe', $Recipe) }
if ($Declare) { $options += @('--declare', $Declare) }
foreach ($value in $recipeValues) { $options += @('--arg', $value) }
Invoke-Drive $Action $options
