param([string]$EvidenceDirectory='D:\WhaleChat\build\v33')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent;$ev=$EvidenceDirectory;$work=Join-Path $ev 'r'
$env:TEMP=Join-Path $ev 't';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=$ev;$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'q';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
foreach($dir in 'tests','build','build/real-scenes-data/coco128/images/train2017'){[void][IO.Directory]::CreateDirectory((Join-Path $work $dir))}
Get-ChildItem $PSScriptRoot -File|Copy-Item -Destination (Join-Path $work 'tests') -Force
foreach($dll in 'WhaleChat.Fixture.dll','WhaleChat.PowerShell.dll'){Copy-Item (Join-Path $root "build/$dll") (Join-Path $work "build/$dll") -Force}
Copy-Item (Join-Path $root 'design/glass/wallpapers/coast-day.jpg') (Join-Path $work 'build/real-scenes-data/coco128/images/train2017/01.jpg') -Force
Copy-Item (Join-Path $root 'design/glass/wallpapers/mountain-dawn.jpg') (Join-Path $work 'build/real-scenes-data/coco128/images/train2017/02.jpg') -Force
 # Replay previously captured synthetic photo descriptions; never open provider settings.
 $capture=Get-Content (Join-Path $root 'build/RealScenes-Capture-Release.json') -Raw -Encoding UTF8|ConvertFrom-Json
 foreach($c in $capture.captures){
  $source=[IO.Path]::GetFullPath($c.path)
  if(!$source.StartsWith((Join-Path $root 'build\'),[StringComparison]::OrdinalIgnoreCase)){throw 'Photo fixture outside workspace build'}
  $destination=Join-Path $work ('build/photo-'+$c.order+'.json');Copy-Item -LiteralPath $source -Destination $destination -Force;$c.path=$destination
 }
 $capture|ConvertTo-Json -Depth 16|Set-Content -Encoding UTF8 (Join-Path $work 'build/RealScenes-Capture-Release.json')
$names=@('ModelSmoke','CharacterSmoke','WindowSmoke','LocalServiceSmoke','AgencyCases','ClassicReading','CompanionTone','ControlDesk','CrossPhotoPair','DecisionLoopCases','DecisionCost','DisagreementCases','EverydayAttributeBoundary','EverydayReassignment','EverydaySimilarity','G3Desktop','G4Cases','G5Cases','G6Desktop','G7Replay','LifeCases','MemoryConsistency','MemoryProfilesEdges','MemoryProfilesRelease','MemorySky','MechanismAudit','MechanismRepair','NaturalGrowthContracts','NaturalGrowthListening','NaturalGrowthUse','OwnTasteCases','PersonalBooks','PhotoClarificationReplay','PhotoClarificationScope','PhotoReferenceBounds','PhotoReferenceDesktop','PhotoReferenceVision','PhotoTasteCases','ProfileCases','RecallCases','RoleplayCases','SlowReading','VisionConfig','WhalePersonaDesktop','WishCases','WorldReading','MemoryComparison','BookDiscovery')
$names+=@('RealScenesContracts','RealScenesReplay')
$extra=@{ModelSmoke=@('-FixtureKeys');WishCases=@('-FixtureKeys');EverydayAttributeBoundary=@('-AssemblyPath',(Join-Path $work 'build/WhaleChat.PowerShell.dll'));MemoryComparison=@('-AssemblyPath',(Join-Path $work 'build/WhaleChat.PowerShell.dll'));MechanismAudit=@('-Verify')}
$results=[Collections.Generic.List[object]]::new()
Push-Location $work
try{
 foreach($name in $names){
  $log=Join-Path $work ($name+'.log');$watch=[Diagnostics.Stopwatch]::StartNew();$params=$extra[$name]
  $ErrorActionPreference='Continue'
  & powershell -NoProfile -STA -ExecutionPolicy Bypass -File (Join-Path $work "tests/$name.ps1") @params 2>&1|ForEach-Object {$_.ToString()}|Set-Content -Encoding UTF8 $log
  $code=$LASTEXITCODE;$ErrorActionPreference='Stop';$watch.Stop();$lines=@(Get-Content $log -Encoding UTF8)
  $pass=@($lines|Where-Object {$_ -match '^PASS\b'}).Count
  $results.Add([pscustomobject][ordered]@{suite=$name;exit=$code;passLines=$pass;seconds=[Math]::Round($watch.Elapsed.TotalSeconds,2);log="r/$name.log"})
  Write-Output "$name · $code · $pass assertions"
 }
 # Diagnostic only: run exactly the original cases on today's binary, separately
 # from the unchanged historical freeze gate executed by Glass33-Acceptance.
 $diagnostic=Get-Content (Join-Path $PSScriptRoot 'OwnTasteHoldout.ps1') -Raw -Encoding UTF8
 $diagnostic=$diagnostic -replace '(?m)^\$manifest=.*\r?\n','' -replace '(?m)^foreach\(\$entry in \$manifest\).*\r?\n',''
 $diagnostic=$diagnostic.Replace('frozen_implementation=$true','frozen_implementation=$false;diagnostic_current_binary=$true').Replace('build\Stage2-MusicHoldout.json','build\Holdout-Diagnostic.json')
 $diagnosticFile=Join-Path $work 'tests/OwnTasteHoldoutDiagnostic.ps1';[IO.File]::WriteAllText($diagnosticFile,$diagnostic,[Text.UTF8Encoding]::new($true))
 & powershell -NoProfile -ExecutionPolicy Bypass -File $diagnosticFile > (Join-Path $ev 'holdout-diagnostic.log')
}finally{
 Pop-Location
 [ordered]@{passed=(@($results|Where-Object exit -ne 0).Count -eq 0);suites=$results;passLines=($results|Measure-Object passLines -Sum).Sum;scope='offline fixture suites; helper-only scripts covered by their parent; live provider/Qwen suites excluded to protect user data'}|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 (Join-Path $ev 'sweep.json')
}
if(@($results|Where-Object exit -ne 0).Count){exit 1}
