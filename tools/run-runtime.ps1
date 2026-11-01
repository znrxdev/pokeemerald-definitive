param([Parameter(Mandatory=$true)][string]$RunId,[ValidateSet('traversal','map','stats','events','interiors','interior-visuals','movement')][string]$Mode='traversal',[string]$Executable='', [switch]$Exported,[int]$RenderFps=60)
$ErrorActionPreference='Stop'
if($RunId -notmatch '^[A-Za-z0-9][A-Za-z0-9._-]{0,79}$'){throw 'Invalid RunId'}
$gameRoot=Split-Path -Parent $PSScriptRoot
$csharpRoot=Split-Path -Parent $gameRoot
$area='EMERALD-GODOT-CANONICAL-PROMOTION-051'
if($RunId.StartsWith('event-052')){$area='EMERALD-GODOT-EVENT-LIFECYCLE-INTEGRATION-052'}
if($RunId.StartsWith('warp-054')){$area='EMERALD-HOENN-INTERIORS-WARP-IMPLEMENTATION-054'}
if($RunId.StartsWith('move-057')){$area='EMERALD-GODOT-COORDINATE-EVENT-MOVEMENT-CONTINUATION-057'}
$runRoot=Join-Path $csharpRoot "evidence/$area/$RunId"
$label="$Mode-editor-$RenderFps"
if($Exported){$label="$Mode-portable-$RenderFps"}
$evidence=Join-Path $runRoot $label
if(Test-Path -LiteralPath $evidence){throw 'Preserve prior runtime evidence; choose a new RunId/mode/FPS'}
$paths=Get-Content -LiteralPath (Join-Path $gameRoot 'config/toolchain.local.json') -Raw | ConvertFrom-Json
if(-not $Executable){if($env:EMERALD_GODOT_EXE){$Executable=$env:EMERALD_GODOT_EXE}else{$Executable=$paths.godot}}
if($Exported -and -not (Test-Path -LiteralPath (Join-Path $runRoot 'portable-copy.json'))){throw 'Export provenance required'}
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$env:DOTNET_CLI_HOME=Join-Path $gameRoot '.local/dotnet'
$env:NUGET_PACKAGES=Join-Path $gameRoot '.local/packages'
$env:TEMP=Join-Path $gameRoot '.local/tmp'
$env:TMP=$env:TEMP
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$arguments=@('--windowed','--rendering-method','gl_compatibility','--audio-driver','Dummy','--max-fps',"$RenderFps")
if(-not $Exported){$arguments+=@('--path',('"'+(Join-Path $gameRoot 'src/Emerald.Godot')+'"'))}
$flag='--traversal-replay';if($Mode -eq 'map'){$flag='--map-replay'};if($Mode -eq 'stats'){$flag='--poc-replay'}
if($Mode -eq 'events'){$flag='--events-replay'}
if($Mode -eq 'interiors'){$flag='--interiors-replay'}
if($Mode -eq 'interior-visuals'){$flag='--interior-visuals'}
if($Mode -eq 'movement'){$flag='--movement-replay'}
$arguments+=@('--',$flag,('"--evidence-dir='+$evidence+'"'))
$working=$evidence;if($Exported){$working=Split-Path -Parent $Executable}
$process=Start-Process -FilePath $Executable -ArgumentList $arguments -WorkingDirectory $working -WindowStyle Hidden -PassThru -RedirectStandardOutput (Join-Path $evidence 'stdout.log') -RedirectStandardError (Join-Path $evidence 'stderr.log')
$watch=[System.Diagnostics.Stopwatch]::StartNew()
while(-not $process.WaitForExit(1000)){if($watch.Elapsed.TotalSeconds -gt 100){Stop-Process -Id $process.Id;throw 'Owned runtime process timeout'}}
$process.Refresh()
@{executable=$Executable;arguments=$arguments;cwd=$working;pid=$process.Id;exit_code=$process.ExitCode;window_style='Hidden';focus='NoFocus during replay';seconds=$watch.Elapsed.TotalSeconds;canonical_project=$gameRoot;mode=$Mode} | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath (Join-Path $evidence 'launch.json') -Encoding utf8
Get-Content -LiteralPath (Join-Path $evidence 'stdout.log'),(Join-Path $evidence 'stderr.log')
exit $process.ExitCode
