# Run after validating the installed products. Pending holds the displaced installations.
[CmdletBinding(SupportsShouldProcess)]
param()
$ErrorActionPreference = 'Stop'
$root = (Get-Item -LiteralPath (Join-Path $PSScriptRoot '../../.artifacts') -Force).FullName
$pending = Join-Path $root 'pending-distributions'
$rollback = Join-Path $root 'rollback'

function Assert-LocalDirectory([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force
    if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $item.FullName -ne $Path -or (Resolve-Path -LiteralPath $Path).Path -ne $Path) {
        throw "Unsafe deployment path $Path"
    }
}

function Get-DistributionDigest([string]$Path, [string]$Executable) {
    Assert-LocalDirectory $Path
    if (!(Test-Path -LiteralPath (Join-Path $Path $Executable) -PathType Leaf)) {
        throw "Incomplete distribution $Path"
    }
    $lines = foreach ($entry in Get-ChildItem -LiteralPath $Path -Force -Recurse | Sort-Object FullName) {
        if (($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            $entry.Name -match '^(project\.json|gamesave.*\.json|frontend.*\.json|.*\.sav|\.git|saves|preferences)$') {
            throw "Review protected or linked entry $($entry.FullName)"
        }
        if (!$entry.PSIsContainer) {
            $entry.FullName.Substring($Path.Length) + ' ' + (Get-FileHash -LiteralPath $entry.FullName -Algorithm SHA256).Hash
        }
    }
    $sha = [Security.Cryptography.SHA256]::Create()
    try { [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join "`n")))) }
    finally { $sha.Dispose() }
}

function Assert-DeploymentIdle {
    $busy = Get-CimInstance Win32_Process | Where-Object {
        $_.ProcessId -ne $PID -and ($_.Name -match '^(PokemonEmeraldDefinitive|EmeraldForgeStudio|forge|Godot.*)\.exe$' -or
        $_.ExecutablePath -like "$root\*" -or $_.CommandLine -match '(pending-distributions|\.artifacts[\\/]rollback)')
    }
    if ($busy) { throw "Deployment in use by PID $($busy.ProcessId)" }
}

Assert-LocalDirectory $root
Assert-LocalDirectory $pending
Assert-DeploymentIdle
if (Test-Path -LiteralPath $rollback) { Assert-LocalDirectory $rollback }
$products = @{game='PokemonEmeraldDefinitive.exe'; studio='EmeraldForgeStudio.exe'}
$plan = foreach ($source in Get-ChildItem -LiteralPath $pending -Force) {
    $name = $source.Name
    if (!$products.ContainsKey($name)) { throw "Unexpected product $name" }
    $destination = Join-Path $rollback $name
    $stamp = Join-Path $rollback "$name.sha256"
    $digest = Get-DistributionDigest $source.FullName $products[$name]
    if (Test-Path -LiteralPath $destination) {
        $old = Get-DistributionDigest $destination $products[$name]
        if (((Get-Item -LiteralPath $stamp -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            $old -ne (Get-Content -LiteralPath $stamp -Raw).Trim()) { throw "Modified rollback $destination" }
    } elseif (Test-Path -LiteralPath $stamp) { throw "Orphan stamp $stamp" }
    [pscustomobject]@{ Source=$source.FullName; Target=$destination; Stamp=$stamp; Digest=$digest }
}
if (!$plan -or !$PSCmdlet.ShouldProcess($rollback, 'Rotate validated product backups')) { return }
Assert-DeploymentIdle
if (!(Test-Path -LiteralPath $rollback)) { New-Item -ItemType Directory -Path $rollback | Out-Null }
Assert-LocalDirectory $rollback
foreach ($product in $plan) {
    if (Test-Path -LiteralPath $product.Target) {
        Assert-LocalDirectory $product.Target
        Remove-Item -LiteralPath $product.Target -Recurse -Force
    }
    Assert-LocalDirectory $product.Source
    Move-Item -LiteralPath $product.Source -Destination $product.Target
    Set-Content -LiteralPath $product.Stamp -Value $product.Digest -Encoding ascii
}
Remove-Item -LiteralPath $pending
