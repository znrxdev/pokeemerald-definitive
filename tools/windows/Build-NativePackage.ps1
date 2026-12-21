param(
    [Parameter(Mandatory)][string]$Project,
    [Parameter(Mandatory)][string]$Output,
    [Parameter(Mandatory)][string]$Godot,
    [string]$Name = 'EmeraldNative',
    [switch]$SkipImport
)

$ErrorActionPreference = 'Stop'
$repository = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$authoring = (Resolve-Path -LiteralPath $Project).Path
$editor = (Resolve-Path -LiteralPath $Godot).Path
$destination = [IO.Path]::GetFullPath($Output)
if ($Name -notmatch '^[A-Za-z][A-Za-z0-9_-]*$') {
    throw 'Use a simple executable name without an extension.'
}
if (Test-Path -LiteralPath $destination) {
    if (!(Test-Path -LiteralPath $destination -PathType Container) -or
        (Get-ChildItem -LiteralPath $destination -Force | Select-Object -First 1)) {
        throw 'Choose a new or empty destination for the independent distribution.'
    }
} else {
    New-Item -ItemType Directory -Path $destination | Out-Null
}

function Assert-Exit([string]$Step) {
    if ($LASTEXITCODE -ne 0) { throw "$Step failed ($LASTEXITCODE)." }
}

$cli = Join-Path $repository 'tools/Emerald.Forge.Cli/Emerald.Forge.Cli.csproj'
& dotnet run --project $cli -c Release -- content build --project $authoring --output (Join-Path $destination 'package') --json
Assert-Exit 'Forge package build'

$hostDirectory = Join-Path $repository 'src/Emerald.Godot'
if (!$SkipImport) {
    & $editor --headless --path $hostDirectory --editor --import --quit
    Assert-Exit 'Godot resource import'
}
& $editor --headless --path $hostDirectory --export-release 'Standalone Forge Windows x64' (Join-Path $destination "$Name.exe")
Assert-Exit 'Windows export'

foreach ($profile in 'male', 'female') {
    $launcher = @"
@echo off
setlocal
start "" "%~dp0$Name.exe" -- --forge-avatar=$profile
"@
    Set-Content -LiteralPath (Join-Path $destination "Play-$profile.cmd") -Value $launcher -Encoding ascii
}
Write-Output (Join-Path $destination "$Name.exe")
