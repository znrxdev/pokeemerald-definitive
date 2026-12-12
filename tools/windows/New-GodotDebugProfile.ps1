#Requires -Version 7.0
[CmdletBinding()]
param(
    [string]$GodotExecutable = $env:EMERALD_GODOT_EXE,
    [ValidateNotNullOrEmpty()]
    [string]$ProfileName = 'Godot aislado'
)

$ErrorActionPreference = 'Stop'
if ([string]::IsNullOrWhiteSpace($GodotExecutable)) {
    throw 'Indica -GodotExecutable o configura EMERALD_GODOT_EXE con el ejecutable de Godot .NET.'
}

$exe = Get-Item -LiteralPath $GodotExecutable
if ($exe -isnot [IO.FileInfo] -or $exe.Extension -ne '.exe' -or $exe.Name.EndsWith('_console.exe') -or
    -not (Test-Path -LiteralPath (Join-Path $exe.DirectoryName 'GodotSharp') -PathType Container)) {
    throw 'Selecciona el ejecutable principal de la distribución de Godot .NET.'
}

$project = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../src/Emerald.Godot')).Path
$key = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes($project))).Substring(0, 12)
$localData = [Environment]::GetFolderPath([Environment+SpecialFolder]::LocalApplicationData)
$debugRoot = Join-Path $localData "EmeraldDebug/$key"
$saves = Join-Path $debugRoot 'saves'
$preferences = Join-Path $debugRoot 'preferences'

$properties = Join-Path $project 'Properties'
$path = Join-Path $properties 'launchSettings.json'
$profile = [ordered]@{
    commandName = 'Executable'
    executablePath = $exe.FullName
    workingDirectory = $project
    commandLineArgs = '--path "{0}" -- "--save-dir={1}" "--preferences-dir={2}"' -f $project, $saves, $preferences
}
$settings = if (Test-Path -LiteralPath $path) {
    Get-Content -LiteralPath $path -Raw | ConvertFrom-Json -AsHashtable
} else {
    [ordered]@{ profiles = [ordered]@{} }
}
if ($settings -isnot [Collections.IDictionary] -or $settings['profiles'] -isnot [Collections.IDictionary]) {
    throw "No se pudo leer la colección de perfiles de $path."
}
if ($settings['profiles'].Contains($ProfileName)) {
    $existing = $settings['profiles'][$ProfileName]
    if ($existing -isnot [Collections.IDictionary] -or
        @($profile.Keys | Where-Object { $existing[$_] -cne $profile[$_] }).Count -ne 0) {
        throw "El perfil '$ProfileName' ya existe con otra configuración. Usa un nombre distinto con -ProfileName."
    }
    Write-Output $path
    return
}

$settings['profiles'][$ProfileName] = $profile
New-Item -ItemType Directory -Path $properties -Force | Out-Null
$settings | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $path -Encoding utf8
Write-Output $path
