<#
.SYNOPSIS
Shows acceptance disk usage, largest first. Recycles only explicitly named completed runs.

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
[CmdletBinding(SupportsShouldProcess)]
param(
    [string[]] $Run = @(),
    [switch] $Apply,
    [Alias('h')] [switch] $Help,
    [ValidateRange(1, 3650)] [int] $KeepDays = 30
)

$ErrorActionPreference = 'Stop'
if ($Help -or $Run -contains '--help') { Get-Help $PSCommandPath -Full; return }
if ($Apply -and [Environment]::OSVersion.Platform -ne [PlatformID]::Win32NT) {
    throw 'Applying cleanup requires the Windows Recycle Bin.'
}
$repo = (Get-Item -LiteralPath (Split-Path -Parent $PSScriptRoot)).FullName
$acceptance = Join-Path $repo '.acceptance'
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
$citations = @($directories.Name | git -C $repo grep --threads=1 -I -i -h -F -o -f - -- . ':(exclude).acceptance')
if ($LASTEXITCODE -gt 1) { throw 'Could not check repository citations.' }
$cutoff = (Get-Date).AddDays(-$KeepDays)

function Measure-Run([IO.DirectoryInfo] $Directory) {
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

    $report = Join-Path $Directory.FullName 'report/report.json'
    $reason = if ($linked) { 'Link' }
    elseif ($Directory.Name -in $tracked) { 'Tracked' }
    elseif ($Directory.Name -in $citations) { 'Cited' }
    elseif ($latest -ge $cutoff) { 'Recent' }
    elseif (![IO.File]::Exists($report)) { 'No report' }
    else {
        try {
            $runReport = Get-Content -LiteralPath $report -Raw | ConvertFrom-Json
            if (!$runReport.finishedAtUtc -or !$runReport.build.artifact -or !$runReport.cases -or $runReport.interruption -or
                ($runReport.cases | Where-Object { !$_.name -or $_.verdict -notin 'PASS', 'FAIL' })) {
                'Incomplete'
            }
        } catch { 'Invalid report' }
    }
    [pscustomobject]@{
        Name = $Directory.Name; MiB = [Math]::Round($bytes / 1MB, 2); Files = $files
        LastWriteTime = $latest; BlockedBy = $reason; Path = $Directory.FullName
    }
}

$runs = @($directories | ForEach-Object { Measure-Run $_ } | Sort-Object MiB -Descending)
if (!$Apply) { $runs; return }
foreach ($item in $runs) {
    if ($item.BlockedBy) { throw "Cannot recycle '$($item.Name)': $($item.BlockedBy)." }
}
Add-Type -AssemblyName Microsoft.VisualBasic
foreach ($item in $runs) {
    if ($PSCmdlet.ShouldProcess($item.Path, 'Send to Recycle Bin')) {
        [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory(
            $item.Path, 'OnlyErrorDialogs', 'SendToRecycleBin', 'ThrowException')
        Write-Output "Recycled $($item.Path)"
    }
}
