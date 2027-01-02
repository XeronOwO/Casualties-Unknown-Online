#Requires -Version 5.1

<#
.SYNOPSIS
Verifies the installed CUO plugin against this configuration's deployment inputs.

.DESCRIPTION
Checks DLLs and their CUO PDBs by name and SHA-256 against build output, or references/ for Steam.
The acceptance driver stays with the core. Bundled mods use their own sibling directories.
Run tools/deploy.ps1 first; copies from other projects, configurations or frameworks are not substitutes.

.PARAMETER GameDir
Path to the game installation whose deployed plugin folder is verified.

.PARAMETER Configuration
Build configuration to compare against. Default: Debug.

.PARAMETER Edition
Select Standard, Pinyin, CasualtiesCraft, SkinSync or All for a loose deployment.

.PARAMETER Packed
Checks the packed plugin, its original module identity, every embedded managed dependency and the
loose native Steam runtime. Standalone mods are outside the single-file deployment.

.PARAMETER Sandboxed
Verifies required build files in an explicit Sandboxie shadow root and reports, but does not validate, extra DLLs.

.PARAMETER ReleaseZip
Verify one or more player ZIPs against Release outputs and the installed plugin folder. The optional
acceptance channel is checked against its own build output, never against the player archive.

.EXAMPLE
./tools/verify-deploy.ps1 -GameDir "<game-dir>"

.EXAMPLE
./tools/verify-deploy.ps1 -GameDir "<game-dir>" -Packed
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$GameDir,
    [string]$Configuration = 'Debug',
    [ValidateSet('Standard', 'Pinyin', 'CasualtiesCraft', 'SkinSync', 'All')][string]$Edition = 'Standard',
    [switch]$Packed,
    [switch]$Sandboxed,
    [string[]]$ReleaseZip
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'player-package.ps1')
if ($ReleaseZip) {
    if ($Packed) { throw 'A release ZIP is not a single-file deployment.' }
    if (-not $PSBoundParameters.ContainsKey('Configuration')) { $Configuration = 'Release' }
}
if ($Packed -and $Edition -ne 'Standard') { throw 'Packed deployment includes only the core plugin.' }

if (-not (Test-Path -LiteralPath $GameDir -PathType Container)) {
    throw "Game directory '$GameDir' does not exist."
}
$GameDir = [IO.Path]::GetFullPath($GameDir)
if ($Sandboxed -and ($Packed -or $ReleaseZip)) { throw 'Sandbox verification is for loose development files only.' }
$null = Get-CuoSandboxTarget $GameDir -Sandboxed:$Sandboxed

function Assert-InstalledFiles([string]$Directory, [hashtable]$Expected, [switch]$AllowExtras) {
    $managed = Get-CuoManagedNames $Expected
    $pluginsRoot = Split-Path -Parent $Directory
    $owners = Get-CuoPluginOwners
    $installed = Get-CuoInstalledFiles $pluginsRoot $owners | Where-Object { $_.Extension -eq '.dll' -or $_.Name -in $managed }
    foreach ($file in $installed) {
        $destination = Get-CuoPluginPath $owners $file.Name
        if ($file.FullName -ne [IO.Path]::GetFullPath((Join-Path $pluginsRoot $destination)) -or
            ($owners.ContainsKey($file.Name) -and -not $Expected.ContainsKey($file.Name))) {
            throw "Unexpected mod file: $($file.FullName)"
        }
    }
    $unexpected = @($installed | Where-Object { -not $Expected.ContainsKey($_.Name) })
    if ($unexpected.Count -and -not $AllowExtras) { throw "Unexpected files in ${Directory}: $($unexpected.Name -join ', ')" }
    foreach ($name in $Expected.Keys) {
        $path = Get-CuoRequiredFile $pluginsRoot (Get-CuoPluginPath $owners $name)
        Assert-CuoStreamHash ([IO.File]::OpenRead($path)) $Expected[$name]
    }
    Write-Host "Verified $($Expected.Count) file(s) in $Directory"
    if ($unexpected.Count) { Write-Host "Preserved $($unexpected.Count) additional file(s): $($unexpected.Name -join ', ')" }
}

