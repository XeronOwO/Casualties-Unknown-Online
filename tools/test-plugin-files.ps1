#Requires -Version 7.0

<#
.SYNOPSIS
Checks the selected build's development, acceptance and player manifests without installing anything.
.PARAMETER BepInExDir
Read the pinned loader files here to exercise ZIP updates in temporary installs (Release only).
.EXAMPLE
./tools/test-plugin-files.ps1 -Configuration Release
#>
[CmdletBinding()]
param(
    [Alias('h')][switch]$Help, [ValidateSet('--help')][string]$Argument,
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug',
    [string]$BepInExDir
)

$ErrorActionPreference = 'Stop'
if ($Help -or $Argument) { Get-Help $PSCommandPath -Full; return }
. (Join-Path $PSScriptRoot 'player-package.ps1')

function Assert-SymbolPair([string]$Dll, [string]$Pdb) {
    $pe = [Reflection.PortableExecutable.PEReader]::new([IO.File]::OpenRead($Dll))
    try {
        $entries = @($pe.ReadDebugDirectory() | Where-Object Type -eq CodeView)
        $symbols = [Reflection.Metadata.MetadataReaderProvider]::FromPortablePdbStream([IO.File]::OpenRead($Pdb))
        try {
            $reader = $symbols.GetMetadataReader()
            $id = [Reflection.Metadata.BlobContentId]::new($reader.DebugMetadataHeader.Id)
            if ($entries.Count -ne 1 -or $reader.Documents.Count -eq 0 -or $entries[0].Stamp -ne $id.Stamp -or
                $pe.ReadCodeViewDebugDirectoryData($entries[0]).Guid -ne $id.Guid) {
                throw "Mismatched symbols: $Dll and $Pdb"
            }
        } finally { $symbols.Dispose() }
    } finally { $pe.Dispose() }
}

function Assert-Manifest([hashtable]$Files, [string[]]$Expected) {
    $difference = Compare-Object @($Files.Keys) $Expected
    if ($difference) { throw "Unexpected file set: $($difference.InputObject -join ', ')" }
    foreach ($pdb in $Expected -like '*.pdb') {
        $dll = [IO.Path]::ChangeExtension($pdb, '.dll')
        if ([Reflection.AssemblyName]::GetAssemblyName($Files[$dll]).Name -cne [IO.Path]::GetFileNameWithoutExtension($dll)) {
            throw "Assembly identity does not match $dll"
        }
        Assert-SymbolPair $Files[$dll] $Files[$pdb]
    }
}

$core = Get-CuoPluginFiles -Configuration $Configuration
$base = @($core.Keys -like '*.dll') + 'LICENSE.txt' + 'Concentus.LICENSE.txt'
$base += 'CasualtiesUnknownOnline.BulkTransfer.Core.dll'
$base += @($base -like 'CasualtiesUnknownOnline*.dll' | ForEach-Object { [IO.Path]::ChangeExtension($_, '.pdb') })
foreach ($project in 'MusicShare', 'MusicShare.Core', 'RecursiveCrafting', 'RecursiveCrafting.Core') {
    $base += "$project.dll", "$project.pdb"
}
$expectedParts = @{
    Standard = $base
    Pinyin = @('PinyinSearch.dll', 'PinyinSearch.pdb',
        'PinyinSearch.Core.dll', 'PinyinSearch.Core.pdb')
    SkinSync = @('SkinSync.dll','SkinSync.pdb','SkinSync.LICENSE')
    CasualtiesCraft = @('CasualtiesCraft.dll', 'CasualtiesCraft.pdb', 'CasualtiesCraft.LICENSE')
}
$paths = @{}
foreach ($edition in 'Standard', 'Pinyin', 'CasualtiesCraft', 'SkinSync') {
    $player = Get-CuoPlayerPackage $Configuration $edition 'Plugins' ''
    $expected = $expectedParts[$edition]
    Assert-Manifest $player.Plugins $expected
    foreach ($path in @($player.Sources.Keys) + @($player.Text.Keys)) {
        if ($paths.ContainsKey($path)) { throw "Package collision between $($paths[$path]) and $edition at $path" }
        if ($path -match '(^|/)config/|\.cfg$|(^|/)saves/') { throw "Player-owned path: $path" }
        $paths[$path] = $edition
    }
    foreach ($name in $expected) {
        $folder = switch -Regex ($name) {
            '^CasualtiesCraft\.' { 'CasualtiesCraft' }
            '^SkinSync\.' { 'SkinSync' }
            '^PinyinSearch\.' { 'PinyinSearch' }
            '^RecursiveCrafting\.' { 'RecursiveCrafting' }
            '^MusicShare\.' { 'MusicShare' }
            default { 'CasualtiesUnknownOnline' }
        }
        if ($player.Sources["BepInEx/plugins/$folder/$name"] -ne $player.Plugins[$name]) {
            throw "Unexpected plugin layout: $name"
        }
    }
    if ($edition -ne 'Standard') {
        $addon = Get-CuoPlayerPackage $Configuration $edition 'Full' ''
        Assert-Manifest $addon.Plugins $expected
        if ($addon.Sources.Count -ne $expected.Count) { throw "Unexpected files in $edition add-on." }
    }
    Write-Output "PASS: $Configuration $edition player files and symbols"
}
foreach ($edition in 'Standard', 'Pinyin', 'CasualtiesCraft', 'SkinSync', 'All') {
    $development = @(Get-CuoSelectedMods $edition)
    $expected = $base + 'CasualtiesUnknownOnline.ModExample.dll' + 'CasualtiesUnknownOnline.ModExample.pdb'
    if ($edition -in 'Pinyin', 'All') { $expected += $expectedParts.Pinyin }
    if ($edition -in 'SkinSync', 'All') { $expected += $expectedParts.SkinSync }
    if ($edition -in 'CasualtiesCraft', 'All') { $expected += $expectedParts.CasualtiesCraft }
    Assert-Manifest (Get-CuoInstallFiles $Configuration $development) $expected
    $expected += 'CasualtiesUnknownOnline.Acceptance.dll', 'CasualtiesUnknownOnline.Acceptance.pdb'
    Assert-Manifest (Get-CuoInstallFiles $Configuration $development -Acceptance) $expected
    Write-Output "PASS: $Configuration $edition developer and acceptance files and symbols"
}

