param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string]$Output
)

$ErrorActionPreference = 'Stop'
$sourceRoot = (Resolve-Path -LiteralPath $Source).Path
if (!$Output) {
    $folder = Join-Path $env:LOCALAPPDATA 'EmeraldForge/m2-recheck'
    $Output = Join-Path $folder ('rock-source-' + [Guid]::NewGuid().ToString('N'))
}

$asset = 'graphics/object_events/pics/misc/breakable_rock.png'
if (!(Test-Path -LiteralPath (Join-Path $sourceRoot $asset) -PathType Leaf)) {
    throw "Required source file is missing: $asset"
}
$packageScript = Join-Path $PSScriptRoot '../forge/package_local_maps.py'
& python -B $packageScript --source $sourceRoot --output $Output --map GraniteCave_B2F --include-sources --extra $asset
if ($LASTEXITCODE -ne 0) {
    throw "Packaging did not complete. Review $Output/report.json."
}
Get-ChildItem -LiteralPath (Join-Path $Output 'zip') -Filter '*.zip' -File |
    Select-Object -ExpandProperty FullName
