param([string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$ev=if($EvidenceDirectory){$EvidenceDirectory}else{Join-Path $root 'build/v32-embodied-presence'}
$env:TEMP=Join-Path $ev 'temp';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=$ev
$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'qwen';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
[void][IO.Directory]::CreateDirectory($env:TEMP)
$report=[ordered]@{date=(Get-Date -Format o);baseline='18a954f';passed=$false;suites=[ordered]@{};scope='isolated real EXE/WebView2; deterministic speech offsets; procedural WebAudio'}
function Run($name,$file,$options=@()){
 $ErrorActionPreference='Continue'
 & powershell -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot $file) @options 2>&1 | ForEach-Object {$_.ToString()} | Set-Content -Encoding UTF8 (Join-Path $ev ($name+'.log'))
 $ErrorActionPreference='Stop';$report.suites[$name]=$LASTEXITCODE;Write-Host "$name · $LASTEXITCODE"
 if($LASTEXITCODE){throw ($name+' 失败。'+(Get-Content (Join-Path $ev ($name+'.log')) -Tail 8|Out-String))}
}
Push-Location $root
try{
 Run 'PriorRegression' 'Glass31-Acceptance.ps1' @('-EvidenceDirectory',(Join-Path $ev 'prior'))
 $prior=Get-Content (Join-Path $ev 'prior/results.json') -Raw -Encoding UTF8|ConvertFrom-Json
 if(!$prior.passed){throw '旧回归尚未全部通过'}
 foreach($p in $prior.suites.PSObject.Properties){$report.suites[$p.Name]=$p.Value}
 Run 'EmbodiedBargeIn' 'EmbodiedBargeIn.ps1' @('-EvidenceDirectory',$ev)
 Run 'Glass32-Embodied' 'Glass32-Embodied.ps1' @('-EvidenceDirectory',$ev)
 $report.suites['Glass32-Embodied.cjs']=0
 $report['session']=Get-Content "$ev/barge-in-session.json" -Raw -Encoding UTF8|ConvertFrom-Json
 $report['embodied']=Get-Content "$ev/embodied-checks.json" -Raw -Encoding UTF8|ConvertFrom-Json
 $report['restart']=Get-Content "$ev/embodied-restart.json" -Raw -Encoding UTF8|ConvertFrom-Json
 $report['nativeSpeech']=Get-Content "$ev/embodied-native.json" -Raw -Encoding UTF8|ConvertFrom-Json
 $report['contrast']=@($prior.contrast)+@(Get-ChildItem $ev -Filter '*-contrast.json'|ForEach-Object {$c=Get-Content $_.FullName -Raw -Encoding UTF8|ConvertFrom-Json;[ordered]@{scene=$_.BaseName;runs=$c.runs;minimum=$c.minimum;failures=$c.failures.Count}})
 if(@($report.contrast|Where-Object {$_.failures -gt 0 -or $_.minimum -lt 4.5}).Count){throw 'AA 取样不通过'}
 $report['nativeLabelSamples']=$prior.nativeLabelSamples;$report['layoutChecks']=$prior.layoutChecks
 $report['assets']=$prior.assets;$report['assetHashes']=$prior.assetHashes
 foreach($a in $report.assetHashes){if((Get-FileHash (Join-Path "$root/design/glass" $a.path)).Hash -ne $a.sha256 -or (Get-FileHash (Join-Path "$root/bin/Release/net8.0-windows/design/glass" $a.path)).Hash -ne $a.sha256){throw "发布资源不同步 $($a.path)"}}
 if($env:WHALECHAT_FREEZE_MANIFEST){
  # v36 explicitly migrates the historic freeze. Validate its complete current
  # file set and hashes instead of comparing approved edits with the old commit.
  & (Join-Path $PSScriptRoot 'Stage2Freeze.ps1') -ManifestPath $env:WHALECHAT_FREEZE_MANIFEST
 }elseif((git diff --name-only) -match '(OwnTaste\.cs|Stage2-Freeze\.json)$'){throw '冻结文件发生变动'}
 $report['screenshots']=@($prior.screenshots|ForEach-Object {'prior/'+$_})+@('01-speaking-presence.png','02-barge-in-listening.png','03-soundscape-dawn.png','03-soundscape-day.png','03-soundscape-dusk.png','03-soundscape-night.png','04-quiet-presence.png','05-borderless-photo.png','06-crisp-loupe-action.png','08-delivery-restart.png','09-native-speech-interrupted.png')
 $report['speechVoices']=@(Get-Content "$ev/speech-voices.json" -Raw -Encoding UTF8|ConvertFrom-Json)
 $report['boundary']='SpokenLength is the last engine-confirmed UTF-16 boundary, not an estimate of physical acoustic delivery.'
 $report.passed=$true
}finally{$report|ConvertTo-Json -Depth 10|Set-Content -Encoding UTF8 "$ev/results.json";Pop-Location}
