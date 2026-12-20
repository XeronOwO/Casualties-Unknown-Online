#Requires -Version 5.1

<#
.SYNOPSIS
Drive a newly launched local client from a dedicated launch directory, never by image path.
.DESCRIPTION
Use launch --out-dir <run> --pids <run>/pids.json with a fresh directory. Reused clients
and clients not started by that launch are intentionally excluded. No OS input or forced exit.
.EXAMPLE
./tools/acceptance/drive-client.ps1 -RunDir <run> -Role host -Action state
.EXAMPLE
./tools/acceptance/drive-client.ps1 -RunDir <run> -Role guest -Action set-text -Control ip.display_name -Text 'Guest Two'
.EXAMPLE
./tools/acceptance/drive-client.ps1 -RunDir <run> -Role host -Action start-run
.EXAMPLE
./tools/acceptance/drive-client.ps1 -RunDir <run> -Role guest -Action recipe -Recipe virtual-input -Values mode=move,x=120,y=80,button=0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RunDir,
    [Parameter(Mandatory)][ValidateSet('host','guest','alt')][string]$Role,
    [Parameter(Mandatory)][ValidateSet('pid','state','open-window','close-window','click','set-text','start-run',
        'select-character','pick-character','console','console-ui','console-accept','console-arrow','recipe','declare','quit','pointer')][string]$Action,
    [string]$Control, [string]$Recipe, [string[]]$Values, [string]$Declare,
    [int]$X = -1, [int]$Y = -1, [string]$Text, [string]$Argument
)

$ErrorActionPreference = 'Stop'
$receipt = Get-Item -LiteralPath (Join-Path $RunDir 'pids.json')
$log = Get-Item -LiteralPath (Join-Path $RunDir 'launch.log')
$client = (Get-Content -LiteralPath $receipt.FullName -Raw -Encoding UTF8 | ConvertFrom-Json).$Role
$ids = if ($Role -eq 'host') { @($client.pid) } else { @($client.pids) }
if (@($ids).Count -ne 1 -or -not $ids) { throw "Expected exactly one $Role PID in the receipt." }
$target = [int]$ids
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
$driver = Join-Path $PSScriptRoot '../../tests/CasualtiesUnknownOnline.AcceptanceSuite/bin/Debug/net10.0/CasualtiesUnknownOnline.AcceptanceSuite.exe'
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
foreach ($value in $Values) { $options += @('--arg', $value) }
Invoke-Drive $Action $options
