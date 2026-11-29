<#
.SYNOPSIS
Lists old acceptance runs and moves named runs to a recoverable sibling directory.

.PARAMETER Run
Names of completed, unreferenced runs under .acceptance.

.PARAMETER Apply
Moves only the runs named by -Run. Without this switch, the command lists candidates.

.PARAMETER KeepDays
Minimum age since the run directory and report were last written. Defaults to 30 days.
#>
[CmdletBinding()]
param(
    [string[]] $Run = @(),
    [switch] $Apply,
    [ValidateRange(1, 3650)] [int] $KeepDays = 30
)

$ErrorActionPreference = 'Stop'
$repo = (Get-Item -LiteralPath (Split-Path -Parent $PSScriptRoot)).FullName
$acceptance = Join-Path $repo '.acceptance'
if ($Apply -and $Run.Count -eq 0) {
    throw 'Name the runs to move with -Run. Run without -Apply to list candidates.'
}

if (!(Test-Path -LiteralPath $acceptance -PathType Container)) {
    if ($Run.Count -gt 0) { throw 'No acceptance directory exists.' }
    return
}

$acceptanceDirectory = Get-Item -LiteralPath $acceptance -Force
if (($acceptanceDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
    throw "The acceptance directory is a reparse point. Check $acceptance manually."
}

$cutoff = (Get-Date).AddDays(-$KeepDays)
$candidates = @(foreach ($directory in Get-ChildItem -LiteralPath $acceptance -Directory -Force) {
    if (($directory.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 -or $directory.LastWriteTime -ge $cutoff) {
        continue
    }

    $report = Join-Path $directory.FullName 'report/report.json'
    if (Test-Path -LiteralPath $report -PathType Leaf) {
        $reportItem = Get-Item -LiteralPath $report
        if ($reportItem.LastWriteTime -lt $cutoff) { $directory }
    }
})

if ($Run.Count -gt 0) {
    foreach ($name in $Run) {
        if ($name -notmatch '^[a-zA-Z0-9][a-zA-Z0-9._-]*$' -or $name -notin $candidates.Name) {
            throw "Run '$name' is not an old completed acceptance run."
        }
    }

    $candidates = @($candidates | Where-Object Name -In $Run)
}

if ($candidates.Count -eq 0) {
    Write-Output 'No old completed acceptance runs found.'
    return
}

# Search tracked documentation once for all candidates and hold any runs with a citation.
$matchesInDocs = @($candidates.Name | git -C $repo grep -i -h -F -o -f - -- docs)
if ($LASTEXITCODE -gt 1) { throw 'Could not check repository citations.' }
$movable = @($candidates | Where-Object Name -NotIn $matchesInDocs)

if (!$Apply) {
    $movable | Sort-Object LastWriteTime | Select-Object Name, LastWriteTime
    return
}

if ($movable.Count -ne $candidates.Count) {
    throw 'At least one selected run is cited in the repository documentation.'
}

foreach ($directory in $movable) {
    $relative = ".acceptance/$($directory.Name)"
    $tracked = @(git -C $repo ls-files -- $relative)
    if ($LASTEXITCODE -ne 0 -or $tracked.Count -gt 0) {
        throw "Could not verify '$relative' contains no tracked files."
    }
}

$parent = (Get-Item -LiteralPath (Split-Path -Parent $repo)).FullName
$stamp = Get-Date -Format 'yyyyMMdd-HHmmssfff'
$destination = Join-Path $parent "$(Split-Path -Leaf $repo).acceptance-archive-$stamp"
$null = New-Item -ItemType Directory -Path $destination
foreach ($directory in $movable) {
    $target = Join-Path $destination $directory.Name
    [IO.Directory]::Move($directory.FullName, $target)
    Write-Output "$($directory.FullName) -> $target"
}
