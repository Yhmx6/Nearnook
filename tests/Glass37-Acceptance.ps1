param([string]$EvidenceDirectory='D:\WhaleChat\build\v37')
$ErrorActionPreference='Stop';$root=Split-Path $PSScriptRoot -Parent
$ev=[IO.Path]::GetFullPath($EvidenceDirectory)
if($ev -ne (Join-Path $root 'build\v37')){throw 'v37 acceptance uses its dedicated workspace sandbox'}
$env:TEMP=Join-Path $ev 't';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=$env:TEMP
$env:WHALECHAT_QWEN_ROOT=Join-Path $root 'build/v36/qwen';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
$env:WHALECHAT_FREEZE_MANIFEST=Join-Path $root 'build/Stage2-Freeze.json'
[void][IO.Directory]::CreateDirectory($env:TEMP);[void][IO.Directory]::CreateDirectory("$ev/screens")
$report=[ordered]@{milestone='v37';date=(Get-Date -Format o);passed=$false;suites=[ordered]@{};scope='Isolated synthetic archives, actual local Qwen, real EXE/WebView2; no personal archive access.'}
function Save {$report|ConvertTo-Json -Depth 20|Set-Content -Encoding UTF8 "$ev/results.json"}
function Run($name,$file,$options=@()){
 $ErrorActionPreference='Continue'
 & powershell -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $file) @options 2>&1|ForEach-Object {$_.ToString()}|Set-Content -Encoding UTF8 "$ev/$name.log"
 $code=$LASTEXITCODE;$ErrorActionPreference='Stop';$report.suites[$name]=$code;Save;Write-Host "$name : $code"
}
Push-Location $root
try{
 Run 'FreezeBefore' 'Stage2Freeze.ps1' @('-ManifestPath',$env:WHALECHAT_FREEZE_MANIFEST)
 if($report.suites.FreezeBefore -ne 0){throw 'Current freeze integrity must pass before acceptance'}
 Run 'PriorRegression' 'Glass32-Acceptance.ps1' @('-EvidenceDirectory',"$ev/t/p")
 Run 'CompanionSyncClients' 'CompanionSyncClients.ps1' @('-EvidenceDirectory',"$ev/t/s")
 Run 'Glass34-VisualContracts' 'Glass34-VisualContracts.ps1' @('-EvidenceDirectory',"$ev/t/v")
 Run 'Glass34-Bookshelf' 'Glass34-Bookshelf.ps1' @('-EvidenceDirectory',"$ev/t/b")
 Run 'Glass33-MemorySky' 'Glass33-MemorySky.ps1' @('-EvidenceDirectory',"$ev/t/k")
 Run 'Glass35-CommandPalette' 'Glass35-CommandPalette.ps1' @('-EvidenceDirectory',"$ev/t/c")
 Run 'RepositorySweep' 'Glass37-Sweep.ps1' @('-EvidenceDirectory',$ev)
 [ordered]@{exit=$report.suites.RepositorySweep;finished=(Get-Date -Format o);log='RepositorySweep.log'}|ConvertTo-Json|Set-Content -Encoding UTF8 "$ev/full-sweep-exit.json"
 Run 'FreezeAfter' 'Stage2Freeze.ps1' @('-ManifestPath',$env:WHALECHAT_FREEZE_MANIFEST)
}finally{Save;Pop-Location}
& node (Join-Path $PSScriptRoot 'Glass37-Summarize.cjs') $ev
if($LASTEXITCODE){exit $LASTEXITCODE}
