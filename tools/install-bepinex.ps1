#Requires -Version 7.0

<#
.SYNOPSIS
    Provisions the BepInEx 5 layer a fresh Casualties Unknown 1.0 install lacks.

.DESCRIPTION
    This script copies a BepInEx 5 x64 layer into <game-dir>
    and verifies the files the preloader needs. It never touches the game's own
    files, and it is idempotent: a complete layer is reported and left alone.

    Supply -SourceDir or explicitly request the pinned download with -Download.
    Only files in the newly created download directory are temporary.

.PARAMETER GameDir
    The game install root (the folder holding CasualtiesUnknown.exe).

.PARAMETER SourceDir
    A folder whose layout is `winhttp.dll`, `doorstop_config.ini`, `BepInEx\...`
    (a game install that already has BepInEx, or an extracted BepInEx zip).

.PARAMETER Download
    Fetch the pinned BepInEx zip from GitHub when no local layer is found.

.EXAMPLE
    ./tools/install-bepinex.ps1 -GameDir "<game-dir>" -SourceDir "<extracted-layer>"

.EXAMPLE
    ./tools/install-bepinex.ps1 -GameDir "<game-dir>" -Download
#>
[CmdletBinding(DefaultParameterSetName = 'Install')]
param(
    [Parameter(Mandatory = $true, ParameterSetName = 'Install', Position = 0)]
    [string]$GameDir,

    [Parameter(ParameterSetName = 'Install', Position = 1)]
    [string]$SourceDir,

    [Parameter(ParameterSetName = 'Install')]
    [switch]$Download,

    [Parameter(Mandatory = $true, ParameterSetName = 'Help')]
    [Alias('h')][switch]$Help
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($Help -or $GameDir -eq '--help') { Get-Help $PSCommandPath -Full; return }
. (Join-Path $PSScriptRoot 'scratch.ps1')

$pinnedVersion = '5.4.23.4'
$pinnedUrl = "https://github.com/BepInEx/BepInEx/releases/download/v$pinnedVersion/BepInEx_win_x64_$pinnedVersion.zip"
$requiredFiles = @(
    'winhttp.dll',
    'doorstop_config.ini',
    'BepInEx\core\BepInEx.dll',
    'BepInEx\core\BepInEx.Preloader.dll',
    'BepInEx\core\0Harmony.dll'
)

function Test-Layer([string]$Root) {
    foreach ($relative in @('winhttp.dll', 'doorstop_config.ini', 'BepInEx\core\BepInEx.dll')) {
        if (-not (Test-Path -LiteralPath (Join-Path $Root $relative))) { return $false }
    }

    return $true
}

if (-not (Test-Path -LiteralPath $GameDir)) {
    Write-Error "Game directory not found: $GameDir"
    exit 2
}

$game = (Resolve-Path -LiteralPath $GameDir).Path
if ($game -match 'sandbox') {
    Write-Error "GameDir '$game' looks like a sandbox path. Install the layer into the real game directory only."
    exit 2
}

if (-not (Test-Path -LiteralPath (Join-Path $game 'CasualtiesUnknown.exe'))) {
    Write-Error "Not a Casualties Unknown install (CasualtiesUnknown.exe is missing): $game"
    exit 2
}

if (Test-Layer $game) {
    $core = Join-Path $game 'BepInEx\core\BepInEx.dll'
    $version = (Get-Item -LiteralPath $core).VersionInfo.FileVersion
    Write-Output "BepInEx layer already installed (BepInEx $version): $game"
    exit 0
}

function Install-Layer([string]$Source) {
    if ([string]::IsNullOrWhiteSpace($Source) -or -not (Test-Layer $Source)) {
        Write-Error @"
No BepInEx layer found to copy.

Pass -SourceDir <a game install that has BepInEx, or an extracted BepInEx zip>,
or -Download to fetch BepInEx $pinnedVersion from GitHub.
"@
        exit 2
    }

    Write-Output "Installing the BepInEx layer from $Source"
    foreach ($relative in @('winhttp.dll', 'doorstop_config.ini')) {
        Copy-Item -LiteralPath (Join-Path $Source $relative) -Destination (Join-Path $game $relative) -Force
    }

    $targetBepInEx = Join-Path $game 'BepInEx'
    New-Item -ItemType Directory -Path $targetBepInEx -Force | Out-Null
    foreach ($folder in @('core', 'patchers', 'plugins')) {
        $from = Join-Path $Source "BepInEx\$folder"
        if (-not (Test-Path -LiteralPath $from)) { continue }
        $to = Join-Path $targetBepInEx $folder
        New-Item -ItemType Directory -Path $to -Force | Out-Null
        Copy-Item -Path (Join-Path $from '*') -Destination $to -Recurse -Force
    }
}

if ([string]::IsNullOrWhiteSpace($SourceDir) -and $Download) {
    Invoke-CuoScratch 'bepinex' {
        param($temp)
        $zip = Join-Path $temp "BepInEx_win_x64_$pinnedVersion.zip"
        Write-Output "Downloading BepInEx $pinnedVersion from $pinnedUrl"
        Invoke-WebRequest -Uri $pinnedUrl -OutFile $zip -UseBasicParsing
        $extract = Join-Path $temp 'extracted'
        Expand-Archive -LiteralPath $zip -DestinationPath $extract
        Install-Layer $extract
    }
} else {
    Install-Layer $SourceDir
}

foreach ($relative in $requiredFiles) {
    if (-not (Test-Path -LiteralPath (Join-Path $game $relative))) {
        Write-Error "The copied layer is incomplete: $relative is missing after the copy."
        exit 2
    }
}

$version = (Get-Item -LiteralPath (Join-Path $game 'BepInEx\core\BepInEx.dll')).VersionInfo.FileVersion
Write-Output "BepInEx layer installed (BepInEx $version): $game"
Write-Output "Next: tools/deploy.ps1 -GameDir `"$game`""