try {
    Assert-SymbolPair $core['CasualtiesUnknownOnline.dll'] $core['CasualtiesUnknownOnline.Runtime.pdb']
    throw 'Unrelated symbols were accepted.'
} catch {
    if ($_.Exception.Message -notlike 'Mismatched symbols:*') { throw }
}

if ($BepInExDir) {
    if ($Configuration -ne 'Release') { throw 'ZIP tests require -Configuration Release.' }
    . (Join-Path $PSScriptRoot 'scratch.ps1')
    Invoke-CuoScratch 'package-update' {
        param($dir)
        $bundle = Join-Path $dir 'bundle'
        & "$PSScriptRoot/package-release.ps1" -Edition Complete -BepInExDir $BepInExDir -OutputDir $bundle -Version test
        $complete = Get-CuoRequiredFile $bundle 'CUO-test-Complete.zip'
        if (@(Get-ChildItem -LiteralPath $bundle).Count -ne 1) { throw 'Expected exactly one complete ZIP.' }
        $target = Join-Path $dir 'complete'
        $managed = New-Item -ItemType Directory -Path "$target/CasualtiesUnknown_Data/Managed" -Force
        Copy-Item -LiteralPath "$PSScriptRoot/../references/Assembly-CSharp.dll" -Destination $managed.FullName
        [IO.Compression.ZipFile]::ExtractToDirectory($complete, $target)
        & "$PSScriptRoot/verify-deploy.ps1" -GameDir $target -ReleaseZip $complete 6>$null
        $pluginDir = Join-Path $target 'BepInEx/plugins'
        $expected = $expectedParts.Standard + $expectedParts.Pinyin + $expectedParts.CasualtiesCraft + $expectedParts.SkinSync
        $files = @{}
        foreach ($file in Get-ChildItem -LiteralPath $pluginDir -File -Recurse) { $files.Add($file.Name, $file.FullName) }
        Assert-Manifest $files $expected
        $duplicate = Join-Path $pluginDir 'PinyinSearch/CasualtiesUnknownOnline.PinyinSearch.dll'
        Copy-Item -LiteralPath $files['PinyinSearch.dll'] -Destination $duplicate
        try {
            & "$PSScriptRoot/verify-deploy.ps1" -GameDir $target -ReleaseZip $complete 6>$null
            throw 'A stale DLL beside a renamed mod was accepted.'
        } catch {
            if ($_.Exception.Message -notlike 'Unexpected mod file:*CasualtiesUnknownOnline.PinyinSearch.dll') { throw }
        } finally {
            Remove-Item -LiteralPath $duplicate
        }
        $old = Join-Path $pluginDir 'CasualtiesUnknownOnline/SkinSync.dll'
        Copy-Item -LiteralPath $files['SkinSync.dll'] -Destination $old
        try {
            & "$PSScriptRoot/verify-deploy.ps1" -GameDir $target -ReleaseZip $complete 6>$null
            throw 'A duplicate in the core folder was accepted.'
        } catch {
            if ($_.Exception.Message -notlike 'Unexpected mod file:*SkinSync.dll') { throw }
        } finally {
            Remove-Item -LiteralPath $old
        }
        foreach ($path in 'BepInEx/config', 'BepInEx/logs', 'CUO-CasualtiesCraft-install.txt', 'CUO-Pinyin-install.txt', 'CUO-SkinSync-install.txt') {
            if (Test-Path -LiteralPath (Join-Path $target $path)) { throw "Unexpected path in complete ZIP: $path" }
        }
        foreach ($path in 'winhttp.dll', 'steam_appid.txt', 'CUO-install.txt', 'CUO-install.zh-CN.txt') {
            $null = Get-CuoRequiredFile $target $path
        }
        Write-Output 'PASS: one complete ZIP with loader, base, all add-ons, symbols and bilingual instructions'
        & "$PSScriptRoot/package-release.ps1" -BepInExDir $BepInExDir -OutputDir $dir -Version test
        $baseZip = Join-Path $dir 'CUO-test-Base-Full.zip'
        if (@(Get-ChildItem -LiteralPath $dir -File).Count -ne 4) { throw 'Expected four separate ZIPs by default.' }
        try {
            & "$PSScriptRoot/verify-deploy.ps1" -GameDir $target -ReleaseZip @($complete, $baseZip) 6>$null
            throw 'Overlapping packages were accepted.'
        } catch {
            if ($_.Exception.Message -ne 'Duplicate package: Standard') { throw }
        }
        foreach ($first in 'Pinyin', 'CasualtiesCraft') {
            $other = if ($first -eq 'Pinyin') { 'CasualtiesCraft' } else { 'Pinyin' }
            $target = Join-Path $dir $first
            $managed = New-Item -ItemType Directory -Path "$target/CasualtiesUnknown_Data/Managed" -Force
            Copy-Item -LiteralPath "$PSScriptRoot/../references/Assembly-CSharp.dll" -Destination $managed.FullName
            $null = New-Item -ItemType Directory -Path "$target/BepInEx/config" -Force
            $settings = Join-Path $target 'BepInEx/config/startup.cfg'
            [IO.File]::WriteAllText($settings, 'preserve')
            $one = Join-Path $dir "CUO-test-Addon-$first.zip"
            $two = Join-Path $dir "CUO-test-Addon-$other.zip"
            $installed = @()
            foreach ($zip in $baseZip, $one, $two, (Join-Path $dir "CUO-test-Addon-SkinSync.zip"), $baseZip, $one) {
                [IO.Compression.ZipFile]::ExtractToDirectory($zip, $target, $true)
                if ($zip -notin $installed) { $installed += $zip }
                & "$PSScriptRoot/verify-deploy.ps1" -GameDir $target -ReleaseZip $installed 6>$null
                if ([IO.File]::ReadAllText($settings) -ne 'preserve') { throw 'Configuration overwritten.' }
            }
            [IO.Compression.ZipFile]::ExtractToDirectory($complete, $target, $true)
            & "$PSScriptRoot/verify-deploy.ps1" -GameDir $target -ReleaseZip $complete 6>$null
            if ([IO.File]::ReadAllText($settings) -ne 'preserve') { throw 'Complete update overwrote configuration.' }
            $dll = Join-Path $target 'BepInEx/plugins/CasualtiesCraft/CasualtiesCraft.dll'
            [IO.File]::WriteAllText($dll, 'corrupt')
            try {
                & "$PSScriptRoot/verify-deploy.ps1" -GameDir $target -ReleaseZip $baseZip 6>$null
                throw 'Corrupt add-on accepted during base verification.'
            } catch {
                if ($_.Exception.Message -notlike 'Content does not match *CasualtiesCraft.dll') { throw }
            }
            Remove-Item -LiteralPath $dll
            foreach ($packages in $installed, @($complete)) {
                try {
                    & "$PSScriptRoot/verify-deploy.ps1" -GameDir $target -ReleaseZip $packages 6>$null
                    throw 'Missing add-on accepted.'
                } catch {
                    if ($_.Exception.Message -notlike 'Missing required file: *CasualtiesCraft.dll') { throw }
                }
            }
            Write-Output "PASS: base, $first, $other, base update, $first update, complete update, damaged and missing add-on detection"
        }
    }
}
