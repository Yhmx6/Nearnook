param([string]$EvidenceDirectory='D:\WhaleChat\build\v36')
$ErrorActionPreference='Stop';$root=Split-Path $PSScriptRoot -Parent
$evidence=$EvidenceDirectory;$report=[ordered]@{passed=$false;modes=[ordered]@{}}
function Run($name,$argsList,$suffix){
 $log=Join-Path $evidence ("photo-$name.log");$ErrorActionPreference='Continue'
 & powershell -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'RealScenesReplay.ps1') @argsList 2>&1|ForEach-Object {$_.ToString()}|Set-Content -Encoding UTF8 $log
 $code=$LASTEXITCODE;$ErrorActionPreference='Stop'
 $file=Join-Path $root ("build/RealScenes-Release-deck$suffix.json")
 Copy-Item -LiteralPath $file -Destination (Join-Path $evidence "photo-$name.json") -Force
 $r=Get-Content -LiteralPath $file -Raw -Encoding UTF8|ConvertFrom-Json
 $report.modes[$name]=[ordered]@{exit=$code;passed=@($r.results|Where-Object success).Count;total=$r.results.Count;result="photo-$name.json"}
 return $r
}
try{
 $raw=Run 'raw' @() ''
 $failed=@($raw.results|Where-Object {!$_.success})
 if($report.modes.raw.exit -ne 1 -or $raw.results.Count -ne 8 -or $failed.Count -ne 1){throw 'Raw uncertainty contract changed'}
 $case=$failed[0];$last=$case.trace[-1]
 if($case.order -ne 0 -or $case.pair -ne 'cafe' -or $case.lastStep -ne 'clarify release after restart' -or
    $last.action -ne 'ask-resume' -or $last.keys.Count -ne 2 -or $last.keys -cnotcontains $case.target -or $last.keys -cnotcontains $case.other -or
    $case.clicks.Count -or $case.rephrases.Count){throw 'Raw missing-cue input must ask about both photos, without guessing'}
 $capture=Get-Content (Join-Path $root 'build/RealScenes-Capture-Release.json') -Raw -Encoding UTF8|ConvertFrom-Json
 $photo=($capture.captures|Where-Object order -eq 0).photos|Where-Object id -eq 605
 if($photo.description.Contains('蓝碟') -or $photo.cues -contains '蓝碟'){throw 'Raw fixture unexpectedly contains the missing cue'}
 $report['rawSafeAbstention']=$true;Write-Host 'PASS raw order-0 missing cue asks ask-resume on exactly 2 photos'
 $words=Run 'more-words' @('-MoreWords') '-dialogue'
 $cafe=$words.results|Where-Object {$_.order -eq 0 -and $_.pair -eq 'cafe'}
 $declared=(Import-Csv -Delimiter ([char]9) -Encoding UTF8 (Join-Path $PSScriptRoot 'RealScenes-clarifications.tsv')|Where-Object id -eq 605).text
 if($report.modes.'more-words'.exit -ne 0 -or $report.modes.'more-words'.passed -ne 8 -or $words.results.Count -ne 8 -or $cafe.rephrases -cnotcontains $declared){throw 'Declared follow-up must resolve all 8 replays'}
 Write-Host 'PASS declared MoreWords follow-up resolves 8/8'
 $pick=Run 'allow-pick' @('-AllowPick') '-with-pick'
 $cafe=$pick.results|Where-Object {$_.order -eq 0 -and $_.pair -eq 'cafe'}
 if($report.modes.'allow-pick'.exit -ne 0 -or $report.modes.'allow-pick'.passed -ne 8 -or $pick.results.Count -ne 8 -or !$cafe.clicks.Count -or @($cafe.trace|Where-Object input -eq '[点选照片]').Count -ne 1){throw 'Real thumbnail choice must resolve all 8 replays'}
 Write-Host 'PASS AllowPick thumbnail action resolves 8/8'
 $report.passed=$true
}finally{$report|ConvertTo-Json -Depth 7|Set-Content -Encoding UTF8 (Join-Path $evidence 'photo-interaction-contracts.json')}
