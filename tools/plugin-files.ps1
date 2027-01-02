#Requires -Version 5.1
# Shared by the release ZIP, loose deployment and single-file packer. Never glob
# bin/: incremental builds can leave unrelated or superseded assemblies there.
function Get-CuoProjectName([string]$Project) {
    $source = Join-Path (Split-Path -Parent $PSScriptRoot) "src\$Project\$Project.csproj"
    if (Test-Path -LiteralPath $source -PathType Leaf) { return $Project }
    return "CasualtiesUnknownOnline.$Project"
}

function Get-CuoProjectOutput([string]$Project, [string]$Configuration = 'Debug') {
    $name = Get-CuoProjectName $Project
    Join-Path (Split-Path -Parent $PSScriptRoot) "src\$name\bin\$Configuration\netstandard2.1"
}

function Get-CuoRequiredFile([string]$Directory, [string]$Name) {
    $path = Join-Path $Directory $Name
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing required file: $path" }
    (Get-Item -LiteralPath $path).FullName
}

function Add-CuoAssembly([hashtable]$Files, [string]$Directory, [string]$Name, [switch]$Symbols) {
    $Files.Add($Name, (Get-CuoRequiredFile $Directory $Name))
    if ($Symbols) {
        $pdb = [IO.Path]::ChangeExtension($Name, '.pdb')
        $Files.Add($pdb, (Get-CuoRequiredFile $Directory $pdb))
    }
}

function Get-CuoSandboxTarget([string]$GameDir, [switch]$Sandboxed) {
    $path = [IO.Path]::GetFullPath($GameDir)
    if (-not $Sandboxed) {
        if ($path -match '[\\/]Sandbox[\\/]' -or $path -match '[\\/]drive[\\/][A-Za-z][\\/]') {
            throw 'A sandbox drive view requires an explicit -Sandboxed target.'
        }
        return
    }
    if ($path -notmatch '[\\/]Sandbox[\\/](?<box>[\w-]+)[\\/]drive[\\/](?<drive>[A-Za-z])[\\/](?<relative>.+)$') {
        throw '-Sandboxed requires a Sandbox/<box>/drive/<letter>/<game> directory.'
    }
    $result = [pscustomobject]@{ Box = $Matches.box; HostGameDir = "$($Matches.drive):\$($Matches.relative)" }
    $directory = Get-Item -LiteralPath $path -ErrorAction Stop
    while ($directory) {
        if ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Redirected sandbox path: $directory" }
        $directory = $directory.Parent
    }
    return $result
}

function Assert-CuoGameAssembly([string]$GameDir, [switch]$Sandboxed) {
    $references = Join-Path (Split-Path -Parent $PSScriptRoot) 'references'
    $reference = Get-CuoRequiredFile $references 'Assembly-CSharp.dll'
    $installedPath = Join-Path $GameDir 'CasualtiesUnknown_Data\Managed\Assembly-CSharp.dll'
    if (-not (Test-Path -LiteralPath $installedPath -PathType Leaf) -and $Sandboxed) {
        $hostGameDir = (Get-CuoSandboxTarget $GameDir -Sandboxed).HostGameDir
        $installedPath = Join-Path $hostGameDir 'CasualtiesUnknown_Data\Managed\Assembly-CSharp.dll'
    }
    $installed = Get-CuoRequiredFile (Split-Path -Parent $installedPath) 'Assembly-CSharp.dll'
    $expected = (Get-FileHash -LiteralPath $reference -Algorithm SHA256).Hash
    $actual = (Get-FileHash -LiteralPath $installed -Algorithm SHA256).Hash
    if ($actual -ne $expected) {
        throw "Game assembly mismatch. Installed SHA-256 $actual, reference $expected. Follow docs/development/game-update-runbook.md before deploying."
    }
}

