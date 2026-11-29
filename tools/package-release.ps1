#Requires -Version 5.1
<#
.SYNOPSIS
    Builds the player-installable CUO release zip.

.DESCRIPTION
    Builds the solution in Release and writes the plugin files and an install note to one ZIP under
    artifacts/release/. It verifies the contents before publishing the archive. Use a new version label
    or output directory for another build of an existing archive.

    This is the shipping surface, not the deploy path: deploy.ps1 still writes into a game directory so a
    release can be tested before it is packaged.

.PARAMETER Configuration
    Build configuration. Defaults to Release.

.PARAMETER OutputDir
    Where the artifact goes. Defaults to <repo>\artifacts\release.

.PARAMETER Version
    The version label used in the file name. Defaults to the current commit's short sha.
#>
param(
    [string] $Configuration = 'Release',
    [string] $OutputDir,
    [string] $Version,
    [switch] $WithMods = $true
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
if (-not $OutputDir) { $OutputDir = Join-Path $repo 'artifacts\release' }
$OutputDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir)
if (-not $Version) {
    $Version = (git -C $repo rev-parse --short HEAD 2>$null)
    if (-not $Version) { $Version = 'dev' }
}
if ($Version.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) {
    throw 'The version label must be valid as part of a file name.'
}
$zip = Join-Path $OutputDir ("casualties-unknown-online-$Version.zip")
if (Test-Path -LiteralPath $zip) {
    throw "An archive already exists at $zip. Choose another version label or output directory."
}

Write-Host "Building the solution ($Configuration)..."
dotnet build (Join-Path $repo 'CasualtiesUnknownOnline.slnx') --configuration $Configuration --verbosity quiet
if ($LASTEXITCODE -ne 0) {
    Write-Error 'Build failed.'
    exit $LASTEXITCODE
}

$pluginOut = Join-Path $repo "src\CasualtiesUnknownOnline.Plugin\bin\$Configuration\net48"
if (-not (Test-Path -LiteralPath $pluginOut)) {
    Write-Error "No plugin build output at $pluginOut."
    exit 1
}

# Assemblies owned by the game's own BepInEx install; the install supplies them and a copy here would be a
# second version of the same assembly.
$bepinexOwned = @(
    'BepInEx.dll', 'BepInEx.Harmony.dll',
    'Mono.Cecil.dll', '0Harmony.dll',
    'MonoMod.RuntimeDetour.dll', 'MonoMod.Utils.dll'
)

$pluginFiles = @{}
foreach ($dll in Get-ChildItem -LiteralPath $pluginOut -Filter '*.dll' | Where-Object { $bepinexOwned -notcontains $_.Name }) {
    $pluginFiles[$dll.Name] = $dll.FullName
}
if ($pluginFiles.Count -eq 0) {
    Write-Error 'No plugin assemblies to package.'
    exit 1
}

# The bundled mod plugins: their own assembly and any ".Core" assembly they load from disk. Their shared
# dependencies (Abstractions, Microsoft.Extensions.*, System.*) are already in the core set above, so a mod
# DLL that duplicates one is skipped by name - one copy of an assembly per folder.
$mods = @('RecursiveCrafting', 'PinyinSearch', 'Music')
foreach ($mod in $mods) {
    if (-not $WithMods) { break }
    $modOut = Join-Path $repo "src\CasualtiesUnknownOnline.$mod\bin\$Configuration\net48"
    if (-not (Test-Path -LiteralPath $modOut)) {
        Write-Host "  $mod has no $Configuration output; left out of the package"
        continue
    }
    foreach ($name in @("CasualtiesUnknownOnline.$mod.dll", "CasualtiesUnknownOnline.$mod.Core.dll")) {
        $source = Join-Path $modOut $name
        if (-not (Test-Path -LiteralPath $source)) { continue }
        if (!$pluginFiles.ContainsKey($name)) { $pluginFiles[$name] = $source }
    }
}

$steamFiles = @('Steamworks.NET.dll', 'steam_api64.dll')
foreach ($name in $steamFiles) {
    $source = Join-Path $repo "references\$name"
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        Write-Error "Missing the Steam runtime file: $source"
        exit 1
    }
    $pluginFiles[$name] = $source
}

$note = @(
    'Casualties Unknown: Online'
    ''
    'Install:'
    '  1. Install BepInEx 5.4.23.4 (x64) into the game folder - winhttp.dll, doorstop_config.ini and the BepInEx folder must sit next to CasualtiesUnknown.exe.'
    '  2. Copy the CasualtiesUnknownOnline folder into <game>\BepInEx\plugins\'
    '  3. Create a text file named steam_appid.txt next to CasualtiesUnknown.exe containing 4576490 (the game needs it for Steam to initialise).'
    '  4. Start the game; the CUO button appears at the top right of the main menu.'
    ''
    'Keep Steamworks.NET.dll and steam_api64.dll beside the CUO assembly. They supply the managed and native Steam runtime.'
    ''
    'The folder also carries the bundled mod plugins (RecursiveCrafting, PinyinSearch and Music). Each one is optional:'
    'delete its assembly (and its .Core assembly when present) to run without it.'
)
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$null = New-Item -ItemType Directory -Force -Path $OutputDir
$temporaryZip = "$zip.$([guid]::NewGuid().ToString('N')).partial"
$stream = [IO.File]::Open($temporaryZip, [IO.FileMode]::CreateNew)
try {
    try {
        $archive = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create, $true)
        try {
            foreach ($name in ($pluginFiles.Keys | Sort-Object)) {
                $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                    $archive, $pluginFiles[$name], "CasualtiesUnknownOnline/$name", [IO.Compression.CompressionLevel]::Optimal)
            }
            $writer = [IO.StreamWriter]::new($archive.CreateEntry('install.txt').Open())
            try {
                foreach ($line in $note) { $writer.WriteLine($line) }
            } finally {
                $writer.Dispose()
            }
        } finally {
            $archive.Dispose()
        }
    } finally {
        $stream.Dispose()
    }

    $archive = [IO.Compression.ZipFile]::OpenRead($temporaryZip)
    try {
        $entries = @($archive.Entries | ForEach-Object { $_.FullName })
    } finally {
        $archive.Dispose()
    }
    $required = @('CasualtiesUnknownOnline/CasualtiesUnknownOnline.dll', 'install.txt') + @(
        $steamFiles | ForEach-Object { "CasualtiesUnknownOnline/$_" }
    )
    $missing = $required | Where-Object { $entries -notcontains $_ }
    if ($missing) { throw "The archive is missing: $($missing -join ', ')" }
    $leaked = $entries | Where-Object { $bepinexOwned -contains (Split-Path -Leaf $_) }
    if ($leaked) { throw "The archive carries BepInEx-owned assemblies: $($leaked -join ', ')" }

    [IO.File]::Move($temporaryZip, $zip)
} finally {
    if ([IO.File]::Exists($temporaryZip)) { [IO.File]::Delete($temporaryZip) }
}

$size = (Get-Item -LiteralPath $zip).Length
Write-Host "Packaged $($pluginFiles.Count) file(s) + the install note"
Write-Host "  artifact: $zip"
Write-Host "  size: $size bytes, $($entries.Count) archive entries"
