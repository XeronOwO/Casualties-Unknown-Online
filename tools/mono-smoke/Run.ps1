#Requires -Version 5.1

<#
.SYNOPSIS
    Checks an existing CUO build in the installed game's Mono, without launching Unity or deploying files.
.PARAMETER Packed
    Pack the selected build in the scratch directory and run against the single-file plugin.
.EXAMPLE
    pwsh -File tools/mono-smoke/Run.ps1 -GameDir <game-dir> -Configuration Release
#>
param(
    [Parameter(Mandatory)][string] $GameDir,
    [ValidateSet('Debug', 'Release')][string] $Configuration = 'Debug',
    [switch] $Packed
)

$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path -Parent $PSScriptRoot) 'plugin-files.ps1')
$game = (Get-Item -LiteralPath $GameDir).FullName.TrimEnd('\')
foreach ($name in @('MonoBleedingEdge\EmbedRuntime\mono-2.0-bdwgc.dll',
    'CasualtiesUnknown_Data\Managed\mscorlib.dll', 'BepInEx\core\BepInEx.dll')) {
    $null = Get-CuoRequiredFile $game $name
}

$files = Get-CuoPluginFiles -Configuration $Configuration
if (-not $Packed) {
    $files = Get-CuoInstallFiles $Configuration @(Get-CuoBundledMods | Where-Object Project -eq 'Music')
}
$dotnet = (Get-Command dotnet.exe).Source
$root = Split-Path -Parent $dotnet
$sdk = & $dotnet --version
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$csc = Get-CuoRequiredFile $root "sdk\$sdk\Roslyn\bincore\csc.dll"
$config = [IO.Path]::ChangeExtension($csc, '.runtimeconfig.json')
$pack = Join-Path $root 'packs\NETStandard.Library.Ref\2.1.0\ref\netstandard2.1'
$dir = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) "cuo-mono-$([guid]::NewGuid().ToString('N'))")).FullName

function Invoke-SmokeStep([string] $Step, [string[]] $Arguments) {
    $start = [Diagnostics.ProcessStartInfo]::new($dotnet)
    $start.WorkingDirectory = $dir
    $start.Arguments = ($Arguments | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.EnvironmentVariables['TEMP'] = $dir
    $start.EnvironmentVariables['TMP'] = $dir
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.StandardOutputEncoding = [Text.Encoding]::UTF8
    $start.StandardErrorEncoding = [Text.Encoding]::UTF8
    $process = [Diagnostics.Process]::Start($start)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (-not $process.WaitForExit(30000)) {
            $process.Kill()
            $null = $process.WaitForExit(5000)
            [Console]::Error.WriteLine("$Step timed out after 30 seconds.")
            exit 124
        }
        [Console]::Write($stdout.Result)
        [Console]::Error.Write($stderr.Result)
        if ($process.ExitCode -ne 0) { exit $process.ExitCode }
        if ($Step -eq 'Probe' -and $stdout.Result -notmatch '(?m)^Failures: 0\s*$') {
            throw 'Mono exited without completing the probe.'
        }
    } finally {
        $process.Dispose()
    }
}

Write-Host "$Configuration, packed: $Packed, sandbox: $dir"
if ($Packed) {
    & (Join-Path $PSScriptRoot '../package-single-file.ps1') -GameDir $game -PluginOut (Get-CuoProjectOutput Plugin $Configuration) -OutputDir $dir
    Copy-Item -LiteralPath $files['steam_api64.dll'] -Destination $dir
    $staged = 'CasualtiesUnknownOnline.dll', 'steam_api64.dll'
} else {
    foreach ($file in $files.Keys) { Copy-Item -LiteralPath $files[$file] -Destination (Join-Path $dir $file) }
    $staged = @($files.Keys)
}
$hash = (Get-FileHash -LiteralPath (Join-Path $dir 'CasualtiesUnknownOnline.dll') -Algorithm SHA256).Hash
Write-Host "CasualtiesUnknownOnline.dll SHA256: $hash"

# Compile against the SDK reference pack and the exact payload selected for distribution.
$common = @($csc, '/nologo', '/noconfig', '/nostdlib+', '/target:exe', '/utf8output')
$common += @(Get-ChildItem -LiteralPath $pack -Filter '*.dll' | ForEach-Object { "/r:$($_.FullName)" })
$refs = @('CasualtiesUnknownOnline.Protocol', 'CasualtiesUnknownOnline.Runtime',
    'CasualtiesUnknownOnline.Abstractions', 'Mapster', 'Microsoft.Extensions.DependencyInjection',
    'Microsoft.Extensions.DependencyInjection.Abstractions', 'Microsoft.Extensions.Options',
    'Microsoft.Extensions.Logging.Abstractions', 'Microsoft.Bcl.AsyncInterfaces',
    'System.Text.Json', 'protobuf-net', 'protobuf-net.Core') | ForEach-Object { '/r:' + $files["$_.dll"] }
Invoke-SmokeStep 'Compile host' ($common + @('/out:Host.dll', (Join-Path $PSScriptRoot 'Host.cs')))
Invoke-SmokeStep 'Compile probe' ($common + $refs + @('/out:Probe.exe', (Join-Path $PSScriptRoot 'Probe.cs'), (Join-Path $PSScriptRoot 'ProfileProbe.cs')))
Invoke-SmokeStep 'Probe' @('exec', '--runtimeconfig', $config, 'Host.dll', $game)

foreach ($profile in Get-ChildItem -LiteralPath $dir -File -Filter 'cuo-*.pftrace') {
    if ($profile.Name -match '^cuo-\d{8}-\d{6}-\d{3}-(manual|stall)-[a-f0-9]{8}\.pftrace$') {
        $staged += $profile.Name
    }
}

# Retain failed sandboxes for diagnosis. On success remove only the files staged by this run.
foreach ($name in ($staged + 'Host.dll' + 'Probe.exe' + 'latest.log')) {
    Remove-Item -LiteralPath (Join-Path $dir $name)
}
if (-not (Get-ChildItem -LiteralPath $dir -Force)) { Remove-Item -LiteralPath $dir }
exit 0
