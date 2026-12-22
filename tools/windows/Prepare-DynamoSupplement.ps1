param(
    [Parameter(Mandatory)][string]$Source,
    [switch]$FieldDependenciesOnly,
    [string]$Output = (Join-Path $env:LOCALAPPDATA 'EmeraldForge\m3\owner-input')
)

$ErrorActionPreference = 'Stop'
$sourceRoot = (Resolve-Path -LiteralPath $Source).Path
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$python = Get-Command python.exe -CommandType Application -ErrorAction SilentlyContinue |
    Where-Object Source -NotLike '*\Microsoft\WindowsApps\*' | Select-Object -First 1 -ExpandProperty Source
if (!$python) {
    $python = Get-ChildItem (Join-Path $env:LOCALAPPDATA 'Programs\Python\Python3*\python.exe') -File -ErrorAction SilentlyContinue |
        Sort-Object { $_.VersionInfo.ProductMajorPart }, { $_.VersionInfo.ProductMinorPart } -Descending |
        Select-Object -First 1 -ExpandProperty FullName
}
if (!$python) { throw 'Install Python 3 or add python.exe to PATH.' }

$dependencies = @(
    'data/text/trainers.inc', 'src/battle_setup.c', 'src/data/trainers.party', 'src/data/wild_encounters.json',
    'data/scripts', 'include/constants', 'include/config/overworld.h', 'src/item_ball.c',
    'src/data/object_events', 'graphics/object_events'
)
$selection = @()
if ($FieldDependenciesOnly) {
    $selection = @('--map', 'MauvilleCity_Gym')
    $dependencies = @('src/field_specials.c', 'src/bike.c',
        'data/tilesets/secondary/mauville_gym/anim/electric_gates')
}
$extra = foreach ($dependency in $dependencies) { '--extra'; $dependency }
& $python -B (Join-Path $repo 'tools/forge/package_local_maps.py') --source $sourceRoot `
    --inventory (Join-Path $repo 'docs/development/dynamo-resources.md') --output $Output --include-sources @selection @extra
if ($LASTEXITCODE -ne 0) { throw "Packaging failed. Review $Output\report.json." }
Get-ChildItem -LiteralPath (Join-Path $Output 'zip') -Filter '*.zip' -File | Select-Object -ExpandProperty FullName
