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
$python = Get-Command python.exe -CommandType Application -ErrorAction SilentlyContinue |
    Where-Object { $_.Source -notlike '*\Microsoft\WindowsApps\*' } |
    Select-Object -First 1 -ExpandProperty Source
if (!$python) {
    $installations = Join-Path $env:LOCALAPPDATA 'Programs/Python'
    $python = Get-ChildItem -Path (Join-Path $installations 'Python3*\python.exe') -File -ErrorAction SilentlyContinue |
        Sort-Object { $_.VersionInfo.ProductMajorPart }, { $_.VersionInfo.ProductMinorPart }, { $_.VersionInfo.ProductBuildPart } -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}
$pythonArgs = @('-B')
if (!$python) {
    $python = Get-Command py.exe -CommandType Application -ErrorAction SilentlyContinue |
        Select-Object -First 1 -ExpandProperty Source
    $launcher = Join-Path $env:LOCALAPPDATA 'Programs/Python/Launcher/py.exe'
    if (!$python -and (Test-Path -LiteralPath $launcher -PathType Leaf)) { $python = $launcher }
    $pythonArgs = @('-3', '-B')
}
if (!$python) { throw 'Python 3 is required. No installation or launcher was found.' }
& $python @pythonArgs $packageScript --source $sourceRoot --output $Output --map GraniteCave_B2F --include-sources --extra $asset
if ($LASTEXITCODE -ne 0) {
    throw "Packaging did not complete. Review $Output/report.json."
}
Get-ChildItem -LiteralPath (Join-Path $Output 'zip') -Filter '*.zip' -File |
    Select-Object -ExpandProperty FullName
