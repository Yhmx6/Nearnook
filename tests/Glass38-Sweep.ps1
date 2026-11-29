param([string]$EvidenceDirectory='D:\WhaleChat\build\v38',[switch]$BeforeFreeze)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent;$ev=$EvidenceDirectory;$work=Join-Path $ev 't/r'
$env:TEMP=Join-Path $ev 't';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=Join-Path $ev 't';$env:WHALECHAT_QWEN_ROOT=Join-Path $root 'build/v36/qwen';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
foreach($dir in 'tests','build','build/real-scenes-data/coco128/images/train2017'){[void][IO.Directory]::CreateDirectory((Join-Path $work $dir))}
Get-ChildItem $PSScriptRoot -File|Copy-Item -Destination (Join-Path $work 'tests') -Force
foreach($dll in 'WhaleChat.Fixture.dll','WhaleChat.PowerShell.dll'){Copy-Item (Join-Path $root "build/$dll") (Join-Path $work "build/$dll") -Force}
Copy-Item (Join-Path $root 'design/glass/wallpapers/coast-day.jpg') (Join-Path $work 'build/real-scenes-data/coco128/images/train2017/01.jpg') -Force
Copy-Item (Join-Path $root 'design/glass/wallpapers/mountain-dawn.jpg') (Join-Path $work 'build/real-scenes-data/coco128/images/train2017/02.jpg') -Force
& node (Join-Path $PSScriptRoot 'Glass36-PhotoFixtures.cjs') $ev $work
if($LASTEXITCODE){throw 'Isolated photo fixtures failed provenance checks'}
$names=@('ModelSmoke','CharacterSmoke','WindowSmoke','LocalServiceSmoke','AgencyCases','ClassicReading','CompanionTone','ControlDesk','CrossPhotoPair','DecisionLoopCases','DecisionCost','DisagreementCases','EverydayAttributeBoundary','EverydayReassignment','EverydaySimilarity','G3Desktop','G4Cases','G5Cases','G6Desktop','G7Replay','LifeCases','MemoryConsistency','MemoryProfilesEdges','MemoryProfilesRelease','MemorySky','MechanismAudit','MechanismRepair','NaturalGrowthContracts','NaturalGrowthListening','NaturalGrowthUse','OwnTasteCases','PersonalBooks','PhotoClarificationReplay','PhotoClarificationScope','PhotoReferenceBounds','PhotoReferenceDesktop','PhotoReferenceVision','PhotoTasteCases','ProfileCases','RecallCases','RoleplayCases','SlowReading','VisionConfig','WhalePersonaDesktop','WishCases','WorldReading','MemoryComparison','BookDiscovery')
$names+=@('RealScenesContracts','RealScenesReplay','IdentityLedger','MemoryCorrectionRecall','OwnTasteParsing','PhotoReferenceSynonyms','RealScenesInteractionReplay')
if(!$BeforeFreeze){$names+=@('OwnTasteHoldout','OwnTasteHoldoutV2','OwnTasteHoldoutV3')}
if(!$BeforeFreeze){$names+=@('Glass37-HandwritingAndAurora','Glass38-GeometryAndUnification')}
$extra=@{ModelSmoke=@('-FixtureKeys');WishCases=@('-FixtureKeys');EverydayAttributeBoundary=@('-AssemblyPath',(Join-Path $work 'build/WhaleChat.PowerShell.dll'));MemoryComparison=@('-AssemblyPath',(Join-Path $work 'build/WhaleChat.PowerShell.dll'));MechanismAudit=@('-Verify')}
$extra['OwnTasteHoldout']=@('-ManifestPath',(Join-Path $root 'build/Stage2-Freeze.json'))
$extra['OwnTasteHoldoutV2']=@('-ManifestPath',(Join-Path $root 'build/Stage2-Freeze.json'))
$extra['OwnTasteHoldoutV3']=@('-ManifestPath',(Join-Path $root 'build/Stage2-Freeze.json'))
$extra['RealScenesReplay']=@('-Capture','Isolated')
$extra['RealScenesInteractionReplay']=@('-EvidenceDirectory',$ev)
$extra['Glass37-HandwritingAndAurora']=@('-EvidenceDirectory',(Join-Path $ev 't/h37'))
$extra['Glass38-GeometryAndUnification']=@('-EvidenceDirectory',(Join-Path $ev 't/h'))
$results=[Collections.Generic.List[object]]::new()
Push-Location $work
try{
 foreach($name in $names){
  $log=Join-Path $work ($name+'.log');$watch=[Diagnostics.Stopwatch]::StartNew();$params=$extra[$name]
  $ErrorActionPreference='Continue'
  $scriptFile=if($name -in @('Glass37-HandwritingAndAurora','Glass38-GeometryAndUnification')){Join-Path $PSScriptRoot ($name+'.ps1')}else{Join-Path $work "tests/$name.ps1"}
  & powershell -NoProfile -STA -ExecutionPolicy Bypass -File $scriptFile @params 2>&1|ForEach-Object {$_.ToString()}|Set-Content -Encoding UTF8 $log
  $code=$LASTEXITCODE;$ErrorActionPreference='Stop';$watch.Stop();$lines=@(Get-Content $log -Encoding UTF8)
  if($name -eq 'RealScenesReplay'){
   $replay=Get-Content (Join-Path $work 'build/RealScenes-Release-deck.json') -Raw -Encoding UTF8|ConvertFrom-Json
   Copy-Item (Join-Path $work 'build/RealScenes-Release-deck.json') (Join-Path $ev 'photo-isolated.json') -Force
   if($replay.captures -ne 'Isolated' -or $replay.results.Count -ne 8 -or @($replay.results|Where-Object {!$_.success}).Count){$code=1}
  }
  $pass=@($lines|Where-Object {$_ -match '^PASS\b'}).Count
  $results.Add([pscustomobject][ordered]@{suite=$name;exit=$code;passLines=$pass;seconds=[Math]::Round($watch.Elapsed.TotalSeconds,2);log="t/r/$name.log"})
  Write-Output "$name · $code · $pass PASS lines"
 }
}finally{
 Pop-Location
 [ordered]@{passed=(@($results|Where-Object exit -ne 0).Count -eq 0);suites=$results;passLines=($results|Measure-Object passLines -Sum).Sum;scope='synthetic archives and actual isolated Qwen; no personal archive access';beforeFreeze=[bool]$BeforeFreeze}|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 (Join-Path $ev 'sweep.json')
}
if(@($results|Where-Object exit -ne 0).Count){exit 1}
