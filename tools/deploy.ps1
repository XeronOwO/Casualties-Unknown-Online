<#
.SYNOPSIS
Builds the selected CUO plugins and deploys them into the game's BepInEx/plugins/ folder.

.DESCRIPTION
Deploys the plugin's runtime DLLs and matching CUO PDBs (plugin, Runtime, Abstractions, Microsoft.Extensions.*,
System.*) plus Steamworks.NET.dll and steam_api64.dll from references/ into
<game>/BepInEx/plugins/CasualtiesUnknownOnline/. Bundled mods use separate sibling directories.
Checks the selected install for a running game or locked plugin DLLs.

.PARAMETER GameDir
Path to the game installation. If omitted, reads the CUO_GAME_DIR environment variable.

.PARAMETER Packed
Deploys the SINGLE-FILE artifact instead of the loose set: the plugin plus every managed dependency packed into
one `CasualtiesUnknownOnline.dll` (tools/package-single-file.ps1), with `steam_api64.dll` the only loose file.
The normal deployment is unchanged when the switch is absent.

.PARAMETER Acceptance
Includes the separate driver for development input and automated acceptance.

.PARAMETER Edition
Standard deploys the development base. Select Pinyin, CasualtiesCraft, SkinSync or All to include add-ons.

.PARAMETER Configuration
Build and deploy Debug (default) or Release. Both include CUO symbols.

.PARAMETER Sandboxed
Targets an explicit Sandboxie drive-view shadow root. Only use for local development; extra DLLs are preserved.

.EXAMPLE
./tools/deploy.ps1 -GameDir "<game-dir>"

.EXAMPLE
./tools/deploy.ps1 -GameDir "<game-dir>" -Packed

.EXAMPLE
./tools/deploy.ps1 -GameDir "<sandboxie-drive-root>" -Sandboxed

.EXAMPLE
$env:CUO_GAME_DIR = "<game-dir>"
./tools/deploy.ps1
#>
param(
    [string]$GameDir = $env:CUO_GAME_DIR,
    [switch]$Packed,
    # The input driver is a separate plug-in, not a dependency of the shipped mod.
    [switch]$Acceptance,
    [ValidateSet('Standard', 'Pinyin', 'CasualtiesCraft', 'SkinSync', 'All')][string]$Edition = 'Standard',
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [switch]$Sandboxed
)

$ErrorActionPreference = "Stop"
# tools/deploy.ps1 — the repo root is one level up.
$RepoRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)

. (Join-Path $PSScriptRoot 'plugin-files.ps1')

if ([string]::IsNullOrWhiteSpace($GameDir)) {
    Write-Error "Game directory not specified. Pass -GameDir or set the CUO_GAME_DIR environment variable."
    exit 1
}

$GameDir = [IO.Path]::GetFullPath($GameDir)
if ($Packed -and ($Sandboxed -or $Acceptance -or $Edition -ne 'Standard')) { throw 'Packed deployment includes only the core plugin.' }
$shadow = Get-CuoSandboxTarget $GameDir -Sandboxed:$Sandboxed

Assert-CuoGameAssembly $GameDir -Sandboxed:$Sandboxed
$targetExe = [IO.Path]::GetFullPath((Join-Path $GameDir 'CasualtiesUnknown.exe'))
function Assert-GameIdle {
    $games = @(Get-CimInstance Win32_Process -Filter "Name='CasualtiesUnknown.exe'")
    if (-not $games.Count) { return }
    if ($Sandboxed) {
        # A boxed game can report the physical executable path. Ask Sandboxie about this box only.
        $service = Get-CimInstance Win32_Service -Filter "Name='SbieSvc'"
        if ($service.State -ne 'Running' -or $service.PathName -notmatch '^"?([^"\r\n]+?\\SbieSvc\.exe)"?(?:\s|$)') {
            throw 'Cannot verify the target sandbox while a game is running.'
        }
        $start = Get-CuoRequiredFile (Split-Path -Parent $Matches[1]) 'Start.exe'
        $info = [Diagnostics.ProcessStartInfo]::new($start, "/box:$($shadow.Box) /listpids")
        $info.UseShellExecute = $false
        $info.CreateNoWindow = $true
        $info.RedirectStandardOutput = $true
        $query = [Diagnostics.Process]::Start($info)
        try {
            $output = $query.StandardOutput.ReadToEndAsync()
            if (-not $query.WaitForExit(10000) -or -not $output.Wait(1000)) { throw 'Sandboxie process query timed out.' }
            $ids = $output.Result.Trim() -split '\r?\n'
            if ($query.ExitCode -ne 0 -or ($ids -notmatch '^\s*\d+\s*$').Count) {
                throw 'Sandboxie did not return a valid process list.'
            }
        } finally { $query.Dispose() }
        $games = @($games | Where-Object { [int]$_.ProcessId -in [int[]]$ids })
    } else {
        $games = @($games | Where-Object { -not $_.ExecutablePath -or [IO.Path]::GetFullPath($_.ExecutablePath) -eq $targetExe })
    }
    if ($games.Count) { throw "Target install is in use or its owner is unknown (PID $($games.ProcessId -join ', '))." }
}
Assert-GameIdle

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
$pluginsRoot = Split-Path -Parent $targetDir
$owners = Get-CuoPluginOwners
$locked = Get-CuoInstalledFiles $pluginsRoot $owners |
    Where-Object { $_.Extension -in '.dll', '.pdb' -and (Test-FileLocked $_.FullName) }
