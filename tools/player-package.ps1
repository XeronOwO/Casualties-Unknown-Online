# The builder and the installed-package check use the same game-relative paths.
. (Join-Path $PSScriptRoot 'plugin-files.ps1')
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-CuoPlayerPackage([string]$Configuration, [string]$Edition, [string]$Layout, [string]$BepInExDir) {
    $mods = @(Get-CuoSelectedMods $Edition -Release)
    $complete = $Edition -eq 'Complete'
    if ($complete -and $Layout -ne 'Full') { throw 'Complete requires -Layout Full.' }
    $addon = $Edition -notin 'Standard', 'Complete'
    if ($addon) {
        if ($mods.Count -ne 1 -or $mods[0].Addon -ne $Edition) { throw "Unknown add-on: $Edition" }
        $Edition = $mods[0].Addon
        $Layout = 'Addon'
        $plugins = @{}
        Add-CuoModFiles $plugins $Configuration $mods
    } else {
        $plugins = Get-CuoInstallFiles $Configuration $mods
    }
    $owners = Get-CuoPluginOwners
    $sources = @{}
    foreach ($name in $plugins.Keys) { $sources.Add("BepInEx/plugins/$(Get-CuoPluginPath $owners $name)", $plugins[$name]) }

    $text = @{}
    if ($Layout -eq 'Full') {
        if (-not $BepInExDir) { throw 'Full packages require -BepInExDir pointing to a BepInEx 5.4.23.4 x64 installation root.' }
        # Never copy a live BepInEx tree: it may contain unrelated plugins, saves or local settings.
        $pins = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'bepinex-5.4.23.4-x64.json') -Raw | ConvertFrom-Json
        foreach ($pin in $pins.PSObject.Properties) {
            $source = Get-CuoRequiredFile $BepInExDir $pin.Name
            if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $pin.Value) {
                throw "Not the pinned BepInEx 5.4.23.4 x64 file: $($pin.Name)"
            }
            $sources.Add($pin.Name, $source)
        }
        $sources.Add('BepInEx/BepInEx-LICENSE.txt', (Get-CuoRequiredFile $PSScriptRoot 'BepInEx-LICENSE.txt'))
        $text['steam_appid.txt'] = '4576490'
    }

    $core = Get-CuoRequiredFile (Get-CuoProjectOutput 'Plugin' $Configuration) 'CasualtiesUnknownOnline.dll'
    $version = (Get-Item -LiteralPath $core).VersionInfo.ProductVersion
    $labelsZh = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'player-package.zh-CN.json') -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($addon) {
        $note = @(
            "Casualties Unknown: Online | $Edition | $version"
            ''
            'Install the matching CUO base first. Close the game.'
            "Before updating, move BepInEx/plugins/$($mods[0].Folder)/ outside plugins as a backup."
            'Extract this ZIP next to CasualtiesUnknown.exe.'
            'Keep the DLLs, matching PDBs and any license files together. No settings are included.'
            'New mods start enabled. Change this in Settings > Mods, then restart the game.'
            if ($Edition -eq 'Pinyin') {
                'Pinyin Search works locally. Other players can join without it.'
            } elseif ($Edition -eq 'SkinSync') {
                'Put local skin folders under BepInEx/plugins/CustomSprites/ and open Online > Skin Sync.'
                'Only participants using this add-on see custom looks. Received skins are kept in memory only.'
                'Based on SkinSync v1.2.14 by Bytechey and huanxin886. CUO port and modifications by Xeron.'
            } else {
                'Everyone in a CasualtiesCraft world must install and enable the same version of the add-on.'
                'CasualtiesCraft by Canyue-0437. CUO port and modifications by Xeron.'
            }
        )
        $noteZh = @(
            ($labelsZh.header -f $Edition, $labelsZh.layoutAddon, $version)
            ''
            ($labelsZh.addonInstall -f $mods[0].Folder)
            $labelsZh.addonFiles
            $labelsZh.addonStartup
            $labelsZh.$Edition
        )
        $text["CUO-$Edition-install.txt"] = ($note -join "`r`n") + "`r`n"
        $text["CUO-$Edition-install.zh-CN.txt"] = ($noteZh -join "`r`n") + "`r`n"
        return [pscustomobject]@{ Sources = $sources; Text = $text; Plugins = $plugins }
    }
    $editionLabel = if ($complete) { 'Complete' } else { 'Base' }
    $instructions = if ($complete) { 'player-install-complete' } else { 'player-install' }
    $note = @(
        "Casualties Unknown: Online | $editionLabel | $Layout | $version"
        'Casualties Unknown 1.1.0 (Steam build 27388784), Windows x64'
        ''
        (Get-Content -LiteralPath (Join-Path $PSScriptRoot "$instructions.txt") -Raw -Encoding UTF8).TrimEnd()
        ''
        'Included mods'
        foreach ($mod in $mods) { "  $($mod.Folder): $($mod.Assemblies -join ', ')" }
    )
    $text['CUO-install.txt'] = ($note -join "`r`n") + "`r`n"
    $editionZh = if ($complete) { $labelsZh.editionComplete } else { $labelsZh.editionStandard }
    $layoutZh = if ($Layout -eq 'Full') { $labelsZh.layoutFull } else { $labelsZh.layoutPlugins }
    $noteZh = @(
        ($labelsZh.header -f $editionZh, $layoutZh, $version)
        $labelsZh.gameLine
        ''
        (Get-Content -LiteralPath (Join-Path $PSScriptRoot "$instructions.zh-CN.txt") -Raw -Encoding UTF8).TrimEnd()
        ''
        if ($complete) { $labelsZh.completeMods } else { $labelsZh.includedMods }
        foreach ($mod in $mods) { "  $($mod.Folder): $($mod.Assemblies -join ', ')" }
    )
    $text['CUO-install.zh-CN.txt'] = ($noteZh -join "`r`n") + "`r`n"
    [pscustomobject]@{ Sources = $sources; Text = $text; Plugins = $plugins }
}

function Assert-CuoPlayerZip($Archive, $Package) {
    if ($Archive.Entries.Count -ne ($Package.Sources.Count + $Package.Text.Count)) { throw 'Unexpected ZIP entry count.' }
    foreach ($name in $Package.Sources.Keys) {
        $entry = $Archive.GetEntry($name)
        if (-not $entry) { throw "Missing ZIP entry: $name" }
        Assert-CuoStreamHash $entry.Open() $Package.Sources[$name]
    }
    foreach ($name in $Package.Text.Keys) {
        $entry = $Archive.GetEntry($name)
        if (-not $entry) { throw "Missing ZIP entry: $name" }
        $expected = [Text.Encoding]::UTF8.GetBytes($Package.Text[$name])
        $stream = $entry.Open()
        try {
            $buffer = [IO.MemoryStream]::new()
            $stream.CopyTo($buffer)
            if (-not [Linq.Enumerable]::SequenceEqual($expected, $buffer.ToArray())) { throw "Incorrect ZIP contents: $name" }
        } finally {
            $stream.Dispose()
            $buffer.Dispose()
        }
    }
}
