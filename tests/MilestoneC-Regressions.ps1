param([string]$Group='all',[string]$RunDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if(!$RunDirectory){$RunDirectory=Join-Path $root ('build/milestone-c/replay-'+[guid]::NewGuid().ToString('N'))}
[void][IO.Directory]::CreateDirectory((Join-Path $RunDirectory 'build/milestone-a'))
$suite=Join-Path $RunDirectory 'tests'
[void][IO.Directory]::CreateDirectory($suite)
Get-ChildItem -LiteralPath $PSScriptRoot -File | Copy-Item -Destination $suite -Force
foreach($dll in 'WhaleChat.PowerShell.dll','WhaleChat.Fixture.dll'){Copy-Item -LiteralPath (Join-Path $root ('build/'+$dll)) -Destination (Join-Path $RunDirectory 'build') -Force}
$work=(Resolve-Path $RunDirectory).Path
$imageDir='build/real-scenes-data/coco128/images/train2017'
$inputDir=Join-Path $work $imageDir
[void][IO.Directory]::CreateDirectory($inputDir)
# The diary replay requires one real JPEG. The bundled scenery also works on a clean checkout.
$sample=Get-ChildItem (Join-Path $root $imageDir) -Filter '*.jpg' -ErrorAction SilentlyContinue | Sort-Object Name | Select-Object -First 1
$jpeg=if($sample){$sample.FullName}else{Join-Path $root 'design/companion-ui/assets/mountain.jpg'}
Copy-Item -LiteralPath $jpeg -Destination (Join-Path $inputDir 'fixture.jpg') -Force
$dll=Join-Path $work 'build/WhaleChat.PowerShell.dll'
$extra=@{
 EverydayAttributeCorrection=@('-AssemblyPath',$dll)
 DecisionReplay=@('-AssemblyPath',$dll,'-Report',(Join-Path $work 'build/Decision.json'))
 EverydayVoice=@('-ReportPath',(Join-Path $work 'build/Voice.json'))
 ReadingDateRecall=@('-Desktop')
}
$groups=@{
 '1'=@('MilestoneA-Acceptance','EverydaySimilarDays','EverydayBoundaries','EverydayAttributeCorrection','EverydayDatedClarification')
 '2'=@('EverydayContinuity','EverydayTransfer','EverydayTransferFresh','EverydayVoice','EverydayQuotedCorrection','EverydayReassignmentContext')
 '3'=@('PreferenceConversation','ThinkingStream','MixedIntentCases','IdentityLedger','EverydayCorrectionContext')
 '4'=@('DiaryRecall','MemoryConflictReplay','ReadingDateRecall','WindowContextReplay','DecisionReplay')
}
$names=if($Group -eq 'all'){$groups.Keys|Sort-Object|ForEach-Object {$groups[$_]}}else{$groups[$Group]}
Push-Location $work
try{
 foreach($name in $names){
  $parameters=$extra[$name]
  & powershell -NoProfile -STA -ExecutionPolicy Bypass -File ("tests/"+$name+".ps1") @parameters *> ($name+'.log')
  if($LASTEXITCODE){throw ("回归失败 "+$name+" "+(Get-Content ($name+'.log') -Tail 8 | Out-String))}
  if($name -eq 'DecisionReplay'){
   $decisions=Get-Content 'build/Decision.json' -Raw -Encoding utf8 | ConvertFrom-Json
   if($decisions.Count -ne 9){throw '调度回放缺少步骤'}
   $baseline=Join-Path $root 'build/WindowContext-Decision.json'
   if(Test-Path $baseline){
    $expected=Get-Content $baseline -Raw -Encoding utf8|ConvertFrom-Json
    if((ConvertTo-Json $expected -Depth 6 -Compress) -cne (ConvertTo-Json $decisions -Depth 6 -Compress)){throw '调度结果与基线不同'}
   }
  }
  Write-Output ("PASS "+$name)
 }
}finally{Pop-Location}

