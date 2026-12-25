#Requires -Version 7.0

<#
.SYNOPSIS
Check local network timing exports without launching the game.
#>
[CmdletBinding()]
param([Alias('h')][switch]$Help, [ValidateSet('--help')][string]$Argument)

$ErrorActionPreference = 'Stop'
if ($Help -or $Argument) {
    Get-Help $PSCommandPath -Full
    return
}

. (Join-Path $PSScriptRoot 'scratch.ps1')
$tool = Join-Path $PSScriptRoot 'export-cadence.ps1'

Invoke-CuoScratch 'cadence-export' {
    param($dir)

    $log = Join-Path $dir 'private-session.log'
    $network = '[INF] [CasualtiesUnknownOnline.Runtime.Session.NetworkTraffic.NetworkTrafficMonitor]'
    $pump = '[INF] [CasualtiesUnknownOnline.Runtime.Diagnostics.LatencyInstrumentation]'
    $single = '[NetworkTraffic] send 1f/20B(2B/s); recv 0f/0B(0B/s)'
    $traffic = '[NetworkTraffic] send 5f/500B(50B/s) fail 1f/30B; recv 3f/90B(9B/s); ' +
        'peers: 998877 send=400B/4f recv=90B/3f fail1f/30B, 554433 send=100B/1f recv=0B/0f; ' +
        'top: Send FluidRegion=400B, Receive LimbStateEvent=90B, Send PrivateChat=101B; ' +
        'payloads: Receive PlayerStateStream=90B/3f p50=25B p95=40B, ' +
        'Send FluidRegionDiff=400B/4f p50=85B p95=130B fail=1f/30B, Send UnknownSecret=100B/1f p50=100B p95=100B'
    @(
        "[2026-12-20 12:00:00.000] $network $single"
        "[2026-12-20 12:00:04.000] [INF] [Chat] secret user 192.0.2.5 $network $single"
        "[2026-12-20 12:00:10.100] $network $traffic"
        "[2026-12-20 12:00:10.105] $network [NetworkHealth] peer=554433 rtt=12.5ms avg=13.1ms jitter=2.3ms loss=5.0% (19ok/1lost)"
        "[2026-12-20 12:00:11.600] $pump [Latency] Frame: calls=60 total=72.00ms avg=1.20ms max=26.00ms slow=1"
        "[2026-12-20 12:00:20.000] $network $single"
    ) | Set-Content -LiteralPath $log -Encoding utf8
    $original = (Get-FileHash -LiteralPath $log).Hash
    $gzip = [IO.Compression.GZipStream]::new([IO.File]::Create("$log.gz"), [IO.Compression.CompressionMode]::Compress)
    try {
        $gzip.Write([IO.File]::ReadAllBytes($log))
    } finally {
        $gzip.Dispose()
    }

    foreach ($source in $log, "$log.gz") {
        $out = "$source.json"
        $params = @{
            Path = $source
            Role = 'Guest'
            OutputPath = $out
            From = [datetime]'2026-12-20T12:00:01'
            Until = [datetime]'2026-12-20T12:00:20'
        }
        $null = & $tool @params
        $json = Get-Content -LiteralPath $out -Raw
        if ($json -match '998877|554433|secret|PrivateChat|192\.0\.2\.5|2026-12|private-session|UnknownSecret') {
            throw 'The result includes text or identifiers outside the allowed fields.'
        }
        $data = $json | ConvertFrom-Json
        $window = $data.windows[0]
        if ($data.role -ne 'Guest' -or $data.windows.Count -ne 1 -or $window.offsetMs -ne 9100 -or
            $window.sentBytes -ne 500 -or $window.receivedBytes -ne 90 -or $window.failedBytes -ne 30 -or
            $window.peers.Count -ne 2 -or $window.peers[0].failedCount -ne 1 -or
            $window.messages.Count -ne 2 -or $window.messages[0].bytes -ne 400 -or
            $window.messages[1].message -ne 'LimbStateEvent' -or $window.messages[1].direction -ne 'Receive' -or
            $window.payloads.Count -ne 2 -or $window.payloads[0].count -ne 3 -or $window.payloads[1].failedBytes -ne 30 -or
            $data.health[0].peer -ne $window.peers[1].peer -or $data.health[0].rttMs -ne 12.5 -or
            $data.pump[0].maxMs -ne 26 -or $data.pump[0].slow -ne 1) {
            throw 'Wrong time range, direction, peer mapping or measurement.'
        }
        $refused = $false
        try {
            $null = & $tool @params
        } catch [IO.IOException] {
            $refused = $true
        }
        if (!$refused -or $json -cne (Get-Content -LiteralPath $out -Raw)) {
            throw 'Existing output must stay unchanged.'
        }
    }

    $whole = Join-Path $dir 'whole.json'
    $null = & $tool -Path $log -Role Host -OutputPath $whole
    $capture = Get-Content -LiteralPath $whole -Raw | ConvertFrom-Json
    if ($capture.windows.Count -ne 3 -or $capture.windows[0].payloads.Count -ne 0 -or
        $capture.windows[0].offsetMs -ne 0 -or $capture.windows[-1].offsetMs -ne 20000) {
        throw 'Missing families must stay absent, and time must be relative.'
    }
    $empty = Join-Path $dir 'empty.json'
    $rejected = $false
    try {
        $null = & $tool -Path $log -Role Host -OutputPath $empty -From ([datetime]'2026-12-21')
    } catch {
        $rejected = $_.Exception.Message -match 'No traffic windows'
    }
    if (!$rejected -or (Test-Path -LiteralPath $empty) -or $original -ne (Get-FileHash -LiteralPath $log).Hash) {
        throw 'Empty selection or source preservation failed.'
    }
    'PASS - plain and archived logs, selection, privacy, counts, aliases and file safety'
}
