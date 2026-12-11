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

function ConvertTo-ComparableJson([AllowNull()][object]$Value) {
    if ($null -eq $Value) {
        return 'null'
    }

    if ($Value -is [System.Collections.IDictionary]) {
        $members = @(
            foreach ($key in ($Value.Keys | Sort-Object -CaseSensitive)) {
                $keyJson = ConvertTo-Json -InputObject ([string]$key) -Compress
                $valueJson = ConvertTo-ComparableJson -Value $Value[$key]
                "${keyJson}:$valueJson"
            }
        )
        return '{' + ($members -join ',') + '}'
    }

    if ($Value -is [System.Management.Automation.PSCustomObject]) {
        $members = @(
            foreach ($property in ($Value.PSObject.Properties | Sort-Object -Property Name -CaseSensitive)) {
                $keyJson = ConvertTo-Json -InputObject $property.Name -Compress
                $valueJson = ConvertTo-ComparableJson -Value $property.Value
                "${keyJson}:$valueJson"
            }
        )
        return '{' + ($members -join ',') + '}'
    }

    if ($Value -is [System.Collections.IEnumerable] -and $Value -isnot [string]) {
        $members = @(
            foreach ($item in $Value) {
                ConvertTo-ComparableJson -Value $item
            }
        )
        return '[' + ($members -join ',') + ']'
    }

    return ConvertTo-Json -InputObject $Value -Compress
}

function Assert-ImportedValue([string]$Description, [object]$AuthoredValue, [object]$GeneratedValue) {
    if ((ConvertTo-ComparableJson -Value $AuthoredValue) -cne
        (ConvertTo-ComparableJson -Value $GeneratedValue)) {
        throw "The authored $Description differs from the regenerated source import."
    }
}

function Assert-ImportedCells(
    [string]$MapId,
    [string]$Field,
    [object[]]$AuthoredCells,
    [object[]]$GeneratedCells,
    [int]$Width,
    [int]$Height
) {
    $expectedCount = $Width * $Height
    if ($AuthoredCells.Count -ne $expectedCount -or $GeneratedCells.Count -ne $expectedCount) {
        throw "The authored or regenerated $Field cell count is not $expectedCount for $MapId."
    }

    for ($index = 0; $index -lt $AuthoredCells.Count; $index++) {
        if ((ConvertTo-ComparableJson -Value $AuthoredCells[$index]) -cne
            (ConvertTo-ComparableJson -Value $GeneratedCells[$index])) {
            $x = $index % $Width
            $y = [Math]::Floor($index / $Width)
            throw "The authored $Field differs from the regenerated source import for $MapId at cell ($x,$y)."
        }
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
    $authoredMapIds = @($authored.maps | ForEach-Object { $_.id })
    $generatedMapIds = @($generated.maps | ForEach-Object { $_.id })
    if ($authoredMapIds.Count -ne $generatedMapIds.Count -or
        @($authoredMapIds | Sort-Object -CaseSensitive -Unique).Count -ne $authoredMapIds.Count -or
        @($generatedMapIds | Sort-Object -CaseSensitive -Unique).Count -ne $generatedMapIds.Count) {
        throw 'The authored and regenerated map identities differ.'
    }

    $authoredTilesetIds = @($authored.tilesets | ForEach-Object { $_.id })
    $generatedTilesetIds = @($generated.tilesets | ForEach-Object { $_.id })
    if ($authoredTilesetIds.Count -ne $generatedTilesetIds.Count -or
        @($authoredTilesetIds | Sort-Object -CaseSensitive -Unique).Count -ne $authoredTilesetIds.Count -or
        @($generatedTilesetIds | Sort-Object -CaseSensitive -Unique).Count -ne $generatedTilesetIds.Count) {
        throw 'The authored and regenerated tileset resource sets differ.'
    }

    foreach ($authoredTileset in $authored.tilesets) {
        $generatedTileset = @($generated.tilesets | Where-Object { $_.id -ceq $authoredTileset.id })
        if ($generatedTileset.Count -ne 1) {
            throw "The regenerated project does not contain exactly one tileset '$($authoredTileset.id)'."
        }
        foreach ($field in @('image', 'provenance', 'tiles')) {
            Assert-ImportedValue "tileset '$($authoredTileset.id)' $field" `
                $authoredTileset.$field $generatedTileset[0].$field
        }
    }
    foreach ($authoredMap in $authored.maps) {
        $generatedMap = @($generated.maps | Where-Object { $_.id -ceq $authoredMap.id })
        if ($generatedMap.Count -ne 1) {
            throw "The regenerated project does not contain exactly one map '$($authoredMap.id)'."
        }
        $generatedMap = $generatedMap[0]

        # Compare importer-owned map data only; campaign actors and events are authored separately.
        foreach ($field in @('id', 'name', 'width', 'height', 'tileset', 'spawn', 'campaignMusic')) {
            Assert-ImportedValue "map '$($authoredMap.id)' $field" `
                $authoredMap.$field $generatedMap.$field
        }

        foreach ($field in @('terrain', 'elevations')) {
            Assert-ImportedCells $authoredMap.id $field $authoredMap.$field $generatedMap.$field `
                $authoredMap.width $authoredMap.height
        }

        if ($authoredMap.layers.Count -ne $generatedMap.layers.Count) {
            throw "The authored graphical layer count differs for $($authoredMap.id)."
        }
        for ($layerIndex = 0; $layerIndex -lt $authoredMap.layers.Count; $layerIndex++) {
            $authoredLayer = $authoredMap.layers[$layerIndex]
            $generatedLayer = $generatedMap.layers[$layerIndex]
            foreach ($field in @('id', 'foreground')) {
                Assert-ImportedValue "map '$($authoredMap.id)' layer $layerIndex $field" `
                    $authoredLayer.$field $generatedLayer.$field
            }
            Assert-ImportedCells $authoredMap.id "layer '$($authoredLayer.id)' tiles" `
                $authoredLayer.tiles $generatedLayer.tiles $authoredMap.width $authoredMap.height
        }

        foreach ($field in @('connections', 'warps')) {
            Assert-ImportedValue "map '$($authoredMap.id)' $field" `
                $authoredMap.$field $generatedMap.$field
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
        $artifactRoot = Get-Item -LiteralPath (Join-Path $repoRoot '.artifacts') -Force
        $staging = Get-Item -LiteralPath $stagingRoot -Force
        if ($staging.Parent.FullName -ne $artifactRoot.FullName -or
            $staging.Name -notmatch '^route104-materialize-[a-f0-9]{32}$' -or
            ($staging.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
            ($artifactRoot.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Unexpected Route 104 materialization directory: $stagingRoot"
        }
        Remove-Item -LiteralPath $staging.FullName -Recurse -Force
    }
}
