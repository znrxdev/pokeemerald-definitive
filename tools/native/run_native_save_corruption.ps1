param(
    [Parameter(Mandatory = $true)]
    [string] $Executable,

    [Parameter(Mandatory = $true)]
    [string] $ValidSave,

    [Parameter(Mandatory = $true)]
    [string] $LoadInput,

    [Parameter(Mandatory = $true)]
    [string] $OutputDirectory,

    [string] $TwoSlotSave
)

$ErrorActionPreference = 'Stop'

$executablePath = (Resolve-Path -LiteralPath $Executable).Path
$validSavePath = (Resolve-Path -LiteralPath $ValidSave).Path
$loadInputPath = (Resolve-Path -LiteralPath $LoadInput).Path
$outputPath = [IO.Path]::GetFullPath($OutputDirectory)
$validBytes = [IO.File]::ReadAllBytes($validSavePath)

if ($validBytes.Length -ne 131072) {
    throw "Expected a 128 KiB native save, got $($validBytes.Length) bytes"
}
if (Test-Path -LiteralPath $outputPath) {
    if ((Get-ChildItem -LiteralPath $outputPath -Force | Measure-Object).Count -ne 0) {
        throw "OutputDirectory must be empty: $outputPath"
    }
} else {
    New-Item -ItemType Directory -Path $outputPath | Out-Null
}

function Copy-Bytes {
    param([byte[]] $Source)
    $copy = New-Object byte[] $Source.Length
    [Array]::Copy($Source, $copy, $Source.Length)
    return $copy
}

function Find-LatestSectionZeroOffset {
    param([byte[]] $Bytes)
    $bestCounter = -1L
    $bestOffset = -1
    for ($physical = 0; $physical -lt 28; $physical++) {
        $offset = $physical * 4096
        $id = [BitConverter]::ToUInt16($Bytes, $offset + 0xFF4)
        $signature = [BitConverter]::ToUInt32($Bytes, $offset + 0xFF8)
        $counter = [BitConverter]::ToUInt32($Bytes, $offset + 0xFFC)
        if ($signature -eq 0x08012025 -and $id -eq 0 -and $counter -gt $bestCounter) {
            $bestCounter = $counter
            $bestOffset = $offset
        }
    }
    if ($bestOffset -lt 0) {
        throw 'No valid section 0 was found in the supplied save'
    }
    return $bestOffset
}

$variants = [ordered]@{}
$variants.valid = Copy-Bytes $validBytes
$variants.truncated = $validBytes[0..8191]
$variants.wrongSize = $validBytes[0..131070]
$variants.partialWrite = $validBytes[0..65535]

$checksum = Copy-Bytes $validBytes
# Changing payload without updating the footer makes section 0's checksum
# invalid, regardless of the current slot's rotation.
$activeSectionZero = Find-LatestSectionZeroOffset $checksum
$checksum[$activeSectionZero + 64] = $checksum[$activeSectionZero + 64] -bxor 0x5A
$variants.invalidChecksum = $checksum

$section = Copy-Bytes $validBytes
[Array]::Clear($section, $activeSectionZero, 1024)
$variants.corruptSection = $section

$oversized = New-Object byte[] ($validBytes.Length + 4096)
[Array]::Copy($validBytes, $oversized, $validBytes.Length)
for ($i = $validBytes.Length; $i -lt $oversized.Length; $i++) {
    $oversized[$i] = 0xA5
}
$variants.oversized = $oversized

if ($TwoSlotSave) {
    $twoSlotBytes = [IO.File]::ReadAllBytes((Resolve-Path -LiteralPath $TwoSlotSave).Path)
    if ($twoSlotBytes.Length -ne 131072) {
        throw 'TwoSlotSave must be exactly 128 KiB'
    }
    $latestSectionZero = Find-LatestSectionZeroOffset $twoSlotBytes
    $twoSlotBytes[$latestSectionZero + 64] = $twoSlotBytes[$latestSectionZero + 64] -bxor 0x5A
    $variants.backupRecovery = $twoSlotBytes
}

$results = [Collections.Generic.List[object]]::new()
foreach ($entry in $variants.GetEnumerator()) {
    $name = $entry.Key
    $save = Join-Path $outputPath "$name.sav"
    $state = Join-Path $outputPath "$name.state.jsonl"
    $stdout = Join-Path $outputPath "$name.stdout.txt"
    $stderr = Join-Path $outputPath "$name.stderr.txt"
    [IO.File]::WriteAllBytes($save, $entry.Value)

    $process = Start-Process -FilePath $executablePath `
        -ArgumentList @('--save', $save, '--test-input', $loadInputPath, '--test-state', $state) `
        -WorkingDirectory (Split-Path -Parent $executablePath) `
        -RedirectStandardOutput $stdout -RedirectStandardError $stderr -PassThru
    # Keep the process handle alive so Windows PowerShell 5 retains ExitCode.
    $null = $process.Handle
    if (-not $process.WaitForExit(120000)) {
        $process.Kill()
        $process.WaitForExit()
        throw "$name timed out"
    }
    $process.Refresh()
    if ($process.ExitCode -ne 0) {
        throw "$name exited with $($process.ExitCode); see $stderr"
    }

    if (-not (Test-Path -LiteralPath $state) -or (Get-Item -LiteralPath $state).Length -eq 0) {
        throw "$name produced no observable engine state"
    }
    $states = @(Get-Content -LiteralPath $state | ForEach-Object { $_ | ConvertFrom-Json })
    $last = $states[$states.Count - 1]
    $sawLoadedMap = @($states | Where-Object {
        $_.map[0] -eq 0 -and $_.map[1] -eq 17
    }).Count -gt 0
    if ($name -eq 'backupRecovery' -and -not $sawLoadedMap) {
        throw 'backupRecovery did not load the known-good older slot'
    }
    $results.Add([ordered]@{
        case = $name
        inputBytes = $entry.Value.Length
        exitCode = $process.ExitCode
        stateCount = $states.Count
        loadedExpectedMap = $sawLoadedMap
        lastMap = @($last.map[0], $last.map[1])
        lastFrame = $last.frame
        stderrBytes = (Get-Item -LiteralPath $stderr).Length
        result = 'PASS'
    })
}

$summary = [ordered]@{
    result = 'PASS'
    scope = 'process safety and observable load/fallback behavior'
    backupRecoveryValidated = [bool]$TwoSlotSave
    cases = $results
}
$summary | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $outputPath 'summary.json')
$summary | ConvertTo-Json -Depth 6
