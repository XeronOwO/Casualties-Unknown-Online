#Requires -Version 7.0

<#
.SYNOPSIS
Write a local JSON summary of CUO network windows without copying log text.
.DESCRIPTION
Read one client's latest.log or a rotated .log.gz directly. Select local log
times from From (inclusive) to Until (exclusive). Peers are numbered within
this file. Payloads outside the logged top ten are unknown. No upload occurs.
.EXAMPLE
./tools/export-cadence.ps1 -Path ./latest.log -Role Guest -OutputPath ./guest.json
#>
[CmdletBinding()]
param(
    [string]$Path,
    [ValidateSet('Host', 'Guest')][string]$Role,
    [string]$OutputPath,
    [datetime]$From = [datetime]::MinValue,
    [datetime]$Until = [datetime]::MaxValue,
    [Alias('h')][switch]$Help
)

$ErrorActionPreference = 'Stop'
if ($Help -or $Path -eq '--help') {
    Get-Help $PSCommandPath -Full
    return
}
if (!$Path -or !$Role -or !$OutputPath -or $From -ge $Until) {
    throw 'Provide -Path, -Role Host|Guest and -OutputPath, with From earlier than Until.'
}

$peers = @{}
function Get-CuoPeerNumber([string]$Id) {
    if (!$peers.ContainsKey($Id)) {
        $peers[$Id] = $peers.Count + 1
    }
    return $peers[$Id]
}

# NetworkTrafficWindowLog ranks traffic across all peers. The payload list
# does not assign bytes to individual peers or report every stream.
$totals = [regex]'^send (\d+)f/(\d+)B\((\d+)B/s\)(?: fail (\d+)f/(\d+)B)?; recv (\d+)f/(\d+)B\((\d+)B/s\)'
$byPeer = [regex]'(\d+) send=(\d+)B/(\d+)f recv=(\d+)B/(\d+)f(?: fail(\d+)f/(\d+)B)?'
$message = [regex]'(Send|Receive) (FluidRegion|LimbStateEvent)=(\d+)B'
$payload = [regex]'(Send|Receive) (PlayerStateStream|FluidRegionDiff|FluidRegionFull)=(\d+)B/(\d+)f p50=(\d+)B p95=(\d+)B(?: fail=(\d+)f/(\d+)B)?'

function Read-CuoWindow([string]$Text, [long]$Offset) {
    $m = $totals.Match($Text)
    if (!$m.Success) {
        throw 'Unsupported network traffic line. Check the CUO build.'
    }
    $t = $m.Groups
    $links = foreach ($entry in $byPeer.Matches($Text)) {
        $g = $entry.Groups
        [ordered]@{
            peer = Get-CuoPeerNumber $g[1].Value
            sentBytes = [long]$g[2].Value
            sentCount = [long]$g[3].Value
            receivedBytes = [long]$g[4].Value
            receivedCount = [long]$g[5].Value
            failedCount = [long]$g[6].Value
            failedBytes = [long]$g[7].Value
        }
    }
    # Only the sender knows the region kind. The message total and the
    # sender's payload breakdown overlap, so keep them separate.
    $messages = foreach ($entry in $message.Matches($Text)) {
        [ordered]@{
            direction = $entry.Groups[1].Value
            message = $entry.Groups[2].Value
            bytes = [long]$entry.Groups[3].Value
        }
    }
    $families = foreach ($entry in $payload.Matches($Text)) {
        $g = $entry.Groups
        [ordered]@{
            direction = $g[1].Value
            stream = $g[2].Value
            bytes = [long]$g[3].Value
            count = [long]$g[4].Value
            p50Bytes = [long]$g[5].Value
            p95Bytes = [long]$g[6].Value
            failedCount = [long]$g[7].Value
            failedBytes = [long]$g[8].Value
        }
    }
    return [ordered]@{
        offsetMs = $Offset
        sentCount = [long]$t[1].Value
        sentBytes = [long]$t[2].Value
        sentBytesPerSecond = [long]$t[3].Value
        failedCount = [long]$t[4].Value
        failedBytes = [long]$t[5].Value
        receivedCount = [long]$t[6].Value
        receivedBytes = [long]$t[7].Value
        receivedBytesPerSecond = [long]$t[8].Value
        peers = @($links)
        messages = @($messages)
        payloads = @($families)
    }
}