if ($locked) {
    Write-Error "Plugin files are locked: $($locked.Name -join ', '). The game (or a leftover instance) is holding them. Close it before deploying."
    exit 1
}

# The desktop display watcher holds AcceptanceHost open while another client is in use.
# Build only the selected plugins and their project references, not the running tools.
$mods = @(Get-CuoSelectedMods $Edition)
$projects = @('Plugin')
if ($Acceptance) { $projects += 'Acceptance' }
if (-not $Packed) { $projects += $mods.Project }
$targets = ($projects | ForEach-Object { (Get-CuoProjectName $_).Replace('.', '_') }) -join ','
Write-Host "Building $Configuration $($projects -join ', ')..."
dotnet build (Join-Path $RepoRoot 'CasualtiesUnknownOnline.slnx') "-target:$targets" -c $Configuration --verbosity quiet -nodeReuse:false -p:UseSharedCompilation=false
if ($LASTEXITCODE -ne 0) {
    Write-Error "Build failed."
    exit $LASTEXITCODE
}

# Resolve the whole deployment before writing to the game. A missing satellite
# assembly must not leave a mod built against an older Abstractions contract.
if ($Packed) {
    $managed = Get-CuoManagedNames (Get-CuoPluginFiles -Configuration $Configuration)
    $out = Get-CuoProjectOutput 'Plugin' $Configuration
    $packOut = Join-Path $out 'packed'
    & (Join-Path $PSScriptRoot 'package-single-file.ps1') -GameDir $GameDir -PluginOut $out -OutputDir $packOut
    if ($LASTEXITCODE -ne 0) { throw 'Packing failed.' }
    $pluginFiles = @{
        'CasualtiesUnknownOnline.dll' = Get-CuoRequiredFile $packOut 'CasualtiesUnknownOnline.dll'
        'steam_api64.dll' = Get-CuoRequiredFile (Join-Path $RepoRoot 'references') 'steam_api64.dll'
    }
} else {
    $pluginFiles = Get-CuoInstallFiles $Configuration $mods -Acceptance:$Acceptance
    $managed = Get-CuoManagedNames $pluginFiles
}

Assert-GameIdle
New-Item -ItemType Directory -Force -Path $targetDir | Out-Null
foreach ($name in ($pluginFiles.Keys | Sort-Object)) {
    try {
        $destination = Join-Path $pluginsRoot (Get-CuoPluginPath $owners $name)
        $null = New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force
        Copy-Item -LiteralPath $pluginFiles[$name] -Destination $destination -Force
    } catch {
        Write-Error "Failed to deploy $name. Check for locked DLLs or a running game: $_"
        exit 1
    }
    Write-Host "  deployed $name"
}

# Also remove the batch-only channel when returning to the standard install.
$stale = Get-CuoInstalledFiles $pluginsRoot $owners | Where-Object {
    $_.Name -in $managed -and (-not $pluginFiles.ContainsKey($_.Name) -or
        $_.FullName -ne [IO.Path]::GetFullPath((Join-Path $pluginsRoot (Get-CuoPluginPath $owners $_.Name))))
}
foreach ($file in $stale) {
    if ($Sandboxed -and -not $owners.ContainsKey($file.Name) -and $file.BaseName -ne 'CasualtiesUnknownOnline.Acceptance') {
        Write-Host "  preserved additional sandbox file $($file.Name)"
    } else {
        Remove-Item -LiteralPath $file.FullName -Force
        Write-Host "  removed stale $($file.Name)"
    }
}

if ($Packed) {
    Write-Host "Deployed CUO (packed) to $targetDir"
    exit 0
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
