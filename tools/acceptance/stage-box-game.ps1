#Requires -Version 7.0

<#
.SYNOPSIS
Create a clean, disposable game in a Sandboxie drive view for offline IP tests.
.DESCRIPTION
Use when a boxed launch would also load the desktop install's mods. SourceRoot
must be a complete boxed install. BoxRoot is the existing game path in the
destination box, not its drive root. The new sibling has its own virtual path.
No shared settings, saves, patchers or third-party gameplay mods are copied.
Deploy and verify CUO separately with -Sandboxed. Never overwrite a previous run.
.PARAMETER DriverPort
Use the local loopback driver port assigned to the destination box.
.PARAMETER Help
Display this help without creating a directory. Also accepts --help.
.EXAMPLE
./tools/acceptance/stage-box-game.ps1 -SourceRoot $fullBox -BoxRoot $guest -RunName cuo-test-1 -DriverPort $port
#>
[CmdletBinding(DefaultParameterSetName='Stage', PositionalBinding=$false)]
param(
    [Parameter(Mandatory,ParameterSetName='Stage')][string]$SourceRoot,
    [Parameter(Mandatory,ParameterSetName='Stage')][string]$BoxRoot,
    [Parameter(Mandatory,ParameterSetName='Stage')][ValidatePattern('^cuo-[a-zA-Z0-9_-]{1,48}\z')][string]$RunName,
    [Parameter(Mandatory,ParameterSetName='Stage')][ValidateRange(1024,65535)][int]$DriverPort,
    [Parameter(ParameterSetName='Help')][Alias('h')][switch]$Help,
    [Parameter(ParameterSetName='Help',Position=0)][ValidateSet('--help')][string]$Argument
)

$ErrorActionPreference = 'Stop'
if ($Help -or $Argument) { Get-Help $PSCommandPath -Full; return }
. (Join-Path $PSScriptRoot '../plugin-files.ps1')
$source = Get-Item -LiteralPath $SourceRoot
$box = Get-Item -LiteralPath $BoxRoot
$null = Get-CuoSandboxTarget $source.FullName -Sandboxed
$shadow = Get-CuoSandboxTarget $box.FullName -Sandboxed
if ($source.Name -ne 'Casualties Unknown' -or $box.Name -ne $source.Name) { throw 'Expected release game directories.' }
$stage = Join-Path $box.Parent.FullName $RunName
$overlay = Join-Path (Split-Path -Parent $shadow.HostGameDir) $RunName
if ((Test-Path -LiteralPath $stage) -or (Test-Path -LiteralPath $overlay)) { throw "Stage or underlying path already exists: $RunName" }

$files = [Collections.Generic.List[IO.FileInfo]]::new()
function Include-File([string]$Relative) {
    $file = Get-Item -LiteralPath (Join-Path $source.FullName $Relative) -Force
    if ($file.PSIsContainer -or $file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Expected a regular file: $Relative" }
    $files.Add($file)
}

function Include-Directory([string]$Relative, [string]$Pattern) {
    $dir = Get-Item -LiteralPath (Join-Path $source.FullName $Relative)
    for ($p = $dir; $p.FullName -ne $source.FullName; $p = $p.Parent) {
        if ($p.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Redirected source: $p" }
    }
    foreach ($file in Get-ChildItem -LiteralPath $dir.FullName -File -Force) {
        if ($file.Name -match $Pattern) { Include-File (Join-Path $Relative $file.Name) }
    }
}

foreach ($name in 'CasualtiesUnknown.exe','UnityPlayer.dll','UnityCrashHandler64.exe','steam_appid.txt','winhttp.dll','doorstop_config.ini') { Include-File $name }
Include-Directory 'CasualtiesUnknown_Data' '^(app\.info|boot\.config|globalgamemanagers|level\d+|RuntimeInitializeOnLoads\.json|ScriptingAssemblies\.json|(globalgamemanagers|resources|sharedassets\d+)\.(assets(\.resS)?|resource))$'
Include-Directory 'CasualtiesUnknown_Data/Resources' '^(unity default resources|unity_builtin_extra)$'
Include-Directory 'CasualtiesUnknown_Data/Lang' '^(EN|zh-CN)\.json$'
Include-Directory 'CasualtiesUnknown_Data/Managed' '\.dll$'
Include-Directory 'CasualtiesUnknown_Data/Plugins/x86_64' '^(lib_burst_generated|NativeNamedPipe|steam_api64)\.dll$'
Include-Directory 'MonoBleedingEdge/EmbedRuntime' '\.dll$'
$monoEtc = Join-Path (Join-Path 'MonoBleedingEdge' 'etc') 'mono'
Include-Directory $monoEtc '^(config|browscap\.ini)$'
foreach ($version in '2.0','4.0','4.5') {
    $versionPath = Join-Path $monoEtc $version
    Include-Directory $versionPath '\.(config|map|aspx)$'
    Include-Directory (Join-Path $versionPath 'Browsers') '\.browser$'
}
Include-Directory (Join-Path $monoEtc 'mconfig') '^config\.xml$'
Include-Directory 'BepInEx/core' '\.dll$'
Include-Directory 'BepInEx/plugins/HotRepl' '\.dll$'
foreach ($required in 'Assembly-CSharp.dll','BepInEx.Preloader.dll','HotRepl.BepInEx.dll','mono-2.0-bdwgc.dll') {
    if ($required -notin $files.Name) { throw "The boxed source lacks $required." }
}
Assert-CuoGameAssembly $source.FullName

$null = New-Item -ItemType Directory -Path $stage
$target = Join-Path $stage $source.Name
foreach ($file in $files) {
    $out = Join-Path $target ([IO.Path]::GetRelativePath($source.FullName, $file.FullName))
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($out))
    [IO.File]::Copy($file.FullName, $out, $false)
}
$null = [IO.Directory]::CreateDirectory((Join-Path $target 'CasualtiesUnknown_Data/custommusic'))
$config = [IO.Directory]::CreateDirectory((Join-Path $target 'BepInEx/config'))
$driver = Join-Path $config.FullName 'hotrepl.bepinex.cfg'
$settings = @('[Server]', "Port = $DriverPort", 'BindHost = 127.0.0.1')
[IO.File]::WriteAllLines($driver, $settings)
Assert-CuoGameAssembly $target
Write-Verbose "Staged $($files.Count) files from the boxed game. Deploy CUO to the new directory."
$target
