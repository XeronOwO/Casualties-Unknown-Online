<#
.SYNOPSIS
Builds the CUO solution and deploys the plugin into the game's BepInEx/plugins/CasualtiesUnknownOnline/ folder.

.DESCRIPTION
Deploys the plugin's runtime DLLs (plugin, Runtime, Abstractions, Microsoft.Extensions.*,
System.*) plus Steamworks.NET.dll and steam_api64.dll from references/ into
<game>/BepInEx/plugins/CasualtiesUnknownOnline/. Refuses to run while the game is running.

.PARAMETER GameDir
Path to the game installation. If omitted, reads the CUO_GAME_DIR environment variable.

.PARAMETER Packed
Deploys the SINGLE-FILE artifact instead of the loose set: the plugin plus every managed dependency packed into
one `CasualtiesUnknownOnline.dll` (tools/package-single-file.ps1), with `steam_api64.dll` the only loose file.
The normal deployment is unchanged when the switch is absent.

.EXAMPLE
./tools/deploy.ps1 -GameDir "<game-dir>"

.EXAMPLE
./tools/deploy.ps1 -GameDir "<game-dir>" -Packed

.EXAMPLE
$env:CUO_GAME_DIR = "<game-dir>"
./tools/deploy.ps1
#>
param(
    [string]$GameDir = $env:CUO_GAME_DIR,
    [switch]$Packed,
    # The batch-only acceptance channel is its own plug-in assembly and is NOT part of a production install: the shipped
    # mod never references it. Pass this only for an acceptance run; without it the file is not deployed, and a stale copy
    # from an earlier batch is removed so a "production" install really has none.
    [switch]$Acceptance
)

$ErrorActionPreference = "Stop"
# tools/deploy.ps1 — the repo root is one level up.
$RepoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)

. (Join-Path $PSScriptRoot 'plugin-files.ps1')

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    Write-Error "Game directory not specified. Pass -GameDir or set the CUO_GAME_DIR environment variable."
    exit 1
}

# Sandboxie paths (e.g. a sandbox redirection root such as <sandbox-root>) are a redirection layer —
# the sandbox instance reads through to the host's game directory, so deploying
# there is both redundant and a way to corrupt the sandbox copy. This guard is
# the hard gate: deploy to the real game directory only.
if ($GameDir -match "sandbox") {
    Write-Error "GameDir '$GameDir' looks like a sandbox path. Sandbox instances read through to the host's game directory — deploy to the real game directory only."
    exit 1
}

Assert-CuoGameAssembly $GameDir
$gameProc = Get-Process -Name CasualtiesUnknown -ErrorAction SilentlyContinue
if ($gameProc) {
    Write-Error "The game is running (PID $($gameProc.Id -join ', ')). Close it before deploying."
    exit 1
}

# Commit before deploy: the artefact identity must name a commit that is already on record. A dirty tracked tree means the
# DLLs about to be installed were built from code that exists nowhere in git, and the deployed identity would be a lie.
$dirty = @(git -C $RepoRoot status --porcelain --untracked-files=no 2>$null)
if ($dirty.Count -gt 0) {
    Write-Error "The working tree has uncommitted changes; commit them before deploying. Changed: $($dirty -join '; ')"
    exit 1
}

