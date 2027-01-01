#Requires -Version 5.1

<#
.SYNOPSIS
Build verified, game-root CUO ZIPs without deploying or publishing them.
.PARAMETER BepInExDir
The folder containing winhttp.dll and BepInEx/core. Only pinned loader files are read.
.PARAMETER Layout
Full includes the loader and Steam app ID. Plugins requires both to be installed already.
.PARAMETER Edition
All builds the base and three separate add-ons. Standard builds the base only.
Pinyin, CasualtiesCraft and SkinSync each produce only the named add-on.
Complete combines the base, all add-ons and the loader in one Full ZIP.
.PARAMETER OutputDir
Destination directory. Existing ZIP files are never replaced.
.PARAMETER Version
Optional filename label. The installed version always comes from the actual assembly.
.EXAMPLE
./tools/package-release.ps1 -BepInExDir '<game-dir>' -OutputDir './artifacts/playtest'
.EXAMPLE
./tools/package-release.ps1 -BepInExDir '<game-dir>' -Edition Complete -OutputDir './artifacts/bundle'
.EXAMPLE
./tools/package-release.ps1 -Layout Plugins -Edition Standard -OutputDir './artifacts/update'
#>
param(
    [string]$BepInExDir = $env:CUO_GAME_DIR,
    [ValidateSet('Full', 'Plugins')][string]$Layout = 'Full',
    [ValidateSet('All', 'Standard', 'Pinyin', 'CasualtiesCraft', 'SkinSync', 'Complete')][string]$Edition = 'All',
    [string]$OutputDir,
    [string]$Version
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'player-package.ps1')
$repo = Split-Path -Parent $PSScriptRoot
if (-not $OutputDir) { $OutputDir = Join-Path $repo 'artifacts/release' }
$OutputDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir)
if (-not $Version) { $Version = git -C $repo rev-parse --short HEAD }
if (-not $Version -or $Version.IndexOfAny([IO.Path]::GetInvalidFileNameChars()) -ge 0) {
    throw 'The version label must be valid as part of a file name.'
}
if ($Edition -eq 'Complete' -and $Layout -ne 'Full') { throw 'Complete requires -Layout Full.' }
if ($Edition -eq 'Complete' -and -not $BepInExDir) { throw 'Complete requires -BepInExDir <game-dir>.' }
if ($Layout -eq 'Full' -and $Edition -in 'All','Standard' -and -not $BepInExDir) {
    throw 'Specify -BepInExDir <game-dir> or use -Layout Plugins.'
}
$Layout = if ($Layout -eq 'Full') { 'Full' } else { 'Plugins' }
$editions = 'Standard', 'Pinyin', 'CasualtiesCraft', 'SkinSync', 'Complete' | Where-Object {
    $_ -eq $Edition -or ($Edition -eq 'All' -and $_ -ne 'Complete')
}
$destinations = [ordered]@{}
foreach ($variant in $editions) {
    $part = switch ($variant) {
        'Standard' { "Base-$Layout" }
        'Complete' { 'Complete' }
        default { "Addon-$variant" }
    }
    $zip = Join-Path $OutputDir "CUO-$Version-$part.zip"
    if (Test-Path -LiteralPath $zip) { throw "An archive already exists at $zip. Choose a new label or output directory." }
    $destinations.Add($variant, $zip)
}

Write-Host 'Building the solution (Release)...'
dotnet build (Join-Path $repo 'CasualtiesUnknownOnline.slnx') --configuration Release --verbosity quiet
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
$null = New-Item -ItemType Directory -Force -Path $OutputDir
foreach ($variant in $editions) {
    $package = Get-CuoPlayerPackage 'Release' $variant $Layout $BepInExDir
    $zip = $destinations[$variant]
    $temporaryZip = "$zip.$([guid]::NewGuid().ToString('N')).partial"
    $archive = [IO.Compression.ZipFile]::Open($temporaryZip, [IO.Compression.ZipArchiveMode]::Create)
    try {
        try {
            foreach ($name in ($package.Sources.Keys | Sort-Object)) {
                $null = [IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                    $archive, $package.Sources[$name], $name, [IO.Compression.CompressionLevel]::Optimal)
            }
            foreach ($name in ($package.Text.Keys | Sort-Object)) {
                $stream = $archive.CreateEntry($name).Open()
                try {
                    $bytes = [Text.Encoding]::UTF8.GetBytes($package.Text[$name])
                    $stream.Write($bytes, 0, $bytes.Length)
                } finally { $stream.Dispose() }
            }
        } finally { $archive.Dispose() }
        $check = [IO.Compression.ZipFile]::OpenRead($temporaryZip)
        try { Assert-CuoPlayerZip $check $package } finally { $check.Dispose() }
        [IO.File]::Move($temporaryZip, $zip)
    } finally {
        if ([IO.File]::Exists($temporaryZip)) { [IO.File]::Delete($temporaryZip) }
    }
    Write-Host "Verified $zip ($((Get-Item -LiteralPath $zip).Length) bytes)"
    Write-Host "  SHA-256: $((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash)"
}
