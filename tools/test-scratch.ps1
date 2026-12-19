#Requires -Version 7.0

<#
.SYNOPSIS
Checks tool scratch cleanup with a local archive and throwaway install. No game or network required.
#>
[CmdletBinding()]
param([Alias('h')][switch]$Help, [ValidateSet('--help')][string]$Argument)

$ErrorActionPreference = 'Stop'
if ($Help -or $Argument) { Get-Help $PSCommandPath -Full; return }
. (Join-Path $PSScriptRoot 'scratch.ps1')
$installer = Join-Path $PSScriptRoot 'install-bepinex.ps1'

Invoke-CuoScratch 'scratch-test' {
    param($root)
    $before = $env:TMP, $env:TEMP, $env:TMPDIR
    try {
        $env:TMP = $env:TEMP = $env:TMPDIR = $root
        $existing = New-Item -ItemType Directory -Path (Join-Path $root 'bepinex-5.4.23.4')
        $marker = New-Item -ItemType File -Path (Join-Path $existing.FullName 'keep.txt') -Value 'keep'
        $install = New-Item -ItemType Directory -Path (Join-Path $root 'game')
        $null = New-Item -ItemType File -Path (Join-Path $install.FullName 'CasualtiesUnknown.exe')
        $source = Join-Path $root 'layer'
        $null = New-Item -ItemType Directory -Path (Join-Path $source 'BepInEx/core')
        $files = 'winhttp.dll', 'doorstop_config.ini', 'BepInEx/core/BepInEx.dll',
            'BepInEx/core/BepInEx.Preloader.dll', 'BepInEx/core/0Harmony.dll'
        foreach ($file in $files) {
            $null = New-Item -ItemType File -Path (Join-Path $source $file) -Value $file
        }

        $requests = [Collections.Generic.List[string]]::new()
        function Invoke-WebRequest([string]$Uri, [string]$OutFile, [switch]$UseBasicParsing) {
            $requests.Add((Split-Path -Parent $OutFile))
            if ($requests.Count -eq 1) { throw 'simulated download failure' }
            [IO.Compression.ZipFile]::CreateFromDirectory($source, $OutFile)
        }

        try {
            $null = & $installer -GameDir $install.FullName -Download
            throw 'Expected the first request to fail.'
        } catch {
            if ($_.Exception.Message -ne 'simulated download failure') { throw }
        }
        $null = & $installer -GameDir $install.FullName -Download
        if ($requests.Count -ne 2 -or $requests[0] -eq $requests[1]) { throw 'Shared download directory.' }
        foreach ($dir in $requests) {
            if ((Split-Path -Parent $dir) -ne $root -or (Test-Path -LiteralPath $dir)) { throw "Unexpected scratch path: $dir" }
        }
        foreach ($file in $files) {
            if ([IO.File]::ReadAllText((Join-Path $install.FullName $file)) -ne $file) { throw "Bad copy: $file" }
        }
        if ([IO.File]::ReadAllText($marker.FullName) -ne 'keep') { throw 'Existing directory was changed.' }
    } finally {
        $env:TMP, $env:TEMP, $env:TMPDIR = $before
    }
}
Write-Output 'PASS: isolated workspaces, cleanup on failure and success, original files preserved.'