$windows = [Collections.Generic.List[object]]::new()
$health = [Collections.Generic.List[object]]::new()
$pump = [Collections.Generic.List[object]]::new()
$origin = $From
$prefix = '^\[(\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3})\] \[INF\] \[CasualtiesUnknownOnline\.Runtime\.'
$header = [regex]($prefix + '(?:Session\.NetworkTraffic\.NetworkTrafficMonitor\] \[(NetworkTraffic|NetworkHealth)\]|Diagnostics\.LatencyInstrumentation\] \[(Latency)\]) (.+)$')
$link = [regex]'peer=(\d+) rtt=([\d.]+)ms avg=([\d.]+)ms jitter=([\d.]+)ms loss=([\d.]+)% \((\d+)ok/(\d+)lost\)'
$timing = [regex]'^Frame: calls=(\d+) total=([\d.]+)ms avg=([\d.]+)ms max=([\d.]+)ms slow=(\d+)$'

$file = Get-Item -LiteralPath $Path
$reader = $null
$stream = [IO.File]::Open($file.FullName, 'Open', 'Read', 'ReadWrite')
try {
    if ($file.Name.EndsWith('.gz', [StringComparison]::OrdinalIgnoreCase)) {
        $stream = [IO.Compression.GZipStream]::new($stream, [IO.Compression.CompressionMode]::Decompress)
    }
    $reader = [IO.StreamReader]::new($stream, [Text.Encoding]::UTF8)
    while ($null -ne ($line = $reader.ReadLine())) {
        $m = $header.Match($line)
        if (!$m.Success) {
            continue
        }
        $timestamp = [datetime]::ParseExact($m.Groups[1].Value, 'yyyy-MM-dd HH:mm:ss.fff', [Globalization.CultureInfo]::InvariantCulture)
        if ($timestamp -lt $From -or $timestamp -ge $Until) {
            continue
        }
        $text = $m.Groups[4].Value
        if ($m.Groups[3].Success -and !$timing.IsMatch($text)) {
            continue
        }
        if ($origin -eq [datetime]::MinValue) {
            $origin = $timestamp
        }
        $offset = [long]($timestamp - $origin).TotalMilliseconds
        if ($m.Groups[2].Value -eq 'NetworkTraffic') {
            $windows.Add((Read-CuoWindow $text $offset))
        } elseif ($m.Groups[2].Value -eq 'NetworkHealth') {
            foreach ($entry in $link.Matches($text)) {
                $g = $entry.Groups
                $health.Add([ordered]@{
                    offsetMs = $offset
                    peer = Get-CuoPeerNumber $g[1].Value
                    rttMs = [double]$g[2].Value
                    averageMs = [double]$g[3].Value
                    jitterMs = [double]$g[4].Value
                    probeLossPercent = [double]$g[5].Value
                    completed = [long]$g[6].Value
                    lost = [long]$g[7].Value
                })
            }
        } else {
            $g = $timing.Match($text).Groups
            $pump.Add([ordered]@{
                offsetMs = $offset
                calls = [long]$g[1].Value
                totalMs = [double]$g[2].Value
                averageMs = [double]$g[3].Value
                maxMs = [double]$g[4].Value
                slow = [long]$g[5].Value
            })
        }
    }
} finally {
    if ($null -ne $reader) {
        $reader.Dispose()
    }
    $stream.Dispose()
}
if (!$windows.Count) {
    throw 'No traffic windows in the selected CUO log and time range.'
}

$summary = [ordered]@{ role = $Role; windows = $windows; health = $health; pump = $pump }
$bytes = [Text.Encoding]::UTF8.GetBytes(($summary | ConvertTo-Json -Depth 6))
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputPath)
$output = [IO.File]::Open($destination, 'CreateNew', 'Write', 'None')
try {
    $output.Write($bytes, 0, $bytes.Length)
} finally {
    $output.Dispose()
}
"Exported $($windows.Count) traffic windows, $($health.Count) peer samples and $($pump.Count) update summaries."
