<#
.SYNOPSIS
Tests the Mod tool with a disposable sample project. Pass -GameDir to check plugin packaging too.
.EXAMPLE
./tools/test-mod-tool.ps1 -GameDir '<game-dir>'
#>
[CmdletBinding()]
param([string]$GameDir, [Alias('h')][switch]$Help)

$ErrorActionPreference = 'Stop'
if ($Help -or $GameDir -eq '--help') { Get-Help $PSCommandPath -Full; return }
. (Join-Path $PSScriptRoot 'scratch.ps1')
$PSNativeCommandUseErrorActionPreference = $false
$tool = Join-Path $PSScriptRoot 'CasualtiesUnknownOnline.ModTool'
$dll = Join-Path $tool 'bin/Debug/net10.0/CasualtiesUnknownOnline.ModTool.dll'

function Invoke-ModCheck([string[]]$Arguments, [int]$Expected = 0) {
    $text = (& dotnet $dll @Arguments 2>&1 | Out-String)
    if ($LASTEXITCODE -ne $Expected) { throw "Unexpected exit $LASTEXITCODE for $Arguments`n$text" }
    return $text
}

function Build-ModSample([string]$Folder, [string[]]$Options = @()) {
    & dotnet build $Folder --verbosity quiet @Options
    if ($LASTEXITCODE -ne 0) { throw "Build failed in $Folder" }
}

Build-ModSample $tool
if (Get-ChildItem (Split-Path $dll) -File | Where-Object { $_.Name -match '^(UnityEngine|Assembly-CSharp|steam_api)' }) {
    throw 'The test host must run without Unity, game DLLs or the native Steam API.'
}

Invoke-CuoScratch 'mod-tool' {
    param($root)
    Write-Output "Mod test directory $root"
    $project = Join-Path $root 'Sample Mod'
    $id = 'org.example.custody'
    $sample = Join-Path $project "bin/Debug/netstandard2.1/$id.dll"
    $null = Invoke-ModCheck @('new', $project, $id)
    $null = Invoke-ModCheck @('new', $project, $id) 1
    Build-ModSample $project
    $report = Invoke-ModCheck @('custody', $sample, $id) | ConvertFrom-Json
    if (!$report.ok -or $report.loaded[0].Id -ne $id -or $report.assemblies[0].Sha256 -ne (Get-FileHash $sample).Hash) {
        throw 'The starter did not execute through the expected assembly.'
    }
    $api = Join-Path $root 'api.md'
    $null = Invoke-ModCheck @('api', $api)
    if (!(Select-String -Path $api -SimpleMatch 'IModGameState.TryGetItem' -Quiet)) { throw 'Missing item API entry.' }
    $zip = Join-Path $root 'mod.zip'
    $null = Invoke-ModCheck @('pack', $sample, $zip) 1
    if (Test-Path -LiteralPath $zip) { throw 'An offline assembly was packaged.' }

    if ($GameDir) {
        Build-ModSample $project @("-p:GameDir=$GameDir")
        $plugin = Join-Path $project "bin/Plugin/Debug/netstandard2.1/$id.dll"
        $null = Invoke-ModCheck @('pack', $plugin, $zip, '--plugins', (Join-Path $GameDir 'BepInEx/plugins'))
        $unpack = Join-Path $root 'Unpacked'
        Expand-Archive -LiteralPath $zip -DestinationPath $unpack
        $files = @(Get-ChildItem -LiteralPath $unpack -File -Recurse)
        $installed = Join-Path $unpack "BepInEx/plugins/$id.dll"
        if ($files.Count -ne 1 -or (Get-FileHash $installed).Hash -ne (Get-FileHash $plugin).Hash) { throw 'Package differs from input.' }
        Rename-Item -LiteralPath $installed -NewName 'renamed.dll'
        $conflict = Join-Path $root 'conflict.zip'
        $reason = Invoke-ModCheck @('pack', $plugin, $conflict, '--plugins', $unpack) 1
        if ($reason -notmatch 'conflicts with' -or (Test-Path -LiteralPath $conflict)) { throw "Conflict missed: $reason" }
    }

    Copy-Item -LiteralPath (Join-Path $tool 'Fixtures/Refusals.cs.txt') -Destination (Join-Path $project 'Refusals.cs')
    Build-ModSample $project
    $failure = Invoke-ModCheck @('check', $sample) 1 | ConvertFrom-Json
    foreach ($term in 'org.example.missing', 'SemVer', 'NoContract') {
        if ($failure.ok -or !($failure.diagnostics -match $term)) { throw "Expected $term in $($failure.diagnostics)" }
    }
}
Write-Output 'PASS: starter, offline custody, API, malformed declarations and dependency diagnostics.'
if ($GameDir) { Write-Output 'PASS: plugin packaging, file identity and renamed plugin conflict.' }
