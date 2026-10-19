param(
    [Parameter(Mandatory = $true)]
    [string] $Executable,

    [Parameter(Mandatory = $true)]
    [string] $OutputDirectory,

    [ValidateSet('wild', 'wild-leftovers', 'wild-mega', 'wild-mega-switch', 'wild-mega-no-stone', 'wild-mega-wrong-item', 'wild-mega-no-ring', 'trainer', 'trainer-switch', 'trainer-forced-switch', 'trainer-defeat', 'trainer-status-poison', 'trainer-status-burn', 'trainer-status-paralysis', 'trainer-status-sleep', 'trainer-status-confusion', 'wild-status-freeze', 'trainer-level-evolution')]
    [string] $Scenario = 'wild'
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

if (Test-Path -LiteralPath $outputPath) {
    if ((Get-ChildItem -LiteralPath $outputPath -Force | Measure-Object).Count -ne 0) {
        throw "OutputDirectory must be empty: $outputPath"
    }
} else {
    New-Item -ItemType Directory -Path $outputPath | Out-Null
}

$battleInput = Join-Path $outputPath 'process1.input.txt'
$loadInput = Join-Path $outputPath 'process2.input.txt'
$savePath = Join-Path $outputPath 'postbattle.sav'
$beforePath = Join-Path $outputPath 'process1-postbattle.json'
$afterPath = Join-Path $outputPath 'process2-loaded.json'

# A is pulsed instead of held because the production menus consume JOY_NEW.
$battleLines = [Collections.Generic.List[string]]::new()
if ($Scenario -eq 'trainer-switch') {
    $battleLines.Add('600 -')
    for ($i = 0; $i -lt 225; $i++) {
        $battleLines.Add('1 A')
        $battleLines.Add('30 -')
    }
    $battleLines.Add('300 -')
    for ($i = 0; $i -lt 12; $i++) {
        $battleLines.Add('1 DOWN')
        $battleLines.Add('15 -')
    }
    $battleLines.Add('1 A')
    $battleLines.Add('300 -')
    $battleLines.Add('1 DOWN')
    $battleLines.Add('30 -')
    $battleLines.Add('1 A')
    $battleLines.Add('60 -')
    $battleLines.Add('1 A')
    $battleLines.Add('400 -')
    for ($i = 0; $i -lt 500; $i++) {
        $battleLines.Add('1 A')
        $battleLines.Add('30 -')
    }
} else {
    $battleLines.Add('600 -')
    $pulseCount = if ($Scenario -like '*-status-*') { 1600 } else { 800 }
    for ($i = 0; $i -lt $pulseCount; $i++) {
        $battleLines.Add('1 A')
        $battleLines.Add('30 -')
    }
}
[IO.File]::WriteAllLines($battleInput, $battleLines)

$loadLines = [Collections.Generic.List[string]]::new()
$loadLines.Add('300 -')
$loadLines.Add('1 START')
$loadLines.Add('660 -')
for ($i = 0; $i -lt 250; $i++) {
    $loadLines.Add('1 A')
    $loadLines.Add('30 -')
}
[IO.File]::WriteAllLines($loadInput, $loadLines)

function Invoke-NativeProcess {
    param(
        [string[]] $Arguments,
        [string] $Name
    )

    $stdout = Join-Path $outputPath "$Name.stdout.txt"
    $stderr = Join-Path $outputPath "$Name.stderr.txt"
    $process = Start-Process -FilePath $executablePath `
        -ArgumentList $Arguments `
        -WorkingDirectory (Split-Path -Parent $executablePath) `
        -RedirectStandardOutput $stdout `
        -RedirectStandardError $stderr `
        -PassThru

    # Materialize the native handle before this short-lived GUI-subsystem
    # process exits. Windows PowerShell 5 otherwise loses the exit code.
    $null = $process.Handle

    if (-not $process.WaitForExit(120000)) {
        $process.Kill()
        $process.WaitForExit()
        throw "$Name timed out"
    }
    $process.Refresh()
    if ($process.ExitCode -ne 0) {
        throw "$Name exited with $($process.ExitCode); see $stderr"
    }
}

# Process 1 executes the production battle callbacks, serializes with
# TrySavingData(SAVE_NORMAL), and exits. Process 2 is then started afresh.
$process1Arguments = @(
    '--save', $savePath,
    '--test-input', $battleInput,
    '--battle-save-snapshot', $beforePath
)
if ($Scenario -ne 'wild') {
    $process1Arguments += @('--battle-scenario', $Scenario)
}
Invoke-NativeProcess -Name 'process1' -Arguments $process1Arguments

if ((Get-Item -LiteralPath $savePath).Length -ne 131072) {
    throw "Unexpected native save size"
}

Invoke-NativeProcess -Name 'process2' -Arguments @(
    '--save', $savePath,
    '--test-input', $loadInput,
    '--inspect-save', $afterPath
)

$before = Get-Content -LiteralPath $beforePath -Raw | ConvertFrom-Json
$after = Get-Content -LiteralPath $afterPath -Raw | ConvertFrom-Json
$before.PSObject.Properties.Remove('frame')
$after.PSObject.Properties.Remove('frame')
$beforeCanonical = $before | ConvertTo-Json -Depth 20 -Compress
$afterCanonical = $after | ConvertTo-Json -Depth 20 -Compress

if ($beforeCanonical -cne $afterCanonical) {
    throw "Post-battle state differs after process restart.`nBEFORE=$beforeCanonical`nAFTER=$afterCanonical"
}

if ($Scenario -like 'trainer*') {
    $initialLine = Select-String -LiteralPath (Join-Path $outputPath 'process1.stderr.txt') `
        -Pattern 'NATIVE_BATTLE initial-state .* exp=(\d+) money=(\d+)' | Select-Object -First 1
    if (-not $initialLine) {
        throw 'Missing initial trainer fixture state'
    }
    $initialExp = [int]$initialLine.Matches[0].Groups[1].Value
    $initialMoney = [int]$initialLine.Matches[0].Groups[2].Value
    if ($Scenario -notlike 'trainer-status-*' -and $Scenario -ne 'trainer-level-evolution' `
        -and -not (Select-String -LiteralPath (Join-Path $outputPath 'process1.stderr.txt') -Quiet `
            -Pattern 'NATIVE_BATTLE ai-result .* result=applied')) {
        throw 'No observable offensive AI result was recorded'
    }
    if ($Scenario -eq 'trainer-defeat') {
        if ($after.flags.trainerCalvin) {
            throw 'A lost trainer battle incorrectly persisted Calvin defeated flag'
        }
    } else {
        if (-not $after.flags.trainerCalvin) {
            throw 'Trainer battle completed without persisting Calvin defeated flag'
        }
        if ([int]$after.money -le $initialMoney) {
            throw "Trainer reward was not applied: money=$($after.money)"
        }
    }
    if ($Scenario -eq 'trainer-forced-switch') {
        $replacement = @($after.party | Where-Object { [int]$_.species -eq 258 })
        if ($replacement.Count -ne 1 -or [int]$replacement[0].exp -le 314) {
            throw 'Trainer experience was not applied to the replacement Pokemon'
        }
    } elseif ($Scenario -ne 'trainer-defeat' -and $Scenario -notlike 'trainer-status-*' `
            -and [int]$after.party[0].exp -le $initialExp) {
        throw "Trainer experience was not applied: exp=$($after.party[0].exp)"
    }
}
if ($Scenario -eq 'wild-leftovers') {
    $tracePath = Join-Path $outputPath 'process1.stderr.txt'
    if (-not (Select-String -LiteralPath $tracePath -Quiet `
            -Pattern 'NATIVE_BATTLE leftovers-activated battler=0 .* heal=\d+')) {
        throw 'Leftovers did not activate for the player through the production held-item effect path'
    }
    if ([int]$after.party[0].heldItem -eq 0) {
        throw 'The held item was not preserved after process restart'
    }
}
$tracePath = Join-Path $outputPath 'process1.stderr.txt'
if ($Scenario -eq 'wild-mega') {
    if (-not (Select-String -LiteralPath $tracePath -Quiet `
            -Pattern 'NATIVE_BATTLE mega-eligible species=257 item=314 .* gimmick=1')) {
        throw 'Blaziken was not recognized as legally Mega-eligible'
    }
    if (-not (Select-String -LiteralPath $tracePath -Quiet `
            -Pattern 'NATIVE_BATTLE mega-transformed species=928 .* active=1')) {
        throw 'The production Mega Evolution transformation was not observed'
    }
    if (-not (Select-String -LiteralPath $tracePath -Quiet `
            -Pattern 'NATIVE_BATTLE mega-move species=928 moves=127/247 pp=30->\d+/\d+ .* increased=1')) {
        throw 'No production move was executed after Mega Evolution'
    }
    if (-not (Select-String -LiteralPath $tracePath -Quiet `
            -Pattern 'NATIVE_BATTLE post-battle species=257 .* megaMode=1 mega=1')) {
        throw 'Mega Blaziken did not revert to its persistent base form'
    }
    if ([int]$after.party[0].species -ne 257 -or [int]$after.party[0].heldItem -ne 314) {
        throw 'Base Blaziken or Blazikenite did not persist after restart'
    }
    $megaRing = @($after.inventory.keyItems | Where-Object { [int]$_.item -eq 703 -and [int]$_.quantity -ge 1 })
    if ($megaRing.Count -ne 1) {
        throw 'Mega Ring did not persist in the key-item pocket'
    }
}
if ($Scenario -eq 'wild-mega-switch') {
    $traceText = Get-Content -LiteralPath $tracePath -Raw
    if ($traceText -notmatch 'mega-transformed') { throw 'Mega transformation was not observed before switch' }
    if ($traceText -notmatch 'switched=[1-9]\d* moveAfterSwitch=1') { throw 'Voluntary switch after Mega was not observed' }
}
if ($Scenario -eq 'wild-mega-no-stone' -or $Scenario -eq 'wild-mega-wrong-item' -or $Scenario -eq 'wild-mega-no-ring') {
    $traceText = Get-Content -LiteralPath $tracePath -Raw
    if ($traceText -notmatch 'mega-rejected species=\d+ item=') { throw "Mega rejection was not observed for $Scenario" }
    if ($traceText -match 'mega-transformed') { throw "Restricted Mega scenario transformed unexpectedly: $Scenario" }
}
if ($Scenario -eq 'trainer-level-evolution') {
    $initialLine = Select-String -LiteralPath (Join-Path $outputPath 'process1.stderr.txt') `
        -Pattern 'NATIVE_BATTLE initial-state species=265 level=6 hp=(\d+) exp=(\d+)' | Select-Object -First 1
    if (-not $initialLine) {
        throw 'Missing level/evolution initial state'
    }
    if ([int]$after.party[0].level -lt 7) {
        throw "Expected level 7 after battle, got $($after.party[0].level)"
    }
    if ([int]$after.party[0].species -notin @(266, 268)) {
        throw "Expected Silcoon or Cascoon after evolution, got species $($after.party[0].species)"
    }
    if ([int]$after.party[0].exp -le [int]$initialLine.Matches[0].Groups[2].Value) {
        throw 'Experience did not increase before evolution'
    }
    if ([int]$after.party[0].moves[1] -eq 0) {
        throw 'Evolution/level-up completed without the expected learned move'
    }
    if (-not (Select-String -LiteralPath (Join-Path $outputPath 'process1.stderr.txt') -Quiet `
            -Pattern 'NATIVE_BATTLE post-battle .* evolutionMode=1 evolved=1')) {
        throw 'Production evolution sequence did not complete'
    }
}
if ($Scenario -like '*-status-*') {
    $statusMode = switch ($Scenario) {
        'trainer-status-poison' { 1 }
        'trainer-status-burn' { 2 }
        'trainer-status-paralysis' { 3 }
        'trainer-status-sleep' { 4 }
        'wild-status-freeze' { 5 }
        'trainer-status-confusion' { 6 }
    }
    $tracePath = Join-Path $outputPath 'process1.stderr.txt'
    if (-not (Select-String -LiteralPath $tracePath -Quiet `
            -Pattern "NATIVE_BATTLE status-applied mode=$statusMode status=[0-9a-f]+ hp=")) {
        throw "The requested status was not applied in $Scenario"
    }
    if ($statusMode -le 2) {
        if (-not (Select-String -LiteralPath $tracePath -Quiet `
                -Pattern "NATIVE_BATTLE status-residual mode=$statusMode .* hp=\d+->\d+")) {
            throw "No residual HP effect was observed in $Scenario"
        }
    } elseif (-not (Select-String -LiteralPath $tracePath -Quiet `
            -Pattern "NATIVE_BATTLE status-behavior mode=$statusMode .* result=(action-prevented|recovered)")) {
        throw "The status did not prevent an opponent action in $Scenario"
    }
}
if ($Scenario -in @('trainer-switch', 'trainer-forced-switch', 'trainer-defeat')) {
    $switchKind = if ($Scenario -eq 'trainer-switch') { 'voluntary' } else { 'forced' }
    if ($after.party.Count -ne 3) {
        throw "Expected three persisted party members, got $($after.party.Count)"
    }
    if (-not (Select-String -LiteralPath (Join-Path $outputPath 'process1.stderr.txt') -Quiet `
            -Pattern "NATIVE_BATTLE $switchKind-switch .*")) {
        throw "No $Scenario switch was observed"
    }
    if (-not (Select-String -LiteralPath (Join-Path $outputPath 'process1.stderr.txt') -Quiet `
            -Pattern 'NATIVE_BATTLE post-battle .* moveAfterSwitch=1')) {
        throw 'No move was selected after the voluntary switch'
    }
}
if ($Scenario -eq 'trainer-defeat') {
    $tracePath = Join-Path $outputPath 'process1.stderr.txt'
    if (-not (Select-String -LiteralPath $tracePath -Quiet `
            -Pattern 'NATIVE_BATTLE complete-defeat outcome=2 switches=2 partyHp=0/0/0')) {
        throw 'Complete three-member defeat was not observed before recovery'
    }
    if (-not (Select-String -LiteralPath $tracePath -Quiet `
            -Pattern 'NATIVE_BATTLE post-battle .* defeat=1 forcedSwitches=2')) {
        throw 'Defeat did not complete through the overworld recovery path'
    }
}
if ($Scenario -eq 'trainer-forced-switch') {
    if (-not (Select-String -LiteralPath (Join-Path $outputPath 'process1.stderr.txt') -Quiet `
            -Pattern 'NATIVE_BATTLE player-fainted .* cause=production-damage')) {
        throw 'The initial Pokemon did not faint from production battle damage'
    }
    $faintedWurmple = @($after.party | Where-Object { [int]$_.species -eq 265 -and [int]$_.hp -eq 0 })
    if ($faintedWurmple.Count -ne 1) {
        throw 'Expected exactly one fainted Wurmple after the forced switch battle'
    }
}

$result = [ordered]@{
    result = 'PASS'
    scenario = $Scenario
    executableSha256 = Get-Sha256Hex $executablePath
    saveSha256 = Get-Sha256Hex $savePath
    compared = @('map', 'pos', 'money', 'party.species', 'party.level', 'party.hp',
        'party.maxHp', 'party.status', 'party.exp', 'party.heldItem', 'party.moves', 'party.pp', 'inventory', 'flags')
    process1Snapshot = $beforePath
    process2Snapshot = $afterPath
}
$result | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $outputPath 'result.json')
$result | ConvertTo-Json -Depth 5