# Second line of defence: a loaded plugin DLL is held open by the game process,
# so a locked file in the deploy target is the ground truth that a game
# instance (possibly one the process check could not name) is still running.
# Covers launch-transient states and leftover instances.
function Test-FileLocked([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { return $false }
    try {
        $fs = [System.IO.File]::Open($path, 'Open', 'ReadWrite', 'None')
        $fs.Close()
        return $false
    } catch {
        return $true
    }
}
$targetDir = Join-Path $GameDir "BepInEx\plugins\CasualtiesUnknownOnline"
$locked = Get-ChildItem -LiteralPath $targetDir -Filter *.dll -ErrorAction SilentlyContinue |
    Where-Object { Test-FileLocked $_.FullName }
if ($locked) {
    Write-Error "Plugin DLLs are locked: $($locked.Name -join ', '). The game (or a leftover instance) is holding them. Close it before deploying."
    exit 1
}

Write-Host "Building solution..."
dotnet build (Join-Path $RepoRoot "CasualtiesUnknownOnline.slnx") --verbosity quiet -nodeReuse:false -p:UseSharedCompilation=false
if ($LASTEXITCODE -ne 0) {
    Write-Error "Build failed."
    exit $LASTEXITCODE
}

# Resolve the whole deployment before writing to the game. A missing satellite
# assembly must not leave a mod built against an older Abstractions contract.
$satelliteFiles = @{}
if ($Packed) {
    $packOut = Join-Path (Get-CuoProjectOutput 'Plugin') 'packed'
    & (Join-Path $PSScriptRoot 'package-single-file.ps1') -GameDir $GameDir -OutputDir $packOut
    if ($LASTEXITCODE -ne 0) { throw 'Packing failed.' }
    $pluginFiles = @{
        'CasualtiesUnknownOnline.dll' = Get-CuoRequiredFile $packOut 'CasualtiesUnknownOnline.dll'
        'steam_api64.dll' = Get-CuoRequiredFile (Join-Path $RepoRoot 'references') 'steam_api64.dll'
    }
} else {
    $pluginFiles = Get-CuoPluginFiles -Acceptance:$Acceptance
    foreach ($mod in (Get-CuoBundledMods | Where-Object { $_.Deploy })) {
        $satelliteFiles[$mod.Folder] = Get-CuoModFiles $mod
    }
}

New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
foreach ($name in ($pluginFiles.Keys | Sort-Object)) {
    try {
        Copy-Item -LiteralPath $pluginFiles[$name] -Destination (Join-Path $targetDir $name) -Force
    } catch {
        Write-Error "Failed to deploy $name. Check for locked DLLs or a running game: $_"
        exit 1
    }
    Write-Host "  deployed $name"
}

# Also remove the batch-only channel when returning to a production install.
$stale = Get-ChildItem -LiteralPath $targetDir -Filter *.dll -File |
    Where-Object { -not $pluginFiles.ContainsKey($_.Name) }
foreach ($file in $stale) {
    Remove-Item -LiteralPath $file.FullName -Force
    Write-Host "  removed stale $($file.Name)"
}

if ($Packed) {
    Write-Host "Deployed CUO (packed) to $targetDir"
    exit 0
}

foreach ($folder in $satelliteFiles.Keys) {
    $modDir = Join-Path $GameDir "BepInEx\plugins\$folder"
    if (-not (Test-Path -LiteralPath $modDir)) {
        New-Item -ItemType Directory -Path $modDir | Out-Null
    }

    foreach ($assembly in $satelliteFiles[$folder].Keys) {
        $source = $satelliteFiles[$folder][$assembly]
        Copy-Item -LiteralPath $source -Destination (Join-Path $modDir $assembly) -Force
        Write-Host "  deployed $folder/$assembly ($((Get-Item -LiteralPath $source).LastWriteTime.ToString('MM-dd HH:mm')))"
    }
}

# The game reads its Steam app id from `steam_appid.txt` in its own folder; without it
# `SteamAPI.InitEx` fails ("No appID found") and the mod cannot initialize Steam, so a
# release install that never shipped the file has a working game but a dead multiplayer
# path. Deploy writes the id for the 1.0 release install and leaves it alone when it
# already matches. The project targets 1.0 only (2026-11-09); the demo's install is not a
# supported target and gets no file from this script.
$releaseInstall = "Casualties Unknown"
$releaseAppId = "4576490"
$installName = Split-Path -Leaf $GameDir
$appIdFile = Join-Path $GameDir "steam_appid.txt"
if ($installName -eq $releaseInstall) {
    $current = if (Test-Path -LiteralPath $appIdFile) { (Get-Content -LiteralPath $appIdFile -Raw).Trim() } else { $null }
    if ($current -ne $releaseAppId) {
        Set-Content -LiteralPath $appIdFile -Value $releaseAppId -Encoding ASCII -NoNewline
        Write-Host "  wrote steam_appid.txt ($releaseAppId) — the game needs it to initialize Steam"
    }
} else {
    Write-Host "  steam_appid.txt: '$installName' is not the 1.0 release install; left alone (SteamAPI.InitEx needs it in the game folder)"
}

Write-Host "Deployed CUO to $targetDir"
