# Read the retail assembly without executing it. Emit details only on request.
[CmdletBinding()]
param(
    [string]$Area,
    [string]$Ticket,
    [string]$Assembly = "$PSScriptRoot/../references/Assembly-CSharp.dll",
    [ValidateSet('Debug', 'Release')][string]$Configuration = 'Release',
    [switch]$RequireComplete
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if (!$Ticket) {
    $matchesFound = @(Get-ChildItem "$PSScriptRoot/../docs/backlog/*/native-code-parity.md" -File)
    if ($matchesFound.Count -ne 1) {
        throw 'Expected one native code parity ticket.'
    }
    $Ticket = $matchesFound[0].FullName
}
$record = Get-Content -LiteralPath $Ticket -Raw
if ($record -cnotmatch 'Assembly-CSharp SHA-256 `([A-Fa-f0-9]{64})`' -or
    $Matches[1] -ne (Get-FileHash -LiteralPath $Assembly -Algorithm SHA256).Hash) {
    throw 'The assembly does not match the reviewed build. Review the build change before reusing these decisions.'
}
$owners = [Collections.Generic.Dictionary[string, string]]::new([StringComparer]::Ordinal)
$areas = [ordered]@{}
foreach ($line in $record -split '\r?\n') {
    if ($line -cnotmatch '^- \[([ x])\] (\d\d) (\w+) — `([^`]+)`$') {
        continue
    }
    $id = $Matches[2]
    $done = $Matches[1] -ceq 'x'
    $name = $Matches[3]
    $roots = $Matches[4].Split(' ')
    if ($areas.Contains($id)) {
        throw "Duplicate area $id"
    }
    if ($done -and $record -cnotmatch "(?m)^### $id $name\r?\n\r?\n[A-Z]") {
        throw "Missing finding for $id $name"
    }
    $areas[$id] = [pscustomobject]@{
        Id = $id
        Area = $name
        Reviewed = $done
        Roots = $roots.Count
        Types = 0
        Fields = 0
        Methods = 0
        Bodies = 0
        Instructions = 0
    }
    foreach ($root in $roots) {
        if (!$owners.TryAdd($root, $id)) {
            throw "Duplicate native root $root"
        }
    }
}
if ($Area -and $Area -ne 'all' -and !$areas.Contains($Area)) {
    throw "Unknown area $Area"
}
Add-Type -Path "$PSScriptRoot/CasualtiesUnknownOnline.ContractTool/bin/$Configuration/net10.0/Mono.Cecil.dll"
$module = [Mono.Cecil.ModuleDefinition]::ReadModule((Resolve-Path -LiteralPath $Assembly).Path)
try {
    foreach ($root in $module.Types) {
        if (!$owners.ContainsKey($root.FullName)) {
            throw "Unassigned native root $($root.FullName)"
        }
    }
    foreach ($root in $owners.Keys) {
        if (!$module.GetType($root)) {
            throw "Missing native root $root"
        }
    }

    foreach ($type in $module.GetTypes()) {
        $root = $type
        while ($root.IsNested) {
            $root = $root.DeclaringType
        }
        $row = $areas[$owners[$root.FullName]]
        $row.Types++
        $row.Fields += $type.Fields.Count
        foreach ($method in $type.Methods) {
            $row.Methods++
            $count = 0
            if ($method.HasBody) {
                $row.Bodies++
                $count = $method.Body.Instructions.Count
                $row.Instructions += $count
            }
            if (!$Area -or ($Area -ne 'all' -and $Area -ne $row.Id)) {
                continue
            }
            $calls = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            $writes = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            $reads = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
            if ($method.HasBody) {
                foreach ($instruction in $method.Body.Instructions) {
                    $operand = $instruction.Operand
                    if ($operand -is [Mono.Cecil.MethodReference]) {
                        [void]$calls.Add($operand.DeclaringType.Name + '.' + $operand.Name)
                    }
                    elseif ($operand -is [Mono.Cecil.FieldReference]) {
                        $field = $operand.DeclaringType.Name + '.' + $operand.Name
                        if ($instruction.OpCode.Name -in 'stfld', 'stsfld', 'ldflda', 'ldsflda') {
                            # A managed address is a potential write.
                            [void]$writes.Add($field)
                        }
                        else {
                            [void]$reads.Add($field)
                        }
                    }
                }
            }
            [pscustomobject]@{
                Area = $row.Id
                Token = $method.MetadataToken.ToInt32().ToString('X8')
                Method = $method.FullName
                Instructions = $count
                WritesOrAddresses = $writes -join ' '
                Reads = $reads -join ' '
                CallsOrReferences = $calls -join ' '
            }
        }
    }
    if (!$Area) {
        $areas.Values
    }
    if ($RequireComplete -and @($areas.Values | Where-Object { !$_.Reviewed }).Count) {
        throw 'Unreviewed areas remain.'
    }
}
finally {
    $module.Dispose()
}
