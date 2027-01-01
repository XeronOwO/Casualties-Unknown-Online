#requires -Version 7.0
<#
.SYNOPSIS
    Reconcile warnings and errors from one playtest client without printing their payloads.
.DESCRIPTION
    Supply the same run's CUO latest.log (or its gzip or ZIP) and BepInEx LogOutput.log.
    Count complete records including stack frames. Match each copy once, even for repeated
    identical failures. Inspect unmatched records locally by line number. This inventory
    cannot establish that the inputs are contemporaneous or diagnose the underlying events.
#>
param(
    [Parameter(Mandatory)][string]$CuoLog,
    [Parameter(Mandatory)][string]$LoaderLog
)

$ErrorActionPreference = 'Stop'

function Read-PlaytestDiagnostics([IO.TextReader]$Reader, [switch]$Loader) {
    $header = if ($Loader) {
        [regex]'^\[(?<level>[A-Za-z]+)\s*:\s*(?<source>.+?)\s*\] (?<text>.*)$'
    } else {
        [regex]'^\[\d{4}-\d\d-\d\d [\d:.]+\] \[(?<level>\w+)\] (?<text>.*)$'
    }
    $lineNumber = 0
    $headers = 0
    $record = $null
    $buffer = [Text.StringBuilder]::new()
    while ($null -ne ($line = $Reader.ReadLine())) {
        $lineNumber++
        $entry = $header.Match($line)
        if (!$entry.Success) {
            if ($record) {
                [void]$buffer.Append("`n").Append($line)
            }
            continue
        }
        $headers++
        if ($record) {
            $record.Text = $buffer.ToString().TrimEnd("`n")
            $record
            $record = $null
            [void]$buffer.Clear()
        }
        $level = switch -Regex ($entry.Groups['level'].Value) {
            '^(WRN|Warn|Warning)$' { 'Warning' }
            '^(ERR|Error|Exception)$' { 'Error' }
            '^(FTL|Fatal|Crit|Critical)$' { 'Fatal' }
        }
        if ($level) {
            $record = [pscustomobject]@{
                Level = $level
                Line = $lineNumber
                Text = ''
                FromCuo = !$Loader -or $entry.Groups['source'].Value -ceq 'Casualties Unknown: Online'
            }
            [void]$buffer.Append($entry.Groups['text'].Value)
        }
    }
    if ($record) {
        $record.Text = $buffer.ToString().TrimEnd("`n")
        $record
    }
    if (!$headers) {
        throw 'No recognizable log headers. Check the input format and the selected session.'
    }
}

function Read-PlaytestStream([string]$Path, [switch]$Loader) {
    $file = Get-Item -LiteralPath $Path
    $archive = $stream = $reader = $null
    try {
        switch ($file.Extension) {
            '.zip' {
                $archive = [IO.Compression.ZipFile]::OpenRead($file.FullName)
                $name = if ($Loader) { 'LogOutput.log' } else { 'latest.log' }
                $entries = @($archive.Entries | Where-Object Name -eq $name)
                if ($entries.Count -ne 1) {
                    throw "Expected exactly one $name entry in the archive."
                }
                $stream = $entries[0].Open()
            }
            '.gz' {
                $stream = [IO.Compression.GZipStream]::new($file.OpenRead(), [IO.Compression.CompressionMode]::Decompress)
            }
            default { $stream = $file.OpenRead() }
        }
        $reader = [IO.StreamReader]::new($stream)
        Read-PlaytestDiagnostics $reader -Loader:$Loader
    } finally {
        if ($reader) { $reader.Dispose() }
        if ($stream) { $stream.Dispose() }
        if ($archive) { $archive.Dispose() }
    }
}

$cuo = @(Read-PlaytestStream $CuoLog)
$loader = @(Read-PlaytestStream $LoaderLog -Loader)
foreach ($level in 'Warning', 'Error', 'Fatal') {
    $pending = [Collections.Generic.Dictionary[string, Collections.Generic.Queue[int]]]::new([StringComparer]::Ordinal)
    $matched = 0
    $unmatched = [Collections.Generic.List[int]]::new()
    foreach ($item in $cuo) {
        if ($item.Level -ne $level) { continue }
        if (!$pending.ContainsKey($item.Text)) {
            $pending.Add($item.Text, [Collections.Generic.Queue[int]]::new())
        }
        $pending[$item.Text].Enqueue($item.Line)
    }
    foreach ($item in $loader) {
        if ($item.Level -ne $level) { continue }
        if ($item.FromCuo -and $pending.ContainsKey($item.Text) -and $pending[$item.Text].Count) {
            [void]$pending[$item.Text].Dequeue()
            $matched++
        } else {
            $unmatched.Add($item.Line)
        }
    }
    $remaining = @($pending.Values | ForEach-Object { $_.ToArray() } | Sort-Object)
    [pscustomobject]@{
        Level = $level
        Cuo = $matched + $remaining.Count
        Loader = $matched + $unmatched.Count
        Matched = $matched
        CuoOnlyLines = $remaining
        LoaderOnlyLines = $unmatched.ToArray()
    }
}
