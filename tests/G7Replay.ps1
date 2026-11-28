param([switch]$LoadReplayHelpers,[string]$Report='G7-Replay.json')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'G4Cases.ps1') -HelpersOnly
$dir=Join-Path $root ('build\g7-replay-'+[guid]::NewGuid().ToString('N'))
$base=[datetime]::UtcNow.Date.AddDays(-6).AddMinutes(1)
function SnapshotFile($name,$original,$originalCard){
 $folder=Join-Path $dir $name;$null=New-Item -ItemType Directory -Path $folder
 $script:path=Join-Path $folder 'conversation.json'
 Copy-Item -LiteralPath $original -Destination $path
 $script:store=[WhaleChat.ChatStore]::new($path)
 Copy-Item -LiteralPath $originalCard -Destination $store.CardPath
 $script:card=[WhaleChat.CompanionProfiles]::Read($store.CardPath)
 if((Get-FileHash $original).Hash -ne (Get-FileHash $path).Hash -or (Get-FileHash $originalCard).Hash -ne (Get-FileHash $store.CardPath).Hash){throw 'fork mismatch'}
}
function RecordDay($day,$operation){
 $latest=@(Revisions)|Select-Object -Last 1
 [ordered]@{day=$day+1;date=$base.AddDays($day).ToString('yyyy-MM-dd');operation=$operation;stage=$(if($latest){$latest.Stage}else{'observing'});revision=$latest.Id;active=@(Active).Count;effect=$latest.EffectId}
}
function DesktopTurns($questions){
 $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 try{
  [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
  foreach($question in $questions){
   $w.FindName('Draft').Text=$question
   $w.FindName('Send').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
   $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
  }
 }finally{$w.Close()}
}
if($LoadReplayHelpers){return}
Setup 'week-start'
$common=@()
Evidence 0 directness 摄影 1;$common+=RecordDay 0 'photography feedback'
Evidence 1 directness 阅读 2;$common+=RecordDay 1 'reading feedback'
Evidence 2 directness 摄影 3;$common+=RecordDay 2 'third independent source'
$trial=@(Active)[0];$action=Use 3 $q;Command 3 approve $action.MessageId
$common+=RecordDay 3 'trial action and approval'
Check (($common.stage -join ',') -eq 'observing,observing,trial,adopted') 'trial and approval trace spans four distinct dates'
$original=$path;$originalCard=$store.CardPath;$forkHash=(Get-FileHash $path).Hash
$week=[ordered]@{}
foreach($branch in 'retain','exclude'){
 SnapshotFile ('week-'+$branch) $original $originalCard
 $days=@($common)
 if($branch -eq 'exclude'){Command 4 exclude $trial.Supports[0]}
 Tick 4;$days+=RecordDay 4 $branch
 $store=[WhaleChat.ChatStore]::new($path);Tick 5;$days+=RecordDay 5 'reopen and tick'
 $predicted=Choice (User 6 $q)
 DesktopTurns @($q)
 $answer=@($store.Load()|Where-Object {!$_.Mine -and !$_.ConsoleEvent})[-1]
 $days+=RecordDay 6 'same desktop question'
 $rows=$store.Load();Save $rows $base.AddDays(6);$store=[WhaleChat.ChatStore]::new($path)
 Check ($days.Count -eq 7 -and @($days.date|Select-Object -Unique).Count -eq 7) ("seven simulated calendar dates: "+$branch)
 Check (@($store.Load()|Where-Object {$_.MessageId -eq $action.MessageId}).Count -eq 1) ("original action remains exactly once: "+$branch)
 if($branch -eq 'retain'){
  Check ($predicted -and $answer.GrowthUse -eq $trial.Series -and $answer.Text -eq $predicted.Reply -and @(Active).Count -eq 1) 'retained direction determines the actual desktop reply'
 }else{
  Check (!$predicted -and !$answer.GrowthUse -and @(Active).Count -eq 0 -and @(Revisions)[-1].Stage -eq 'withdrawn') 'excluded source stays withdrawn after restart and normal desktop send'
 }
 $week[$branch]=[ordered]@{days=$days;answer=$answer.Text;answerId=$answer.MessageId;appliedSeries=$answer.GrowthUse}
}
Check ($week.retain.answer -ne $week.exclude.answer) 'same question and persona yield different observed replies after excluding one source'

Setup 'reading-start';Seed 0 directness 1
$questions=@('阅读：A《午后》：追逐动作；B《末班车》：生活细节。你会选哪本？','阅读：A《午后》：生活细节；B《末班车》：快速冲突。你会选哪本？')
# Freeze the same profile, trial and history before either branch sees a book description.
$original=$path;$originalCard=$store.CardPath;$readingHash=(Get-FileHash $path).Hash
$clock=[datetime]::UtcNow.AddMinutes(4);$attention=[WhaleChat.AttentionSnapshot]::new()
$reading=[ordered]@{}
foreach($branch in 'contrary','consistent'){
 SnapshotFile ('reading-'+$branch) $original $originalCard
 $opening=if($branch -eq 'contrary'){$questions[0]}else{'阅读：A《午后》：生活细节；B《末班车》：激烈动作。你会选哪本？'}
 DesktopTurns @($opening,$questions[1])
 $choices=@($store.Load()|Where-Object {$_.OwnChoice});Check ($choices.Count -eq 2) ("two desktop choices: "+$branch)
 $firstChoice=$choices[0];$lastChoice=$choices[1]
 $s=[WhaleChat.CompanionSession]::new($store)
 try{
  $s.Reload();foreach($i in 1..6){$null=$s.Tick($clock.AddSeconds(3*$i),$attention)}
  $pages=@($s.Snapshot()|Where-Object {$_.Practice})
  Check ($pages.Count -ge 1 -and $pages[0].Practice.Saved -and !$pages[0].Practice.Feedback) ("private exercise completed without user rating: "+$branch)
  $first=$pages[0].Practice
  $reading[$branch]=[ordered]@{opening=$opening;question=$questions[1];firstChoice=$firstChoice.MessageId;selectedBook=$lastChoice.OwnChoice.Options[$lastChoice.OwnChoice.Selected];material=$first.MaterialId;assessment=$first.Assessment;counter=$first.CounterSource;pages=$pages.Count;next=$(if($pages.Count -gt 1){$pages[1].Practice.Executor});note=$first.Note}
 }finally{$s.Dispose()}
 if($branch -eq 'contrary'){
  $rows=$store.Load();$null=[WhaleChat.OwnTaste]::Revoke($rows,$firstChoice.OwnChoice.Id);$store.Save($rows)
  $again=$store.Load()
  Check (@($again|Where-Object {$_.Practice -and !$_.ContextBlocked}).Count -eq 0 -and @($again|Where-Object {$_.Growth -and !$_.ContextBlocked}).Count -eq 1 -and @(Active).Count -eq 1) 'revocation blocks dependent exercises and keeps the independent trial'
 }
}
Check ($reading.contrary.selectedBook -eq $reading.consistent.selectedBook -and $reading.contrary.counter -eq $reading.contrary.firstChoice) 'same final book and choice with a traceable earlier counterexample'
Check ($reading.contrary.assessment -eq 'revise' -and $reading.contrary.next -eq 'clarify' -and !$reading.consistent.counter -and $reading.consistent.assessment -eq 'keep' -and $reading.consistent.pages -eq 1) 'changing only the earlier comparison changes the next exercise'
$role=[WhaleChat.RoleplayState]::new();$role.Status='active';$role.SessionId='synthetic'
$feedback=[WhaleChat.SemanticLearning].GetMethod('Feedback',[Reflection.BindingFlags]'Static,NonPublic')
$scopeResults=@()
foreach($outside in $true,$false){
 $m=[WhaleChat.ScopePolicy]::Classify('以后阅读讨论请你直接一点。',$role,$outside)
 $candidate=$feedback.Invoke($null,@($m,$card,'none',$null,$false))
 $scopeResults+=[ordered]@{scope=$m.Scope;candidate=$candidate.Field}
}
Check ($scopeResults[0].candidate -eq 'directness' -and !$scopeResults[1].candidate -and $scopeResults[1].scope -eq 'roleplay') 'identical words produce a candidate only outside the role'
[ordered]@{simulated=$true;weekFork=$forkHash;series=$trial.Series;excluded=$trial.Supports[0];question=$q;week=$week;readingFork=$readingHash;reading=$reading;scope=$scopeResults}|ConvertTo-Json -Depth 9|Set-Content (Join-Path (Join-Path $root 'build') $Report) -Encoding UTF8