function Get-CuoPluginFiles {
    param([string]$Configuration = 'Debug', [string]$PluginOut, [switch]$Acceptance)

    if (-not $PluginOut) { $PluginOut = Get-CuoProjectOutput 'Plugin' $Configuration }
    $manifest = Get-CuoRequiredFile $PluginOut 'CasualtiesUnknownOnline.deps.json'
    $deps = Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
    $target = $deps.runtimeTarget.name
    if ($target -notin @('.NETStandard,Version=v2.1', '.NETStandard,Version=v2.1/') -or -not $deps.targets.$target) {
        throw "Expected a netstandard2.1 plugin dependency manifest: $manifest"
    }

    # Stop at host-owned dependencies. In particular, MonoMod's private graph
    # belongs to BepInEx, even if NuGet copied those assemblies to bin/.
    $external = '^(BepInEx|0Harmony|HarmonyX|Mono\.Cecil|MonoMod|Unity|Assembly-CSharp)'
    $libraries = $deps.targets.$target
    $pending = [Collections.Generic.Queue[string]]::new()
    $visited = [Collections.Generic.HashSet[string]]::new()
    foreach ($key in $libraries.PSObject.Properties.Name -like 'CasualtiesUnknownOnline/*') {
        $pending.Enqueue($key)
    }
    $files = @{}
    while ($pending.Count) {
        $key = $pending.Dequeue()
        if (-not $visited.Add($key) -or $key -match $external) { continue }
        $library = $libraries.$key
        if (-not $library) { throw "Missing dependency $key in $manifest" }
        foreach ($dependency in $library.dependencies.PSObject.Properties) {
            $pending.Enqueue("$($dependency.Name)/$($dependency.Value)")
        }
        foreach ($asset in $library.runtime.PSObject.Properties) {
            $name = [IO.Path]::GetFileName($asset.Name)
            if ($name -notlike '*.dll' -or $name -match $external -or $name -in @(
                'mscorlib.dll', 'netstandard.dll', 'System.dll', 'System.Core.dll', 'System.Runtime.dll',
                'System.IO.Compression.dll', 'System.ComponentModel.Annotations.dll', 'Newtonsoft.Json.dll',
                'Steamworks.NET.dll', 'steam_api64.dll'
            )) { continue }
            Add-CuoAssembly $files $PluginOut $name -Symbols:($deps.libraries.$key.type -eq 'project')
        }
    }
    foreach ($name in @('CasualtiesUnknownOnline.dll', 'CasualtiesUnknownOnline.Runtime.dll',
        'CasualtiesUnknownOnline.GameAdapter.dll', 'CasualtiesUnknownOnline.Abstractions.dll',
        'CasualtiesUnknownOnline.Application.dll', 'CasualtiesUnknownOnline.GameState.dll',
        'CasualtiesUnknownOnline.Protocol.dll', 'Concentus.dll')) {
        if (-not $files.ContainsKey($name)) { throw "Missing $name in $manifest" }
    }

    $references = Join-Path (Split-Path -Parent $PSScriptRoot) 'references'
    foreach ($name in @('Steamworks.NET.dll', 'steam_api64.dll')) {
        $files.Add($name, (Get-CuoRequiredFile $references $name))
    }
    $files.Add('Concentus.LICENSE.txt', (Get-CuoRequiredFile $PluginOut 'Concentus.LICENSE.txt'))
    if ($Acceptance) {
        $name = 'CasualtiesUnknownOnline.Acceptance.dll'
        Add-CuoAssembly $files (Get-CuoProjectOutput 'Acceptance' $Configuration) $name -Symbols
    }
    return $files
}

function Get-CuoBundledMods {
    Get-Content -LiteralPath (Join-Path $PSScriptRoot 'bundled-mods.json') -Raw | ConvertFrom-Json | ForEach-Object { $_ }
}

function Get-CuoSelectedMods([string]$Edition, [switch]$Release) {
    Get-CuoBundledMods | Where-Object {
        if ($Release -and $Edition -eq 'Complete') { $_.Release }
        elseif ($_.PSObject.Properties['Addon']) {
            $_.Release -and ($_.Addon -eq $Edition -or (-not $Release -and $Edition -eq 'All'))
        }
        elseif ($Release) { $Edition -eq 'Standard' -and $_.Release }
        else { $_.Deploy }
    }
}

