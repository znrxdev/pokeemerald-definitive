param([Parameter(Mandatory=$true)][string]$WorkspaceRoot,[Parameter(Mandatory=$true)][string]$ReportPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing.Common
$workspace=[IO.Path]::GetFullPath($WorkspaceRoot)
$context=Get-Content -Raw -LiteralPath (Join-Path $workspace 'context.json') | ConvertFrom-Json
$output=[IO.Path]::GetFullPath($ReportPath)
if(Test-Path -LiteralPath $output){throw 'Preserve prior receipt'}
$results=@(foreach($hero in @('brendan','may')){foreach($kind in @('walk','front','back')){
 $source=if($kind -eq 'walk'){'graphics/object_events/pics/people/'+$hero+'/walking.png'}else{'graphics/trainers/'+$(if($kind -eq 'front'){'front_pics'}else{'back_pics'})+'/'+$hero+'.png'}
 $palette=if($kind -eq 'walk'){'graphics/object_events/palettes/'+$hero+'.pal'}else{'graphics/trainers/palettes/'+$hero+'.pal'}
 $lines=Get-Content -LiteralPath (Join-Path $context.Source $palette)
 $colors=@(for($i=3;$i -lt 19;$i++){
  $rgb=$lines[$i].Split(' ',[StringSplitOptions]::RemoveEmptyEntries) | ForEach-Object {[int]$_}
  $r5=$rgb[0] -shr 3;$g5=$rgb[1] -shr 3;$b5=$rgb[2] -shr 3
  [System.Drawing.Color]::FromArgb(255,($r5 -shl 3)-bor($r5 -shr 2),($g5 -shl 3)-bor($g5 -shr 2),($b5 -shl 3)-bor($b5 -shr 2))
 })
 $original=[System.Drawing.Bitmap]::new((Join-Path $context.Source $source));$candidate=[System.Drawing.Bitmap]::new((Join-Path $context.Stage ('src\Emerald.Godot\Startup001\'+$hero+'-'+$kind+'.png')))
 $data=$null
 try{
  if($original.Width -ne $candidate.Width -or $original.Height -ne $candidate.Height){throw 'Changed source dimensions'}
  # GDI expands indexed PNGs with tRNS to32bpp. Use its independent decoded pixels
  # and the file's PLTE to recover the source index, rejecting ambiguous palettes.
  $bytes=[IO.File]::ReadAllBytes((Join-Path $context.Source $source));$preview=@();$offset=8
  while($offset+12 -le $bytes.Length){$length=[Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($bytes,$offset));$type=[Text.Encoding]::ASCII.GetString($bytes,$offset+4,4);if($type -eq 'PLTE'){$preview=@(for($p=0;$p -lt $length/3;$p++){[System.Drawing.Color]::FromArgb(255,$bytes[$offset+8+$p*3],$bytes[$offset+9+$p*3],$bytes[$offset+10+$p*3])})};$offset+=$length+12}
  if($preview.Count -lt 16){throw 'Missing native PNG palette'}
  $frameHeight=if($kind -eq 'walk'){32}else{64};$protected=if($kind -eq 'walk'){22}else{35};$heads=0;$changed=0;$opaque=0
  for($y=0;$y -lt $original.Height;$y++){for($x=0;$x -lt $original.Width;$x++){
   $decoded=$original.GetPixel($x,$y);$i=0
   if($decoded.A -ne 0){$matches=@(for($p=0;$p -lt 16;$p++){if(($preview[$p].ToArgb() -band 0xffffff) -eq ($decoded.ToArgb() -band 0xffffff)){$p}});if($matches.Count -eq 0){throw "Decoded source color not in native palette $hero/$kind/$x,$y : $decoded"};if($matches.Count -gt 1){throw 'Ambiguous source palette'};$i=$matches[0]}
   $actual=$candidate.GetPixel($x,$y)
   if($i -eq 0){if($actual.A -ne 0){throw "Alpha added $hero/$kind/$x,$y"};continue}
   $opaque++;if($actual.A -ne 255){throw 'Opaque source pixel lost'}
   if($y%$frameHeight -lt $protected){$heads++;if($actual.ToArgb() -ne $colors[$i].ToArgb()){throw "Head changed $hero/$kind/$x,$y"}}
   elseif($actual.ToArgb() -ne $colors[$i].ToArgb()){$changed++}
  }}
  if($changed -eq 0){throw 'No actual clothing refinement'}
  [ordered]@{hero=$hero;kind=$kind;width=$original.Width;height=$original.Height;opaquePixels=$opaque;protectedHeadPixelsMatched=$heads;clothingPixelsChanged=$changed;alphaMask='EXACT';source=$source;palette=$palette;status='PASS'}
 }finally{if($null -ne $data){$original.UnlockBits($data)};$original.Dispose();$candidate.Dispose()}
}})
[ordered]@{status='PASS';oracle='Independent System.Drawing indexed source pixels + external JASC palette and BGR555 arithmetic; no candidate importer used';results=$results;aiAssets='NONE';limits='Palette refinement and silhouette/head invariants, not proof of trainer presentation during combat'} | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $output -Encoding utf8
$results | ForEach-Object {[pscustomobject]$_} | Select-Object hero,kind,protectedHeadPixelsMatched,clothingPixelsChanged,status
