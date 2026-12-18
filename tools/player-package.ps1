# The builder and the installed-package check use the same game-relative paths.
. (Join-Path $PSScriptRoot 'plugin-files.ps1')
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem

function Get-CuoPlayerPackage([string]$Configuration, [string]$Edition, [string]$Layout, [string]$BepInExDir) {
    $plugins = Get-CuoPluginFiles -Configuration $Configuration
    $mods = Get-CuoBundledMods | Where-Object { $_.Release -and ($Edition -eq 'Pinyin' -or $_.Project -ne 'PinyinSearch') }
    foreach ($mod in $mods) { $plugins += Get-CuoModFiles $mod $Configuration }
    $base = 'BepInEx/plugins/CasualtiesUnknownOnline'
    $sources = @{ "$base/LICENSE.txt" = Get-CuoRequiredFile (Split-Path -Parent $PSScriptRoot) 'LICENSE' }
    foreach ($name in $plugins.Keys) { $sources.Add("$base/$name", $plugins[$name]) }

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

    $version = (Get-Item -LiteralPath $plugins['CasualtiesUnknownOnline.dll']).VersionInfo.ProductVersion
    $note = @(
        "Casualties Unknown: Online | $Edition | $Layout | $version"
        'Casualties Unknown 1.1.0 (Steam build 27388784), Windows x64'
        ''
        (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'player-install.txt') -Raw -Encoding UTF8).TrimEnd()
        ''
        'Optional extensions in this ZIP:'
        foreach ($mod in $mods) { "  $($mod.Folder): $($mod.Assemblies -join ', ')" }
    )
    $text['CUO-install.txt'] = ($note -join "`r`n") + "`r`n"
    $editionZh = if ($Edition -eq 'Pinyin') { '拼音版' } else { '常规版' }
    $layoutZh = if ($Layout -eq 'Full') { '完整游戏目录包' } else { '插件更新包' }
    $noteZh = @(
        "未知伤亡：联机 | $editionZh | $layoutZh | $version"
        '《Casualties Unknown》1.1.0（Steam build 27388784），Windows x64'
        ''
        (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'player-install.zh-CN.txt') -Raw -Encoding UTF8).TrimEnd()
        ''
        '本压缩包包含以下可选扩展：'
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
