#Requires -Version 7.0

<#
.SYNOPSIS
Checks the selected build's development, acceptance and player manifests without installing anything.
.EXAMPLE
./tools/test-plugin-files.ps1 -Configuration Release
#>
[CmdletBinding()]
param(
    [Alias('h')][switch]$Help, [ValidateSet('--help')][string]$Argument,
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Debug'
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
    foreach ($name in $Files.Keys -like 'CasualtiesUnknownOnline*.dll') {
        Assert-SymbolPair $Files[$name] $Files[[IO.Path]::ChangeExtension($name, '.pdb')]
    }
}

$core = Get-CuoPluginFiles -Configuration $Configuration
$base = @($core.Keys -like '*.dll') + 'LICENSE.txt'
$mods = Get-CuoBundledMods
foreach ($edition in 'Standard', 'Pinyin') {
    $player = Get-CuoPlayerPackage $Configuration $edition 'Plugins' ''
    $development = Get-CuoSelectedMods $edition
    $expected = $base + @($mods | Where-Object { $_.Release -and ($_.Deploy -or $edition -eq 'Pinyin') } |
        ForEach-Object { $_.Assemblies; if ($_.PSObject.Properties['Dependencies']) { $_.Dependencies } })
    $expected += @($expected -like 'CasualtiesUnknownOnline*.dll' | ForEach-Object { [IO.Path]::ChangeExtension($_, '.pdb') })
    Assert-Manifest $player.Plugins $expected
    foreach ($name in $expected) {
        if ($player.Sources["BepInEx/plugins/CasualtiesUnknownOnline/$name"] -ne $player.Plugins[$name]) {
            throw "Unexpected plugin layout: $name"
        }
    }
    $expected += 'CasualtiesUnknownOnline.ModExample.dll', 'CasualtiesUnknownOnline.ModExample.pdb'
    Assert-Manifest (Get-CuoInstallFiles $Configuration $development) $expected
    $expected += 'CasualtiesUnknownOnline.Acceptance.dll', 'CasualtiesUnknownOnline.Acceptance.pdb'
    Assert-Manifest (Get-CuoInstallFiles $Configuration $development -Acceptance) $expected
    Write-Output "PASS: $Configuration $edition player, developer and acceptance files and symbols"
}

try {
    Assert-SymbolPair $core['CasualtiesUnknownOnline.dll'] $core['CasualtiesUnknownOnline.Runtime.pdb']
    throw 'Unrelated symbols were accepted.'
} catch {
    if ($_.Exception.Message -notlike 'Mismatched symbols:*') { throw }
}
