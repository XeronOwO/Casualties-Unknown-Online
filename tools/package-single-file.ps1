#Requires -Version 5.1

<#
.SYNOPSIS
    Packs the CUO core into ONE managed plugin assembly for the single-file package
    (docs/backlog/done/single-file-plugin-package.md).

.DESCRIPTION
    Copies the built plugin DLL and adds each managed dependency in its deployment manifest as an embedded
    `Packed.<name>.dll` manifest resource with its CUO PDB alongside it. The rewritten entry assembly has
    its own embedded portable PDB. `PackedAssemblyResolver` serves the dependencies at runtime. The plugin DLL keeps
    its identity (name, version, plugin guid) so BepInEx loads it exactly as the normal deployment does.

    Two files stay loose on purpose and the design records why: `steam_api64.dll` is NATIVE (it cannot live in a
    managed assembly; Steamworks.NET DllImports it from disk) and BepInEx's own assemblies belong to the install.

    `deploy.ps1 -Packed` installs this artifact. Standalone mods remain outside it.

.PARAMETER GameDir
    The game directory (its BepInEx core supplies Mono.Cecil and defines the BepInEx-owned names).

.PARAMETER OutputDir
    Where the packed assembly is written. Defaults to a `packed` folder beside the build output.

.PARAMETER PluginOut
    The plugin build output directory. Defaults to the plugin project's Debug netstandard2.1 output.
#>
param(
	[Parameter(Mandatory = $true)][string]$GameDir,
	[string]$OutputDir,
	[string]$PluginOut
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'plugin-files.ps1')
if (-not $PluginOut) {
	$PluginOut = Get-CuoProjectOutput 'Plugin'
}
$PluginOut = (Get-Item -LiteralPath $PluginOut).FullName
if (-not $OutputDir) {
	$OutputDir = Join-Path $PluginOut 'packed'
}
$OutputDir = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputDir)
$embedded = Get-CuoPluginFiles -PluginOut $PluginOut
$pluginDll = $embedded['CasualtiesUnknownOnline.dll']
$embedded.Remove('CasualtiesUnknownOnline.dll')
$embedded.Remove('CasualtiesUnknownOnline.pdb')
$embedded.Remove('steam_api64.dll')

$cecil = Join-Path $GameDir 'BepInEx\core\Mono.Cecil.dll'
if (-not (Test-Path -LiteralPath $cecil)) {
	Write-Error "Mono.Cecil is missing from the game's BepInEx core: $cecil"
	exit 1
}
Add-Type -Path $cecil

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$target = Join-Path $OutputDir 'CasualtiesUnknownOnline.dll'
if ($target -eq $pluginDll) { throw 'The packed artifact cannot overwrite the original plugin.' }

$resolver = New-Object Mono.Cecil.DefaultAssemblyResolver
$resolver.AddSearchDirectory($PluginOut)
$readerParameters = New-Object Mono.Cecil.ReaderParameters
$readerParameters.AssemblyResolver = $resolver
$readerParameters.ReadSymbols = $true
$readerParameters.SymbolReaderProvider = [Mono.Cecil.Cil.PortablePdbReaderProvider]::new()
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($pluginDll, $readerParameters)
try {
	$module = $assembly.MainModule
	if ($module.Resources | Where-Object { $_.Name -like 'Packed.*.dll' }) {
		throw "The input plugin is already packed: $pluginDll"
	}
	foreach ($name in ($embedded.Keys | Sort-Object)) {
		$resourceName = "Packed.$name"
		$bytes = [System.IO.File]::ReadAllBytes($embedded[$name])
		$resource = New-Object Mono.Cecil.EmbeddedResource(
			$resourceName,
			[Mono.Cecil.ManifestResourceAttributes]::Private,
			$bytes)
		$module.Resources.Add($resource)
		Write-Host "  embedded $name as $resourceName ($($bytes.Length) bytes)"
	}
	$writer = [Mono.Cecil.WriterParameters]::new()
	$writer.WriteSymbols = $true
	$writer.SymbolWriterProvider = [Mono.Cecil.Cil.EmbeddedPortablePdbWriterProvider]::new()
	$assembly.Write($target, $writer)
} finally {
	$assembly.Dispose()
	$resolver.Dispose()
}

$packed = Get-Item -LiteralPath $target
Write-Host "packed artifact: $($packed.FullName) ($($packed.Length) bytes, $($embedded.Count) embedded files)"
Write-Host "loose files still required by the design: steam_api64.dll (native, DllImported by Steamworks.NET)"
