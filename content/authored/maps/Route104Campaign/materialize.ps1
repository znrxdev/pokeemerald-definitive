[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SourceBundle,
    [string]$ForgeCliProject
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path
$sourceRoot = (Resolve-Path $SourceBundle).Path
$mapImporter = Join-Path $repoRoot 'tools\Emerald.MapImport.Cli\Emerald.MapImport.Cli.csproj'
if ([string]::IsNullOrWhiteSpace($ForgeCliProject)) {
    $ForgeCliProject = Join-Path $repoRoot 'tools\Emerald.Forge.Cli\Emerald.Forge.Cli.csproj'
}
$ForgeCliProject = (Resolve-Path $ForgeCliProject).Path
if (-not (Test-Path -LiteralPath $mapImporter -PathType Leaf)) {
    throw "Map importer project not found: $mapImporter"
}

$maps = @(
    'Route104',
    'PetalburgWoods',
    'Route104_MrBrineysHouse',
    'Route104_PrettyPetalFlowerShop'
)
$stagingRoot = Join-Path $repoRoot ('.artifacts\route104-materialize-' + [Guid]::NewGuid().ToString('N'))
$catalog = Join-Path $stagingRoot 'catalog'
$stagedProject = Join-Path $stagingRoot 'native-project'
$importedDirectory = Join-Path $catalog 'Imported'

function Invoke-Dotnet([string[]]$Arguments) {
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet exited with code $LASTEXITCODE"
    }
}

try {
    New-Item -ItemType Directory -Path $importedDirectory -Force | Out-Null
    foreach ($map in $maps) {
        $mapOutput = Join-Path $importedDirectory $map
        Invoke-Dotnet @(
            'run', '--project', $mapImporter, '--',
            $sourceRoot, $map, $mapOutput, '--timed-source-animations'
        )
    }

    Set-Content -LiteralPath (Join-Path $catalog 'WorldMaps.json') `
        -Value (ConvertTo-Json -InputObject $maps -Compress) -Encoding utf8

    $forgeArguments = @('run', '--project', $ForgeCliProject, '--', 'project', 'import-legacy')
    $forgeArguments += $maps
    $forgeArguments += @('--legacy', $catalog, '--output', $stagedProject)
    Invoke-Dotnet $forgeArguments

    $authoredProject = Join-Path $PSScriptRoot 'project.json'
    $authored = Get-Content -LiteralPath $authoredProject -Raw | ConvertFrom-Json
    $generated = Get-Content -LiteralPath (Join-Path $stagedProject 'project.json') -Raw | ConvertFrom-Json
    if ($authored.maps.Count -ne $generated.maps.Count) {
        throw 'The authored and regenerated map counts differ.'
    }
    foreach ($authoredMap in $authored.maps) {
        $generatedMap = $generated.maps | Where-Object { $_.id -eq $authoredMap.id } | Select-Object -First 1
        if ($null -eq $generatedMap -or
            $generatedMap.width -ne $authoredMap.width -or
            $generatedMap.height -ne $authoredMap.height -or
            $generatedMap.terrain.Count -ne $authoredMap.terrain.Count) {
            throw "The authored geometry differs for $($authoredMap.id)."
        }
    }

    $materialized = 0
    foreach ($asset in Get-ChildItem -LiteralPath $stagedProject -Filter '*.png' -File) {
        $destination = Join-Path $PSScriptRoot $asset.Name
        if (Test-Path -LiteralPath $destination -PathType Leaf) {
            $existingHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
            $assetHash = (Get-FileHash -LiteralPath $asset.FullName -Algorithm SHA256).Hash
            if ($existingHash -ne $assetHash) {
                throw "Existing local atlas differs from regenerated artwork: $destination"
            }
            continue
        }

        Copy-Item -LiteralPath $asset.FullName -Destination $destination
        $materialized++
    }

    Write-Output "Materialized $materialized local atlas image(s) in $PSScriptRoot."
}
finally {
    if (Test-Path -LiteralPath $stagingRoot) {
        Remove-Item -LiteralPath $stagingRoot -Recurse -Force
    }
}
