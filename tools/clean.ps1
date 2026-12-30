<#
.SYNOPSIS
Shows acceptance disk usage, largest first. Recycles only explicitly named completed runs.

.PARAMETER Inventory
Read-only overview of run folders, loose files, packages, other artifacts and project build output.
Review additional task-specific destinations separately.

.PARAMETER Run
Names of completed, unreferenced runs under .acceptance.

.PARAMETER Apply
Sends the selected runs to the Windows Recycle Bin after validating the whole selection.
Check contents, local references and available bin capacity before applying. No permanent fallback.

.PARAMETER Help
Shows this help without scanning or changing files. Also accepts --help.

.PARAMETER KeepDays
Minimum age of the most recent change anywhere in a run. Defaults to 30 days.

.EXAMPLE
./tools/clean.ps1 | Select-Object -First 20

.EXAMPLE
./tools/clean.ps1 -Run first,second -KeepDays 7 -Apply -WhatIf
#>
[CmdletBinding(SupportsShouldProcess, DefaultParameterSetName = 'Runs')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Inventory')] [switch] $Inventory,
    [Parameter(ParameterSetName = 'Runs')] [string[]] $Run = @(),
    [Parameter(ParameterSetName = 'Runs')] [switch] $Apply,
    [Alias('h')] [switch] $Help,
    [Parameter(ParameterSetName = 'Runs')] [ValidateRange(1, 3650)] [int] $KeepDays = 30
)

