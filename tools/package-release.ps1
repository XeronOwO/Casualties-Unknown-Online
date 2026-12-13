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

. (Join-Path $PSScriptRoot 'plugin-files.ps1')
$pluginFiles = Get-CuoPluginFiles -Configuration $Configuration

# The same manifest supplies the private assemblies for developer deployment.
$mods = if ($WithMods) { & (Join-Path $PSScriptRoot 'bundled-mods.ps1') | Where-Object { $_.Release } }
foreach ($mod in $mods) {
    $pluginFiles += Get-CuoModFiles $mod $Configuration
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
)
if ($WithMods) {
    $note += '', 'Each bundled mod is optional. Move its listed files out of the plugins folder to disable it.'
    foreach ($mod in $mods) { $note += "  $($mod.Folder) ($($mod.Assemblies -join ', '))" }
}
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
        $entryCount = $archive.Entries.Count
        if ($entryCount -ne ($pluginFiles.Count + 1) -or -not $archive.GetEntry('install.txt')) {
            throw 'Archive contents differ from the plugin manifest and install note.'
        }
        foreach ($name in $pluginFiles.Keys) {
            $entry = $archive.GetEntry("CasualtiesUnknownOnline/$name")
            if (-not $entry) { throw "The archive is missing: $name" }
            Assert-CuoStreamHash $entry.Open() $pluginFiles[$name]
        }
    } finally {
        $archive.Dispose()
    }

    [IO.File]::Move($temporaryZip, $zip)
} finally {
    if ([IO.File]::Exists($temporaryZip)) { [IO.File]::Delete($temporaryZip) }
}

$size = (Get-Item -LiteralPath $zip).Length
Write-Host "Packaged $($pluginFiles.Count) file(s) + the install note"
Write-Host "  artifact: $zip"
Write-Host "  size: $size bytes, $entryCount archive entries"
