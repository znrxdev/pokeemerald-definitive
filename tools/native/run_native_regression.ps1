param(
    [Parameter(Mandatory = $true)]
    [string] $Executable,

    [Parameter(Mandatory = $true)]
    [string] $OutputDirectory,

    [string[]] $Scenarios = @(
        'wild',
        'wild-leftovers',
        'wild-mega',
        'wild-mega-switch',
        'wild-mega-no-stone',
        'wild-mega-wrong-item',
        'wild-mega-no-ring',
        'trainer',
        'trainer-switch',
        'trainer-forced-switch',
        'trainer-defeat',
        'trainer-status-poison',
        'trainer-status-burn',
        'trainer-status-paralysis',
        'trainer-status-sleep',
        'trainer-status-confusion',
        'trainer-level-evolution'
    )
)

$ErrorActionPreference = 'Stop'

function Get-Sha256Hex {
    param([string] $Path)
    $stream = [IO.File]::OpenRead($Path)
    try {
        $sha = [Security.Cryptography.SHA256]::Create()
        try {
            return ([BitConverter]::ToString($sha.ComputeHash($stream))).Replace('-', '')
        } finally {
            $sha.Dispose()
        }
    } finally {
        $stream.Dispose()
    }
}
$executablePath = (Resolve-Path -LiteralPath $Executable).Path
$outputPath = [IO.Path]::GetFullPath($OutputDirectory)
$scenarioScript = Join-Path $PSScriptRoot 'run_postbattle_persistence.ps1'

if (Test-Path -LiteralPath $outputPath) {
    if ((Get-ChildItem -LiteralPath $outputPath -Force | Measure-Object).Count -ne 0) {
        throw "OutputDirectory must be empty: $outputPath"
    }
} else {
    New-Item -ItemType Directory -Path $outputPath | Out-Null
}

$results = [Collections.Generic.List[object]]::new()
$failed = $false
foreach ($scenario in $Scenarios) {
    $scenarioOutput = Join-Path $outputPath $scenario
    try {
        & $scenarioScript -Executable $executablePath -OutputDirectory $scenarioOutput -Scenario $scenario | Out-Null
        $result = Get-Content -LiteralPath (Join-Path $scenarioOutput 'result.json') -Raw | ConvertFrom-Json
        $results.Add([ordered]@{
            scenario = $scenario
            result = 'PASS'
            saveSha256 = $result.saveSha256
        })
        Write-Host "PASS $scenario"
    } catch {
        $failed = $true
        $results.Add([ordered]@{
            scenario = $scenario
            result = 'FAIL'
            error = $_.Exception.Message
        })
        Write-Host "FAIL $scenario`: $($_.Exception.Message)"
    }
}

$summary = [ordered]@{
    result = if ($failed) { 'FAIL' } else { 'PASS' }
    executable = $executablePath
    executableSha256 = Get-Sha256Hex $executablePath
    scenarios = $results
}
$summaryPath = Join-Path $outputPath 'summary.json'
$summary | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $summaryPath
$summary | ConvertTo-Json -Depth 8

if ($failed) {
    exit 1
}
