# PowerShell 7. Read-only verification against the 0.6.5 manifests.
[CmdletBinding(DefaultParameterSetName='Build')]
param(
    [Parameter(ParameterSetName='Build')]
    [string] $Dll = (Join-Path $PSScriptRoot 'artifacts/Muelsyse.dll'),
    [Parameter(Mandatory, ParameterSetName='Package')]
    [string] $Package,
    [Parameter(Mandatory, ParameterSetName='References')]
    [string] $Game,
    [Parameter(Mandatory, ParameterSetName='References')]
    [string] $HarmonyDll
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$mode = $PSCmdlet.ParameterSetName
$manifest = if ($mode -eq 'References') { 'REFERENCES.txt' } else { 'SHA256SUMS.txt' }
$lines = Get-Content -LiteralPath (Join-Path $PSScriptRoot "Checksums/0.6.5/$manifest") -Encoding utf8
$expected = @{}
$failures = 0
foreach ($line in $lines) {
    if ($line -cnotmatch '^([a-f0-9]{64})  ([^\\:]+)$') { throw 'Invalid manifest format.' }
    $hash, $name = $Matches[1], $Matches[2]
    if ($name.StartsWith('/') -or $name.Split('/') -contains '..' -or $expected.ContainsKey($name)) {
        throw 'Invalid manifest path.'
    }
    $expected[$name] = $hash
}
$count = if ($mode -eq 'References') { 4 } else { 396 }
if ($expected.Count -ne $count) { throw 'Incomplete manifest.' }
$main = '1.7/Assemblies/Muelsyse.dll'
if ($mode -eq 'Build') {
    $expected = @{ $main = $expected[$main] }
}
if ($mode -eq 'Package') {
    $root = Get-Item -LiteralPath $Package
    if (!$root.PSIsContainer) { throw 'Choose the folder containing About and 1.7.' }
    foreach ($entry in Get-ChildItem -LiteralPath $root.FullName -Recurse -Force) {
        $rel = [IO.Path]::GetRelativePath($root.FullName, $entry.FullName).Replace('\','/')
        if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Unexpected link $rel" }
        if (!$entry.PSIsContainer -and !$expected.ContainsKey($rel)) {
            Write-Warning "Unexpected file $rel"
            $failures++
        }
    }
}
foreach ($key in $expected.Keys) {
    $file = switch ($mode) {
        'Build' { $Dll }
        'Package' { Join-Path $Package $key }
        'References' { if ($key -eq '0Harmony.dll') { $HarmonyDll } else { Join-Path $Game $key } }
    }
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) {
        Write-Warning "Missing $key"
        $failures++
    } elseif ((Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash -ne $expected[$key]) {
        Write-Warning "Mismatch $key"
        $failures++
    }
}
if ($failures -gt 0) { throw "$failures differences. Check the version and input paths." }
Write-Output "0.6.5 $mode OK ($($expected.Count) files)"