# Only manage files explicitly owned by CUO, never arbitrary DLLs or PDBs.
function Get-CuoManagedNames([hashtable]$PluginFiles) {
    $PluginFiles.Keys
    'CasualtiesUnknownOnline.BulkTransfer.Core.dll'
    'CasualtiesUnknownOnline.BulkTransfer.Core.pdb'
    'CasualtiesUnknownOnline.Acceptance.dll'
    'CasualtiesUnknownOnline.Acceptance.pdb'
    foreach ($mod in Get-CuoBundledMods) {
        if ($mod.PSObject.Properties['Dependencies']) { $mod.Dependencies }
        foreach ($name in $mod.Assemblies) {
            $name
            [IO.Path]::ChangeExtension($name, '.pdb')
        }
    }
}

# Keep leaf names for dependency and symbol checks. Each file has one destination.
function Get-CuoPluginOwners {
    $owners = @{}
    foreach ($mod in Get-CuoBundledMods) {
        if ($mod.Folder -notmatch '^[A-Za-z0-9_-]+$' -or $mod.Folder -in 'CustomSprites', 'CasualtiesUnknownOnline') {
            throw "Invalid mod folder: $($mod.Folder)"
        }
        $files = @($mod.Assemblies)
        $files += @($mod.Assemblies | ForEach-Object { [IO.Path]::ChangeExtension($_, '.pdb') })
        if ($mod.PSObject.Properties['Dependencies']) { $files += $mod.Dependencies }
        foreach ($name in $files) {
            if ([IO.Path]::GetFileName($name) -ne $name) { throw "Invalid plugin file: $name" }
            $owners.Add($name, $mod.Folder)
        }
    }
    return $owners
}

function Get-CuoPluginPath([hashtable]$Owners, [string]$Name) {
    if ($Owners.ContainsKey($Name)) { return "$($Owners[$Name])/$Name" }
    return "CasualtiesUnknownOnline/$Name"
}

function Get-CuoInstalledFiles([string]$Root, [hashtable]$Owners) {
    foreach ($folder in @('CasualtiesUnknownOnline') + @($Owners.Values | Sort-Object -Unique)) {
        $path = Join-Path $Root $folder
        if (-not (Test-Path -LiteralPath $path)) { continue }
        if ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) {
            throw "Redirected plugin directory: $path"
        }
        foreach ($file in Get-ChildItem -LiteralPath $path -File) {
            # An overlay update may leave an obsolete framework-prefixed DLL beside a renamed mod.
            if ($folder -eq 'CasualtiesUnknownOnline' -or $Owners.ContainsKey($file.Name) -or
                $file.Name -like 'CasualtiesUnknownOnline.*.dll') {
                if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Redirected file: $file" }
                $file
            }
        }
    }
}
function Add-CuoModFiles([hashtable]$Files, [string]$Configuration, [object[]]$Mods) {
    foreach ($mod in $Mods) {
        $directory = Get-CuoProjectOutput $mod.Project $Configuration
        if ($mod.PSObject.Properties['Dependencies']) {
            foreach ($name in $mod.Dependencies) {
                $Files.Add($name, (Get-CuoRequiredFile $directory $name))
            }
        }
        foreach ($name in $mod.Assemblies) {
            Add-CuoAssembly $Files $directory $name -Symbols
        }
    }
}

function Get-CuoInstallFiles([string]$Configuration, [object[]]$Mods, [switch]$Acceptance) {
    $files = Get-CuoPluginFiles -Configuration $Configuration -Acceptance:$Acceptance
    Add-CuoAssembly $files (Get-CuoProjectOutput 'BulkTransfer.Core' $Configuration) 'CasualtiesUnknownOnline.BulkTransfer.Core.dll' -Symbols
    Add-CuoModFiles $files $Configuration $Mods
    $files.Add('LICENSE.txt', (Get-CuoRequiredFile (Split-Path -Parent $PSScriptRoot) 'LICENSE'))
    return $files
}

function Assert-CuoStreamHash([IO.Stream]$Stream, [string]$Source) {
    try {
        $actual = (Get-FileHash -InputStream $Stream -Algorithm SHA256).Hash
        if ($actual -ne (Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash) {
            throw "Content does not match $Source"
        }
    } finally {
        $Stream.Dispose()
    }
}