$ErrorActionPreference = 'Stop'
if ($Help -or $Run -contains '--help') { Get-Help $PSCommandPath -Full; return }
if ($Apply -and [Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'Applying cleanup requires the Windows Recycle Bin.'
}
$repo = (Get-Item -LiteralPath (Split-Path -Parent $PSScriptRoot)).FullName
$acceptance = Join-Path $repo '.acceptance'

function Measure-Output([IO.FileSystemInfo] $Directory) {
    $latest = $Directory.LastWriteTime
    $bytes = 0L
    $files = 0
    $linked = $false
    $pending = [Collections.Generic.Stack[IO.FileSystemInfo]]::new()
    $pending.Push($Directory)
    while ($pending.Count) {
        $item = $pending.Pop()
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { $linked = $true; continue }
        if ($item.LastWriteTime -gt $latest) { $latest = $item.LastWriteTime }
        if ($item -is [IO.DirectoryInfo]) {
            foreach ($entry in $item.EnumerateFileSystemInfos()) { $pending.Push($entry) }
        } else {
            $bytes += $item.Length
            $files++
        }
    }

    [pscustomobject]@{
        Name = $Directory.Name; MiB = [Math]::Round($bytes / 1MB, 2); Bytes = $bytes; Files = $files
        LastWriteTime = $latest; Linked = $linked; Path = $Directory.FullName
    }
}

function Get-OutputInventory {
    foreach ($area in '.acceptance', 'artifacts', 'artifacts/playtest', 'artifacts/release', '.build-temp') {
        $path = Join-Path $repo $area
        if (!(Test-Path -LiteralPath $path -PathType Container)) { continue }
        $root = Get-Item -LiteralPath $path -Force
        if ($root.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked output root: $path" }
        foreach ($item in $root.EnumerateFileSystemInfos()) {
            if ($area -eq 'artifacts' -and $item -is [IO.DirectoryInfo] -and $item.Name -in 'playtest', 'release') {
                continue
            }
            Measure-Output $item
        }
    }
    $generated = @(git -C $repo ls-files --others --ignored --exclude-standard --directory)
    if ($LASTEXITCODE -ne 0) { throw 'Could not enumerate ignored build output.' }
    foreach ($relative in $generated) {
        if ($relative -match '^(src|tests|tools)/.+/(bin|obj|TestResults)/$') {
            Measure-Output (Get-Item -LiteralPath (Join-Path $repo $relative) -Force)
        }
    }
}

if ($Inventory) {
    Get-OutputInventory | Sort-Object Bytes -Descending
    return
}
if ($Apply -and $Run.Count -eq 0) {
    throw 'Name the runs to recycle with -Run. Run without -Apply to inspect disk usage.'
}

if (!(Test-Path -LiteralPath $acceptance -PathType Container)) {
    if ($Run.Count -gt 0) { throw 'No acceptance directory exists.' }
    return
}

$acceptanceDirectory = Get-Item -LiteralPath $acceptance -Force
if (($acceptanceDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
    throw "The acceptance directory is a reparse point. Check $acceptance manually."
}

$directories = @($acceptanceDirectory.EnumerateDirectories())
foreach ($name in $Run) {
    if ($name -notmatch '^[a-zA-Z0-9][a-zA-Z0-9._-]*$' -or $name -notin $directories.Name) {
        throw "Not a direct acceptance run: '$name'."
    }
}
if ($Run.Count) { $directories = @($directories | Where-Object Name -In $Run) }
if (!$directories.Count) { return }

$tracked = @(git -C $repo ls-files -- .acceptance | ForEach-Object { $_.Split('/')[1] })
if ($LASTEXITCODE -ne 0) { throw 'Could not check tracked files.' }
# Search bounded chunks of complete tracked files. Check each remaining literal
# independently, including names that overlap or are prefixes of one another.
function Find-RunReferences([string[]] $Names) {
    $paths = (git -C $repo ls-files -z -- . ':(exclude).acceptance') -join "`n"
    if ($LASTEXITCODE -ne 0 -or !$paths -or !$paths.EndsWith([char]0)) { throw 'Could not list files for the citation check.' }
    $buffer = [Text.StringBuilder]::new()
    $remaining = [Collections.Generic.HashSet[string]]::new($Names, [StringComparer]::OrdinalIgnoreCase)
    foreach ($relative in $paths.Split([char]0)) {
        if ($relative) {
            $file = Join-Path $repo $relative
            if (![IO.File]::Exists($file)) { throw "Cannot check references in $relative" }
            [void]$buffer.Append([IO.File]::ReadAllText($file)).Append([char]0)
            if ($buffer.Length -lt 512KB) { continue }
        }
        $chunk = $buffer.ToString()
        [void]$buffer.Clear()
        foreach ($name in @($remaining)) {
            if ($chunk.IndexOf($name, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
                [void]$remaining.Remove($name)
                $name
            }
        }
    }
}
$citations = @(Find-RunReferences $directories.Name)
$cutoff = (Get-Date).AddDays(-$KeepDays)

function Measure-Run([IO.DirectoryInfo] $Directory) {
    $measurement = Measure-Output $Directory
    $reason = if ($measurement.Linked) { 'Link' }
    elseif ($Directory.Name -in $tracked) { 'Tracked' }
    elseif ($Directory.Name -in $citations) { 'Cited' }
    elseif ($Directory.Name -match '(^|[._-])(backup|backups|restore)([._-]|$)') { 'Protected' }
    elseif ($measurement.LastWriteTime -ge $cutoff) { 'Recent' }
    else {
        $continued = Join-Path $Directory.FullName 'continued'
        $legs = @($Directory.FullName)
        if ([IO.Directory]::Exists($continued)) { $legs += $continued }
        foreach ($leg in $legs) {
            $report = Join-Path $leg 'report/report.json'
            if (![IO.File]::Exists($report)) { 'No report'; break }
            try {
                $runReport = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
                if (!$runReport.finishedAtUtc -or !$runReport.build.artifact -or !$runReport.cases -or $runReport.interruption -or
                    ($runReport.cases | Where-Object { !$_.name -or $_.verdict -notin 'PASS', 'FAIL' })) {
                    'Incomplete'
                    break
                }
            } catch { 'Invalid report'; break }
        }
    }
    $measurement | Add-Member -NotePropertyName BlockedBy -NotePropertyValue $reason -PassThru
}

$runs = @($directories | ForEach-Object { Measure-Run $_ } | Sort-Object Bytes -Descending)
if (!$Apply) { $runs; return }
foreach ($item in $runs) {
    if ($item.BlockedBy) { throw "Cannot recycle '$($item.Name)': $($item.BlockedBy)." }
}
Add-Type -AssemblyName Microsoft.VisualBasic
foreach ($item in $runs) {
    if ($PSCmdlet.ShouldProcess($item.Path, 'Send to Recycle Bin')) {
        $directory = Get-Item -LiteralPath $item.Path -Force
        $current = Measure-Run $directory
        if ($directory.Parent.FullName -ne $acceptanceDirectory.FullName -or
            (Get-Item -LiteralPath $acceptance -Force).Attributes -band [IO.FileAttributes]::ReparsePoint -or
            $current.BlockedBy -or $current.Bytes -ne $item.Bytes -or $current.Files -ne $item.Files -or
            $current.LastWriteTime -ne $item.LastWriteTime) { throw "Run changed during review: $($item.Name)" }
        [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory(
            $item.Path, 'OnlyErrorDialogs', 'SendToRecycleBin', 'ThrowException')
        Write-Output "Recycled $($item.Path)"
    }
}
