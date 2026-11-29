$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent;$ev=Join-Path $root 'build/v33'
$env:TEMP=Join-Path $ev 't';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=$ev;$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'q';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
[void][IO.Directory]::CreateDirectory($env:TEMP);[void][IO.Directory]::CreateDirectory((Join-Path $ev 'screens'))
$frozen=@('src/Companion/OwnTaste.cs','build/Stage2-Freeze.json')|ForEach-Object {[ordered]@{path=$_;hash=(Get-FileHash (Join-Path $root $_)).Hash}}
$report=[ordered]@{date=(Get-Date -Format o);baseline='a054ba2';passed=$false;suites=[ordered]@{};frozen=$frozen}
function Run($name,$script,$options=@()){
 $ErrorActionPreference='Continue'
 & powershell -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $script) @options 2>&1|ForEach-Object {$_.ToString()}|Set-Content -Encoding UTF8 (Join-Path $ev ($name+'.log'))
 $code=$LASTEXITCODE;$ErrorActionPreference='Stop';$report.suites[$name]=$code;Write-Output "$name · $code"
}
Push-Location $root
try{
 Run 'PriorRegression' 'Glass32-Acceptance.ps1' @('-EvidenceDirectory',(Join-Path $ev 'p'))
 Run 'Glass33-MemorySky' 'Glass33-MemorySky.ps1' @('-EvidenceDirectory',$ev)
 Run 'Glass33-Sweep' 'Glass33-Sweep.ps1' @('-EvidenceDirectory',$ev)
 Run 'OwnTasteHoldout' 'OwnTasteHoldout.ps1'
 $prior=Get-Content "$ev/p/results.json" -Raw -Encoding UTF8|ConvertFrom-Json
 $report['prior']=$prior;$report['sky']=Get-Content "$ev/memory-sky.json" -Raw -Encoding UTF8|ConvertFrom-Json;$report['sweep']=Get-Content "$ev/sweep.json" -Raw -Encoding UTF8|ConvertFrom-Json
 foreach($f in $frozen){if((Get-FileHash (Join-Path $root $f.path)).Hash -ne $f.hash){throw 'Frozen file changed'}}
 $report['nativeContrast']=$prior.nativeLabelSamples
 $report['nativePassed']=($prior.nativeLabelSamples.Count -ge 9 -and @($prior.nativeLabelSamples|Where-Object minimum -lt 5.2).Count -eq 0)
 foreach($image in Get-ChildItem "$ev/p/prior" -Filter '0*.png'){if($image.BaseName -match '^0[1-9]-'){Copy-Item $image.FullName (Join-Path "$ev/screens" ($image.Name -replace '-v30','')) -Force}}
 $report['screenshots']=@(Get-ChildItem "$ev/screens" -Filter '*.png'|ForEach-Object Name)
 $report['skyContrast']=@(Get-ChildItem "$ev/screens" -Filter '*-native-ink.json'|ForEach-Object {Get-Content $_.FullName -Raw -Encoding UTF8|ConvertFrom-Json|ForEach-Object {$_}})
 $report['sweepPassAssertions']=$report.sweep.passLines
 $report['atLeast950Assertions']=$report.sweep.passLines -ge 950
 $report['scope']='All listed regressions plus offline repository sweep. Live cloud/model-download tests are not run. Historical frozen holdout failure is not waived.'
 $report.passed=$prior.passed -and $report.sky.passed -and $report.sweep.passed -and $report.nativePassed -and @($report.suites.Values|Where-Object {$_ -ne 0}).Count -eq 0
}finally{$report|ConvertTo-Json -Depth 14|Set-Content -Encoding UTF8 "$ev/results.json";Pop-Location}
& node (Join-Path $PSScriptRoot 'Glass33-Summarize.cjs')
if($LASTEXITCODE){throw 'Final evidence aggregation failed'}
if(!$report.passed){exit 1}
