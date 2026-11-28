param([switch]$Desktop,[switch]$HelpersOnly)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dll=Join-Path $root 'build\WhaleChat.Fixture.dll'
Add-Type -AssemblyName PresentationFramework
$null=[Reflection.Assembly]::LoadFrom($dll)
$dir=Join-Path $root ('build\g4-fixture-'+[guid]::NewGuid().ToString('N'))
$base=[datetime]::UtcNow.Date.AddDays(-60).AddHours(7)
function Check($result,$name){if(!$result){throw "FAIL $name"};Write-Output "PASS: $name"}
function Setup($name){
 $script:path=Join-Path $dir "$name\conversation.json"
 $script:store=[WhaleChat.ChatStore]::new($path)
 $script:card=[WhaleChat.CompanionProfiles]::Read($store.CardPath)
 $card.Deep.Learning.LockedDimensions=@();$card.Deep.Learning.Enabled=$true
 $script:card=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'test-settings')
}
function Save($rows,$day){
 $method=$store.GetType().GetMethod('SaveAt',[Reflection.BindingFlags]'Instance,NonPublic')
 $null=$method.Invoke($store,@($rows,$day))
}
function Evidence($offset,$field,$context,$number){
 $terms=@{directness='直接一点';initiative='主动一点';exploration='探索新题材';'draft-sharing'='分享草稿'}
 $time=$base.AddDays($offset);$rows=$store.Load()
 $user=[WhaleChat.Message]::new($true,("以后第{0}组{1}交流，请你{2}。" -f $number,$context,$terms[$field]))
 $user.Scope='out_of_character';$user.When=$time
 $response=[WhaleChat.Message]::new($false,'收到这次反馈。');$response.When=$time;$response.Scope=$user.Scope
 $method=[WhaleChat.SemanticLearning].GetMethod('Feedback',[Reflection.BindingFlags]'Static,NonPublic')
 $response.Proposal=$method.Invoke($null,@($user,$card,'none',$null,$false))
 if(!$response.Proposal){throw "missing fixture proposal for $($user.Text)"}
 $response.ContextSources=@($user.MessageId+'@input')
 $rows.Add($user);$rows.Add($response);Save $rows $time
}
function Seed($offset,$field,$number){Evidence $offset $field '摄影' $number;Evidence ($offset+1) $field '阅读' ($number+1);Evidence ($offset+2) $field '摄影' ($number+2)}
function Revisions {foreach($row in $store.Load()){if($row.Growth){$row.Growth}}}
function Active {[WhaleChat.GrowthEngine]::Active($store.Load(),$card)}
function User($day,$text){$m=[WhaleChat.Message]::new($true,$text);$m.When=$base.AddDays($day);return $m}
function Choice($m){[WhaleChat.GrowthEngine]::Decide($store.Load(),$card,$m)}
function Use($day,$query){
 $m=User $day $query;$choice=Choice $m
 if(!$choice){throw "missing expected behavior for $query"}
 $r=[WhaleChat.Message]::new($false,$choice.Reply);$r.GrowthUse=$choice.Series;$r.When=$m.When
 $r.ContextSources=@($m.MessageId+'@input')
 $rows=$store.Load();$rows.Add($m);$rows.Add($r);Save $rows $m.When;return $r
}
function Command($day,$cmd,$target){$m=User $day '';$m.ConsoleEvent=$true;$m.GrowthCommand=$cmd;$m.GrowthProfile=$card.ProfileRevisionId;$m.GrowthTarget=$target;$rows=$store.Load();$rows.Add($m);Save $rows $m.When}
function Tick($day){$m=User $day '你好';$rows=$store.Load();$rows.Add($m);Save $rows $m.When}
$q='摄影怎么入手，给我一个建议'
if($HelpersOnly){return}
if($Desktop){
 Setup 'desktop';Seed 0 'directness' 1
 $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 function Pump{$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)}
 function Click($c){$c.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump}
 function ButtonInStage($stage,$title){
  $outer=@($near.FindName('ReflectionNotes').Children|Where-Object {$_.Header -like '跨日成长*'})[0]
  $inner=@($outer.Content.Children|Where-Object {$_.Header -like ("* · "+$stage)})[0]
  @($inner.Content.Children|Where-Object {$_.Content -eq $title})[0]
 }
 try{
  [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
  $w.Show();$w.FindName('Draft').Text=$q;Click $w.FindName('Send')
  $answer=@($store.Load()|Where-Object {$_.GrowthUse})[-1]
  Check ($answer.Text.StartsWith('先选一个固定机位')) 'normal desktop send performs the trial action'
  Click $w.FindName('ConsoleOpen');Click $w.FindName('NearToggle')
  $flags=[Reflection.BindingFlags]'Instance,NonPublic'
  $editor=$chat.GetType().GetField('near',$flags).GetValue($chat);$near=$editor.GetType().GetProperty('View',$flags).GetValue($editor,$null)
  $near.FindName('CharacterTabs').SelectedIndex=8;Pump
  $handle=[IO.File]::Open($path,'Open','Read','Read')
  try{Click (ButtonInStage '试行' '这次适合，保留这个方向')}finally{$handle.Dispose()}
  $section=@($near.FindName('ReflectionNotes').Children|Where-Object {$_.Header -like '跨日成长*'})[0]
  Check ($section.Content.Children[0].Text.StartsWith('操作未保存') -and @(Active)[0].Stage -eq 'trial') 'desktop reports a failed save and keeps the trial pending'
  Click (ButtonInStage '试行' '这次适合，保留这个方向')
  Check (@(Active)[0].Stage -eq 'adopted') 'desktop confirms the saved action and adopts it'
  Click (ButtonInStage '已采用' '恢复到此次变化前')
  Check (@(Active).Count -eq 0 -and @(Revisions)[-1].Stage -eq 'withdrawn') 'desktop restore appends a withdrawal'
  Check ($null -eq (Choice (User 62 $q))) 'same invitation returns to original behavior after restore'
 }finally{$w.Close()}
 return
}
Setup 'calendar'
Evidence 0 directness 摄影 1;Evidence 0 directness 阅读 2;Evidence 0 directness 摄影 3
Check (@(Revisions).Count -eq 0) 'same-day messages cannot accelerate development'
Evidence 1 directness 摄影 1
Check (@([WhaleChat.SemanticLearning]::Current($store.Load(),$card)).Count -eq 3) 'repeated wording from another day remains one observation'
Evidence 1 directness 阅读 4;Evidence 2 directness 摄影 5
$t=@(Active)[0]
Check ($t.Stage -eq 'trial' -and $t.Supports.Count -eq 5 -and $t.Contexts.Count -eq 2 -and $t.Zone -and $t.After -eq .02) 'three calendar days and two contexts open a bounded trial'
Check ($null -eq (Choice (User 2 '音乐怎么入手，给我一个建议'))) 'unrelated context stays untouched'
$m=User 2 $q;$m.Scope='out_of_character';Check ($null -eq (Choice $m)) 'out-of-character message cannot exercise trial'
$rows=$store.Load();Save $rows $base.AddDays(3)
Check (@(Revisions).Count -eq 1) 'restart and unchanged save produce no revision'
try{Command 3 approve 'missing-proof';$refused=$false}catch{$refused=$true}
Check ($refused -and @(Revisions).Count -eq 1) 'approval without an actual action cannot adopt'
$r=Use 3 $q;Check ($r.Text.StartsWith('先选一个固定机位') -and $r.GrowthUse -eq $t.Series) 'trial changes the next matching choice'
Check ($null -eq (Choice (User 4 $q))) 'unconfirmed trial is exercised only once'
Command 3 approve $r.MessageId
$a=@(Active)[0]
Check ($a.Stage -eq 'adopted' -and $a.Parent -eq $t.Id -and $a.EffectId -eq $r.MessageId -and $a.After -eq $t.After) 'adoption links real behavior, feedback and previous version'
Check ($null -ne (Choice (User 4 $q))) 'adopted direction remains effective on the next day'
$prior=$store.Load();Command 4 exclude $t.Supports[0]
Check (@(Active).Count -eq 0 -and @(Revisions)[-1].Stage -eq 'withdrawn' -and $null -eq (Choice (User 5 $q))) 'excluding original evidence immediately restores prior decision'
try{Save $prior $base.AddDays(5);$stale=$false}catch{$stale=$true}
Check ($stale -and @(Revisions).Count -eq 3) 'stale concurrent save cannot resurrect withdrawn revision'
Check (@($store.Load()|Where-Object {$_.MessageId -eq $r.MessageId}).Count -eq 1) 'restoring a direction retains the actual earlier conversation'
Setup 'single-context'
1..3|ForEach-Object {Evidence $_ directness 摄影 $_}
Check (@(Revisions).Count -eq 0) 'three days in only one context stay observational'
Setup 'rejection';Seed 0 initiative 1
$r=Use 2 '聊聊阅读';$t=@(Active)[0];Command 2 reject $t.Series
Check (@(Revisions)[-1].Stage -eq 'rejected' -and @(Revisions)[-1].EffectId -eq $r.MessageId -and @(Active).Count -eq 0) 'negative feedback keeps the counterexample and withdraws immediately'
Tick 5;Check (@(Active).Count -eq 0) 'consumed evidence cannot revive a rejected series'
Seed 8 initiative 20
Check (@(Active).Count -eq 0 -and @(Revisions)[-1].CounterContext -eq '阅读交流') 'new positive votes cannot override the contextual counterexample'
Setup 'budgets'
foreach($d in 0..2){foreach($f in @('directness','initiative','exploration')){Evidence $d $f (@('摄影','阅读','摄影')[$d]) $d}}
Check (@(Active).Count -eq 1) 'separate commits on the same day cannot spend another batch'
Tick 3;Check (@(Active).Count -eq 3 -and [Math]::Abs(((@(Active)|Measure-Object After -Sum).Sum)-.05) -lt .00001) 'second batch caps three dimensions at 0.05 over rolling seven days'
Tick 1;Check (@(Revisions).Count -eq 3) 'clock rollback does not replenish daily budget'
Setup 'baseline'
$card.Deep.Learning.BaselineLimit=.025;$card=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'narrow-bound')
Seed 0 directness 1;$r=Use 2 $q;Command 2 approve $r.MessageId
Check (@(Active)[0].Stage -eq 'trial') 'same-day approval waits for the next available batch'
Tick 3;Seed 5 directness 10
Check (@(Active).Count -eq 1) 'same dimension cannot trial twice within seven days'
Tick 11;Check (@(Active).Count -eq 2 -and @(Active)[-1].After -eq .025) 'user baseline limit clips the next independent increment'
$first=@(Active)[0];Command 11 undo $first.Series
Check (@(Active).Count -eq 0 -and @(Revisions)[-2].After -eq .02 -and @(Revisions)[-1].After -eq 0) 'restoring an earlier change unwinds dependent increments'
Setup 'locked';Seed 0 exploration 1
$sig=$card.ProfileRevisionId;$card.Deep.Learning.LockedDimensions=@('exploration')
$card=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$sig,'lock')
Check (@(Active).Count -eq 0) 'new baseline and field lock immediately prevent old behavior'
Tick 3;Check (@(Revisions)[-1].Stage -eq 'withdrawn') 'next commit records invalidation after settings revision'
Setup 'late';Seed 0 directness 1
$m=User 3 $q;$a=Choice $m;$r=[WhaleChat.Message]::new($false,$a.Reply);$r.GrowthUse=$a.Series
$rows=$store.Load();$rows.Add($m);$rows.Add($r);$card.Deep.Learning.Enabled=$false
$card=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'pause')
try{Save $rows $m.When;$stopped=$false}catch{$stopped=$true}
Check ($stopped -and @($store.Load()|Where-Object {$_.GrowthUse}).Count -eq 0) 'stale trial reply cannot be saved after pause or profile change'
Setup 'explore';Seed 0 exploration 1
Check ((Choice (User 3 '阅读换个角度')).Reply.Contains('配角')) 'exploration chooses a different reading exercise'
Setup 'draft';Seed 0 draft-sharing 1
$query='可以看看你的照片草稿吗'
Check ($null -eq (Choice (User 3 $query))) 'without an actual draft no sharing action is proposed'
$rows=$store.Load();$source=User 2 '已分享的测试照片';$source.PhotoPreviews=@('fixture-preview');$rows.Add($source)
$page=[WhaleChat.JournalPage]::new();$page.Id='g4-draft';$page.SourceId=$source.MessageId;$page.PhotoId=[WhaleChat.PhotoJournal]::PhotoId($source.PhotoPreviews[0])
$page.Caption='雨落在石阶上。';$page.State='draft';$page.Created=$base.AddDays(2)
$receipt=User 2 '';$receipt.ConsoleEvent=$true;$receipt.Journal=$page;$rows.Add($receipt);Save $rows $base.AddDays(2)
$choice=Choice (User 3 $query)
Check ($choice.Source -eq $receipt.MessageId -and $choice.Reply.Contains($page.Caption)) 'sharing uses a saved draft caption and its actual source'
$rows=$store.Load();$pause=User 3 '';$pause.ConsoleEvent=$true;$pause.JournalPaused=$true;$rows.Add($pause);Save $rows $base.AddDays(3)
Check ($null -eq (Choice (User 3 $query))) 'journal pause overrides learned draft-sharing behavior'
Setup 'failure';Seed 0 directness 1;$t=@(Active)[0];$before=(Get-FileHash $path).Hash
$handle=[IO.File]::Open($path,'Open','Read','Read')
try{try{Command 2 undo $t.Series;$failed=$false}catch{$failed=$true}}finally{$handle.Dispose()}
Check ($failed -and (Get-FileHash $path).Hash -eq $before -and @(Active).Count -eq 1) 'failed atomic replacement publishes neither command nor revision'
Command 2 undo $t.Series;Check (@(Revisions).Count -eq 2) 'successful retry records exactly one withdrawal'