Assert-CuoGameAssembly $GameDir -Sandboxed:$Sandboxed
$deployDir = Join-Path $GameDir 'BepInEx\plugins\CasualtiesUnknownOnline'
$pluginDll = Get-CuoRequiredFile $deployDir 'CasualtiesUnknownOnline.dll'
$acceptance = -not $Packed -and (Test-Path -LiteralPath (Join-Path $deployDir 'CasualtiesUnknownOnline.Acceptance.dll') -PathType Leaf)
if ($ReleaseZip) {
    $addons = @(Get-CuoBundledMods | Where-Object { $_.PSObject.Properties['Addon'] })
    $checked = @{}
    foreach ($zip in $ReleaseZip) {
        $archive = [IO.Compression.ZipFile]::OpenRead((Get-Item -LiteralPath $zip).FullName)
        try {
            $layout = if ($archive.GetEntry('winhttp.dll')) { 'Full' } else { 'Plugins' }
            $root = 'BepInEx/plugins/CasualtiesUnknownOnline'
            $parts = @(
                if ($archive.GetEntry("$root/CasualtiesUnknownOnline.dll")) { 'Standard' }
                foreach ($mod in $addons) {
                    if ($archive.GetEntry("BepInEx/plugins/$($mod.Folder)/$($mod.Assemblies[0])")) { $mod.Addon }
                }
            )
            if (-not $parts.Count) { throw 'No CUO package found in ZIP.' }
            $part = if ($parts.Count -gt 1) { 'Complete' } else { $parts[0] }
            foreach ($component in $parts) {
                if ($checked.ContainsKey($component)) { throw "Duplicate package: $component" }
                $checked[$component] = $true
            }
            $package = Get-CuoPlayerPackage $Configuration $part $layout $GameDir
            Assert-CuoPlayerZip $archive $package
        } finally {
            $archive.Dispose()
        }
        Write-Host "Verified $part ZIP SHA-256 $((Get-FileHash -LiteralPath $zip).Hash)"
    }
    $plugins = Get-CuoInstallFiles $Configuration @(Get-CuoSelectedMods 'Standard' -Release) -Acceptance:$acceptance
    foreach ($mod in $addons) {
        if ($checked.ContainsKey($mod.Addon) -or (Test-Path -LiteralPath (Join-Path $GameDir "BepInEx/plugins/$($mod.Folder)/$($mod.Assemblies[0])"))) {
            Add-CuoModFiles $plugins $Configuration @($mod)
        }
    }
    $appId = Get-CuoRequiredFile $GameDir 'steam_appid.txt'
    if ((Get-Content -LiteralPath $appId -Raw).Trim() -ne '4576490') { throw 'Incorrect installed Steam app ID.' }
    Assert-InstalledFiles $deployDir $plugins -AllowExtras:$Sandboxed
} elseif ($Packed) {
    $files = Get-CuoPluginFiles -Configuration $Configuration
    $packOut = Join-Path (Get-CuoProjectOutput 'Plugin' $Configuration) 'packed'
    Assert-InstalledFiles $deployDir @{
        'CasualtiesUnknownOnline.dll' = Get-CuoRequiredFile $packOut 'CasualtiesUnknownOnline.dll'
        'steam_api64.dll' = $files['steam_api64.dll']
    } -AllowExtras:$Sandboxed

    Add-Type -Path (Get-CuoRequiredFile $GameDir 'BepInEx\core\Mono.Cecil.dll')
    $original = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($files['CasualtiesUnknownOnline.dll'])
    try {
        $moduleId = $original.MainModule.Mvid
    } finally {
        $original.Dispose()
    }
    $files.Remove('CasualtiesUnknownOnline.dll')
    $files.Remove('CasualtiesUnknownOnline.pdb')
    $files.Remove('steam_api64.dll')
    $reader = [Mono.Cecil.ReaderParameters]::new()
    $reader.ReadSymbols = $true
    $reader.SymbolReaderProvider = [Mono.Cecil.Cil.EmbeddedPortablePdbReaderProvider]::new()
    $assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($pluginDll, $reader)
    try {
        if ($assembly.MainModule.Mvid -ne $moduleId) { throw 'Packed plugin is from a different build.' }
        if (-not $assembly.MainModule.HasSymbols) { throw 'Missing embedded plugin symbols.' }
        $resources = @($assembly.MainModule.Resources | Where-Object { $_.Name -like 'Packed.*' })
        foreach ($resource in $resources) {
            $name = $resource.Name.Substring('Packed.'.Length)
            if (-not $files.ContainsKey($name)) { throw "Unexpected packed resource: $($resource.Name)" }
            Assert-CuoStreamHash $resource.GetResourceStream() $files[$name]
            $files.Remove($name)
        }
        if ($files.Count) { throw "Missing packed files: $($files.Keys -join ', ')" }
        Write-Host "packed artifact: $($resources.Count) embedded files verified"
    } finally {
        $assembly.Dispose()
    }
} else {
    $files = Get-CuoInstallFiles $Configuration (Get-CuoSelectedMods $Edition) -Acceptance:$acceptance
    Assert-InstalledFiles $deployDir $files -AllowExtras:$Sandboxed
}

Write-Host "delivered artifact: $((Get-Item -LiteralPath $pluginDll).VersionInfo.ProductVersion)"
Write-Host "Deployment matches this tree's build output."
