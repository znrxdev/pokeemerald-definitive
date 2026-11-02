param([Parameter(Mandatory=$true)][string]$EvidenceLabel,[string]$ReportPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Drawing.Common
$workspace=Split-Path -Parent $PSScriptRoot
$context=Get-Content -Raw -LiteralPath (Join-Path $workspace 'context.json') | ConvertFrom-Json
$originals=Join-Path $context.Canonical 'src\Emerald.Godot\Battle066'
$folder=Join-Path $workspace ('evidence\'+$EvidenceLabel)
$vectors=@(
 @('treecko-wurmple-high','treecko',39,64,'wurmple',151,14),
 @('tall-marshtomp-wide-wingull-mid','marshtomp',41,59,'wingull',151,13),
 @('wide-carvanha-large-marshtomp-critical','carvanha',40,66,'marshtomp',149,9),
 @('transparent-padding-actions','shroomish',40,65,'duskull',150,14),
 @('four-real-choice-labels','treecko',39,64,'wurmple',151,14),
 @('dynamic-message','treecko',39,64,'wurmple',151,14),
 @('saved-name-glyph-fallback','treecko',39,64,'wurmple',151,14),
 @('original-reference-card-12-of-36','treecko',39,64,'wurmple',151,14)
)
$results=@(foreach($v in $vectors){
 $frame=[System.Drawing.Bitmap]::new((Join-Path $folder ($v[0]+'-view.png')))
 try {
  if($frame.Width -ne 240 -or $frame.Height -ne 160){throw 'Unexpected logical frame size'}
  foreach($side in 0,1){
   $i=1+$side*3;$back=$side -eq 0;$suffix=if($back){'back'}else{'front'}
   $source=[System.Drawing.Bitmap]::new((Join-Path $originals ($v[$i]+'-'+$suffix+'.png')))
   try {
    $matched=0;$mismatched=0;$hidden=0
    for($y=0;$y -lt $source.Height;$y++){for($x=0;$x -lt $source.Width;$x++){
     $expected=$source.GetPixel($x,$y);if($expected.A -eq 0){continue}
     $tx=[int]$v[$i+1]+$x;$ty=[int]$v[$i+2]+$y
     if($back -and $ty -ge 118){$hidden++;continue}
     if($expected.A -ne 255){throw 'Unexpected partial source alpha'}
     if($tx -lt 0 -or $ty -lt 0 -or $tx -ge 240 -or $ty -ge 118){throw 'Unexpected clipping outside reviewed foreground'}
     if($frame.GetPixel($tx,$ty).ToArgb() -eq $expected.ToArgb()){$matched++}else{$mismatched++}
    }}
    if($matched -eq 0 -or $mismatched -ne 0){throw "Original pixels differ in $($v[0])/$suffix`: $mismatched mismatches"}
    if($back -and $hidden -eq 0){throw 'Back artwork was not intentionally occluded'}
    [ordered]@{case=$v[0];source=$v[$i]+'-'+$suffix+'.png';x=[int]$v[$i+1];y=[int]$v[$i+2];matchedOpaquePixels=$matched;mismatchedPixels=$mismatched;intentionallyHiddenOpaquePixels=$hidden;status='PASS'}
   }finally{$source.Dispose()}
  }
 }finally{$frame.Dispose()}
})
$report=[ordered]@{status='PASS';evidenceLabel=$EvidenceLabel;oracle='Canonical original PNGs + literal positions, independent System.Drawing pixel comparison';comparisons=$results;matchedPixels=($results | ForEach-Object { $_['matchedOpaquePixels'] } | Measure-Object -Sum).Sum}
$target=if($ReportPath){$ReportPath}else{Join-Path $workspace ('evidence\'+$EvidenceLabel+'-original-pixels.json')}
if(Test-Path -LiteralPath $target){throw 'Preserve previous receipt'}
$report | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath $target -Encoding utf8
[pscustomobject]$report | Select-Object status,evidenceLabel,matchedPixels
