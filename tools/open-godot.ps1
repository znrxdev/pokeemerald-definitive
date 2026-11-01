param([switch]$ShowWindow)
$ErrorActionPreference='Stop'
$gameRoot=Split-Path -Parent $PSScriptRoot
$paths=Get-Content -LiteralPath (Join-Path $gameRoot 'config/toolchain.local.json') -Raw | ConvertFrom-Json
$executable=$paths.godot;if($env:EMERALD_GODOT_EXE){$executable=$env:EMERALD_GODOT_EXE}
if(-not(Test-Path -LiteralPath $executable)){throw 'Register Godot .NET in config/toolchain.local.json or EMERALD_GODOT_EXE'}
$style='Hidden';if($ShowWindow){$style='Normal'}
Start-Process -FilePath $executable -ArgumentList @('--editor','--path',('"'+(Join-Path $gameRoot 'src/Emerald.Godot')+'"')) -WorkingDirectory $gameRoot -WindowStyle $style | Out-Null
