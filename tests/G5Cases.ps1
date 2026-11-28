$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'G4Cases.ps1') -HelpersOnly
$dir=Join-Path $root ('build\g5-fixture-'+[guid]::NewGuid().ToString('N'))
$attention=[WhaleChat.AttentionSnapshot]::new()
function OpenSession {
 $script:s=[WhaleChat.CompanionSession]::new($store);$s.Reload()
 $script:time=[datetime]::UtcNow.AddMinutes(4)
}
function Step { $script:time=$time.AddSeconds(3);$s.Tick($time,$attention) }
function Pages { $s.Snapshot()|Where-Object {$_.Practice} }
function Experience($outcome){$s.Snapshot()|Where-Object {$_.Experience -and $_.Experience.Scope -like 'practice:*' -and $_.Experience.Outcome -eq $outcome}}
function Options {
 $type=[WhaleChat.PracticePage].Assembly.GetType('WhaleChat.DevelopmentDirection')
 $type.GetMethod('Options',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,@($s.Snapshot(),$s.ReadProfile(),$time))
}
function NewPractice($name){Setup $name;Seed 0 initiative 1;OpenSession}
function RunPractice {foreach($i in 1..3){$null=Step}}
NewPractice 'interrupt'
$attention.HasDraft=$true;$null=Step
Check (@(Pages).Count -eq 0) 'typing precedes planning'
$attention.HasDraft=$false
Check ((Step).Kind -eq 'PracticePlan') 'idle scheduler proposes a practice without a chat command'
$page=@(Pages)[0];$growth=@(Active)[0]
Check ($page.Practice.Hypothesis -eq $growth.Id -and $page.Goal.BasisSources.Count -ge 3 -and !$page.Practice.Note) 'goal points to exact growth revision and independent evidence'
$d=Step;Check ($d.Kind -eq 'ContinueWork' -and $d.Outcome -eq 'selected') 'registered work must receive a run ID'
Check (!$s.CompleteActivity($d.ActionId,'succeeded')) 'generic executor cannot acknowledge a practice as complete'
$attention.HasDraft=$true;$null=Step
Check (@(Pages)[0].ActivityState -eq 'paused' -and @(Experience 'interrupted').Count -eq 1 -and @(Experience 'failed').Count -eq 0) 'typing interrupts the run without recording a failure'
$attention.HasDraft=$false;$s.Dispose();OpenSession
Check ((Step).Kind -eq 'PracticeResume') 'restart resumes the same incomplete practice'
$null=Step;$d=Step;$page=@(Pages)[0]
Check ($d.Kind -eq 'PracticeSaved' -and $page.Practice.Note -and $page.Practice.Saved -and $page.ActivityState -eq 'done') 'scheduler writes a concrete opening question and a saved result'
Check (@(Experience 'succeeded').Count -eq 1 -and !$page.Practice.Feedback -and @(Active)[0].Stage -eq 'trial') 'completion, user opinion and demonstrated growth stay distinct'
$null=$s.Tick($time,$attention);$null=Step
Check (@(Pages).Count -eq 1 -and @(Experience 'succeeded').Count -eq 1) 'repeat tick cannot duplicate a page or receipt'
$original=$path;$originalCard=$store.CardPath;$id=$page.MessageId;$material=$page.Practice.MaterialId;$s.Dispose()
foreach($decision in 'keep','revise','stop'){
 $copyDir=Join-Path $dir ("branch-"+$decision);$null=New-Item -ItemType Directory -Path $copyDir
 $path=Join-Path $copyDir 'conversation.json';Copy-Item -LiteralPath $original -Destination $path
 $store=[WhaleChat.ChatStore]::new($path);Copy-Item -LiteralPath $originalCard -Destination $store.CardPath
 OpenSession;$s.ReviewPractice($id,$decision);$s.ReviewPractice($id,$decision);RunPractice;$all=@(Pages)
 if($decision -eq 'revise'){
  Check ($all.Count -eq 2 -and $all[1].Practice.PreviousWork -eq $id -and $all[1].Practice.Executor -eq 'clarify' -and $all[1].Practice.MaterialId -eq $material) 'same material plus adjustment feedback selects a different exercise'
  Check ($all[1].Practice.Note -ne $all[0].Practice.Note -and $all[1].Practice.Note.Contains('先听我的判断')) 'revised exercise produces a different saved page'
  $s.ReviewPractice($all[1].MessageId,'revise');RunPractice
  Check (@(Pages).Count -eq 2 -and @(Options).Count -eq 0) 'second adjustment ends the bounded experiment'
 }else{
  Check ($all.Count -eq 1 -and $all[0].Practice.Feedback -eq $decision -and @(Options).Count -eq 0) ("same material with "+$decision+" closes this direction")
 }
 $s.Dispose()
}
Setup 'missing';Seed 0 directness 1;OpenSession;RunPractice
Check (@(Options).Count -eq 1 -and @(Pages).Count -eq 0 -and @(Experience 'succeeded').Count -eq 0) 'missing comparison material keeps direction pending without a completion'
$s.Dispose();Seed 4 initiative 10;Seed 8 exploration 20;OpenSession;RunPractice
Check (@(Options).Count -eq 2 -and @(Pages).Count -eq 1 -and @(Pages)[0].Practice.Field -eq 'initiative') 'one executable main direction and one reserve across three hypotheses'
$s.Dispose()
NewPractice 'stop';$null=Step;$d=Step;$s.ReviewPractice(@(Pages)[0].MessageId,'stop');RunPractice
Check (@(Pages)[0].ActivityState -eq 'cancelled' -and !@(Pages)[0].Practice.Note -and !$s.CompleteActivity($d.ActionId,'succeeded')) 'stop cancels selected work and rejects late success'
$s.Dispose()
NewPractice 'withdraw';$null=Step;$null=Step;$hyp=@(Active)[0]
$s.CorrectGrowth('exclude',$hyp.Supports[0],$card.ProfileRevisionId)
Check (@(Pages)[0].ContextBlocked -and @(Pages)[0].ActivityState -eq 'withdrawn' -and @(Experience 'succeeded').Count -eq 0) 'excluding a growth source atomically withdraws pending practice'
$s.Dispose()
NewPractice 'concurrent';$peer=[WhaleChat.CompanionSession]::new($store);$peer.Reload();$null=Step
$conflict=$peer.Tick($time,$attention);$time=$time.AddMinutes(2);$null=$peer.Tick($time,$attention);$null=$peer.Tick($time.AddSeconds(4),$attention)
Check (!$conflict.Error -and @($peer.Snapshot()|Where-Object {$_.Practice}).Count -eq 1 -and @($peer.Snapshot()|Where-Object {$_.Experience.Outcome -eq 'succeeded'}).Count -eq 1) 'concurrent scheduler reloads the winning plan and completes it exactly once'
$peer.Dispose();$s.Dispose()
NewPractice 'settings';$null=Step;$null=Step
$card.Deep.Learning.Enabled=$false;$card=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'pause')
$null=Step
Check (@(Pages)[0].ActivityState -eq 'withdrawn' -and !@(Pages)[0].Practice.Note) 'external profile pause blocks an in-flight local executor'
$s.Dispose()
NewPractice 'failed';$null=Step;$null=Step
$handle=[IO.File]::Open($path,'Open','Read','Read')
try{$d=Step}finally{$handle.Dispose()}
Check ($d.Error -and !@(Pages)[0].Practice.Note -and @(Experience 'succeeded').Count -eq 0) 'failed disk write publishes neither a page nor success'
$time=$time.AddMinutes(2);$null=Step;$time=$time.AddMinutes(2);$null=Step
Check (@(Pages).Count -eq 1 -and @(Experience 'succeeded').Count -eq 1 -and @(Experience 'failed').Count -eq 1) 'write recovery preserves the failed attempt and produces a single success'
$s.Dispose()
NewPractice 'second-failure';$null=Step;$null=Step
$handle=[IO.File]::Open($path,'Open','Read','Read')
try{$null=Step}finally{$handle.Dispose()}
$s.Touch($time);$time=$time.AddSeconds(32);$null=Step
$time=$time.AddMinutes(4);$null=Step;$null=Step
$handle=[IO.File]::Open($path,'Open','Read','Read')
try{$d=Step}finally{$handle.Dispose()}
$time=$time.AddMinutes(2);$null=Step
Check ($d.Error -and @(Experience 'failed').Count -eq 2 -and @(Experience 'succeeded').Count -eq 0 -and @(Pages)[0].ActivityState -eq 'abandoned') 'two verified write failures lead her to abandon the exercise without a success'
$s.Dispose()
NewPractice 'unsupported';$null=Step;$d=Step;$s.Dispose()
# A fixture saved by a host with a capability this version does not implement.
$json=[IO.File]::ReadAllText($path);[IO.File]::WriteAllText($path,$json.Replace('"Executor":"opening"','"Executor":"future-tool"'))
OpenSession;$d=Step
Check ($d.Kind -eq 'PracticeStop' -and @(Pages)[0].ActivityState -eq 'abandoned' -and @(Experience 'succeeded').Count -eq 0) 'unknown executor releases the running slot without publishing success'
$s.Dispose()
Setup 'caption';Seed 0 'draft-sharing' 1
$rows=$store.Load();$source=User 2 '测试照片';$source.PhotoPreviews=@('fixture-preview');$rows.Add($source)
$j=[WhaleChat.JournalPage]::new();$j.Id='page-test';$j.SourceId=$source.MessageId;$j.PhotoId=[WhaleChat.PhotoJournal]::PhotoId($source.PhotoPreviews[0]);$j.Caption='窗边的一束光。';$j.Title='窗边';$j.State='saved';$j.Created=$base.AddDays(2);$j.Saved=$j.Created;$j.Shared=$j.Created
$row=User 2 '';$row.Journal=$j;$row.ConsoleEvent=$true;$rows.Add($row);$quiet=User 2 '';$quiet.ConsoleEvent=$true;$quiet.QuietMode=$true;$rows.Add($quiet);Save $rows $base.AddDays(2)
OpenSession;RunPractice;Check (@(Pages).Count -eq 0) 'quiet mode defers practice without creating a page'
$s.Dispose();$rows=$store.Load();$loud=User 3 '';$loud.ConsoleEvent=$true;$loud.QuietMode=$false;$rows.Add($loud);Save $rows $base.AddDays(3)
OpenSession;RunPractice
Check (@(Pages)[0].Practice.Note.Contains($j.Caption) -and @($s.Snapshot()|Where-Object {$_.Proactive}).Count -eq 0) 'caption exercise uses a saved journal entry and stays private'
$s.WithdrawPhoto($source.MessageId);Check (@(Pages)[0].ContextBlocked) 'withdrawn photograph invalidates its derived practice'
$s.Dispose()
Setup 'desktop';Seed 0 directness 1
$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
function Pump {$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)}
function Click($c){$c.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump}
try{
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
 $w.Show();$w.FindName('Draft').Text='阅读：A《午后》：生活细节；B《末班车》：快速冲突。你会选哪本？';Click $w.FindName('Send')
 $flags=[Reflection.BindingFlags]'Instance,NonPublic'
 $s=$chat.GetType().GetField('session',$flags).GetValue($chat);$time=[datetime]::UtcNow.AddMinutes(4);RunPractice
 $page=@(Pages)[0];$choice=@($s.Snapshot()|Where-Object {$_.OwnChoice})[-1].OwnChoice
 Check ($page.Practice.Note.Contains($choice.Options[$choice.Selected]) -and $page.Practice.Note.Contains($choice.Descriptions[$choice.Selected])) 'desktop comparison supplies the selected title and its recorded detail'
 Click $w.FindName('ConsoleOpen');Click $w.FindName('NearToggle')
 $editor=$chat.GetType().GetField('near',$flags).GetValue($chat);$near=$editor.GetType().GetProperty('View',$flags).GetValue($editor,$null)
 $near.FindName('CharacterTabs').SelectedIndex=8;Pump
 $section=@($near.FindName('ReflectionNotes').Children|Where-Object {$_.Header -eq '发展方向与自我练习'})[0]
 $result=@($section.Content.Children|Where-Object {$_.Header -like '*待反馈'})[0]
 Check (@($result.Content.Children|Where-Object {$_.Text -eq $page.Practice.Note}).Count -eq 1) 'desktop opens the actual persisted exercise text'
 Click (@($result.Content.Children|Where-Object {$_.Content -eq '这次做法合适'})[0])
 Check (@(Pages)[0].Practice.Feedback -eq 'keep' -and @(Options).Count -eq 0) 'desktop feedback changes the next scheduling decision'
}finally{$w.Close()}
Setup 'counter';Seed 0 directness 1;Seed 4 exploration 10
$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
try{
 $w.Show()
 foreach($question in @('阅读：A《午后》：追逐动作；B《末班车》：生活细节。你会选哪本？','阅读：A《午后》：生活细节；B《末班车》：快速冲突。你会选哪本？')){
  $w.FindName('Draft').Text=$question;Click $w.FindName('Send')
 }
 $s=$chat.GetType().GetField('session',$flags).GetValue($chat);$time=[datetime]::UtcNow.AddMinutes(4);RunPractice
 $first=@(Pages)[0]
 Check ($first.Practice.Assessment -eq 'revise' -and $first.Practice.CounterSource -and !$first.Practice.Feedback) 'same reading material with a verified earlier contrary choice changes her own assessment'
 RunPractice;$second=@(Pages)[1]
 Check ($second.Practice.PreviousWork -eq $first.MessageId -and $second.Practice.Note.Contains('我们这次最在意哪个细节') -and !$second.Practice.Feedback) 'without prompting she revises the exercise and writes a clarification based on both choices'
 RunPractice;$third=@(Pages)[2]
 Check ($third.Practice.Executor -eq 'alternative' -and $third.Practice.Note.Contains('再看《')) 'next direction practices examining the previously unselected option'
 $rows=$store.Load();$counter=@($rows|Where-Object {$_.MessageId -eq $first.Practice.CounterSource})[0]
 $null=[WhaleChat.OwnTaste]::Revoke($rows,$counter.OwnChoice.Id);$store.Save($rows);$s.Reload()
 Check (@(Pages)[0].ContextBlocked -and @(Pages)[1].ContextBlocked) 'removing the counterexample withdraws both the comparison and its dependent revision'
}finally{$w.Close()}

