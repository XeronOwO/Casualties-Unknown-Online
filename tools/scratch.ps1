# Only disposable inputs and outputs belong here. Keep diagnostic evidence outside the scratch directory.
function Invoke-CuoScratch([ValidatePattern('^[a-z0-9-]+$')][string]$Purpose, [scriptblock]$Action) {
    $base = [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())
    $parent = Get-Item -LiteralPath $base -Force -ErrorAction Stop
    $name = "cuo-$Purpose-$([guid]::NewGuid().ToString('N'))"
    $path = Join-Path $parent.FullName $name
    $created = New-Item -ItemType Directory -Path $path -ErrorAction Stop
    try {
        & $Action $created.FullName
    } finally {
        $current = Get-Item -LiteralPath $path -Force -ErrorAction Stop
        if ($current.FullName -ne $created.FullName -or $current.Parent.FullName -ne $parent.FullName -or
            $current.Attributes -band [IO.FileAttributes]::ReparsePoint -or
            (Get-ChildItem -LiteralPath $path -Recurse -Force -Attributes ReparsePoint -ErrorAction Stop)) {
            throw "Refusing to clean a redirected scratch directory: $path"
        }
        $current.Delete($true)
    }
}
