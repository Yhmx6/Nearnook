param([string]$EvidenceDirectory='D:\WhaleChat\build\v35')
$ErrorActionPreference='Stop';$root=Split-Path $PSScriptRoot -Parent;$ev=$EvidenceDirectory
$env:TEMP=Join-Path $ev 't';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=$ev;$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'q';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
[void][IO.Directory]::CreateDirectory($env:TEMP);[void][IO.Directory]::CreateDirectory("$ev/screens")
$own=(Get-FileHash (Join-Path $root 'src/Companion/OwnTaste.cs')).Hash
$report=[ordered]@{date=(Get-Date -Format o);baseline='76a9bb3';passed=$false;suites=[ordered]@{};scope='Isolated local HTTP clients, real EXE WebView2, prior desktop and repository suites. No live external model or physical device claim.'}
function Run($name,$file,$options=@()){
 $ErrorActionPreference='Continue'
 & powershell -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $file) @options 2>&1|ForEach-Object {$_.ToString()}|Set-Content -Encoding UTF8 "$ev/$name.log"
 $report.suites[$name]=$LASTEXITCODE;$ErrorActionPreference='Stop';Write-Host "$name · $LASTEXITCODE"
 $report|ConvertTo-Json -Depth 18|Set-Content -Encoding UTF8 "$ev/results.json"
}
Push-Location $root
try {
 Run 'PriorRegression' 'Glass32-Acceptance.ps1' @('-EvidenceDirectory',"$ev/p")
 Run 'Glass35-CommandPalette' 'Glass35-CommandPalette.ps1' @('-EvidenceDirectory',$ev)
 Run 'CompanionSyncClients' 'CompanionSyncClients.ps1' @('-EvidenceDirectory',$ev)
 Run 'Glass34-VisualContracts' 'Glass34-VisualContracts.ps1' @('-EvidenceDirectory',$ev)
 Run 'Glass34-Bookshelf' 'Glass34-Bookshelf.ps1' @('-EvidenceDirectory',$ev)
 Run 'Glass33-MemorySky' 'Glass33-MemorySky.ps1' @('-EvidenceDirectory',$ev)
 Run 'RepositorySweep' 'Glass33-Sweep.ps1' @('-EvidenceDirectory',$ev)
 Run 'OwnTasteHoldout' 'OwnTasteHoldout.ps1'
 $report['ownTasteUnchanged']=$own -eq (Get-FileHash (Join-Path $root 'src/Companion/OwnTaste.cs')).Hash
 foreach($entry in @(@('prior','p/results.json'),@('sync','sync-clients.json'),@('bookshelf','bookshelf-checks.json'),@('bookshelfRestart','bookshelf-restart.json'),@('sky','memory-sky.json'),@('sweep','sweep.json'))){$p=Join-Path $ev $entry[1];if(Test-Path $p){$report[$entry[0]]=Get-Content $p -Raw -Encoding UTF8|ConvertFrom-Json}}
 Get-ChildItem "$ev/p/prior" -Filter '0*.png'|Where-Object {$_.BaseName -match '^0[1-9]-'}|ForEach-Object {Copy-Item $_.FullName (Join-Path "$ev/screens" ($_.Name -replace '-v30','')) -Force}
 $report['screenshots']=@(Get-ChildItem "$ev/screens" -Filter '*.png'|ForEach-Object Name)
 $report['nativeContrast']=$report.prior.nativeLabelSamples
 $report['v34Passed']=$report.suites.CompanionSyncClients -eq 0 -and $report.suites.'Glass34-VisualContracts' -eq 0 -and $report.suites.'Glass34-Bookshelf' -eq 0 -and $report.suites.'Glass33-MemorySky' -eq 0 -and $report.ownTasteUnchanged
 $report.passed=$report.v34Passed -and @($report.suites.Values|Where-Object {$_ -ne 0}).Count -eq 0
}finally{$report|ConvertTo-Json -Depth 18|Set-Content -Encoding UTF8 "$ev/results.json";Pop-Location}
& node (Join-Path $PSScriptRoot 'Glass35-Summarize.cjs')
if($LASTEXITCODE){throw 'Final evidence aggregation failed'}
if(!$report.passed){exit 1}
