param([string]$Binary='build/WhaleChat.PowerShell.dll',[switch]$Online,[string]$Report='SlowReading-Acceptance.json')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$binaryPath=(Resolve-Path (Join-Path $root $Binary)).Path
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $binaryPath
$hash=(Get-FileHash ([WhaleChat.ChatStore].Assembly.Location)).Hash
if($hash -cne (Get-FileHash $binaryPath).Hash){throw 'unexpected test assembly'}
$dir=Join-Path $root ('build/slow-reading-'+[guid]::NewGuid().ToString('N'))
$checks=[Collections.Generic.List[string]]::new()
$timeline=[Collections.Generic.List[object]]::new()
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
function Assert($ok,$msg){if(!$ok){throw $msg};$checks.Add($msg)}
function MakeStore($name,$taste){
 $s=[WhaleChat.ChatStore]::new((Join-Path $dir ($name+'/conversation.json')))
 $card=[WhaleChat.WhalePersona]::Apply([WhaleChat.CompanionProfiles]::Read($s.CardPath))
 if($taste -eq '我喜欢生活细节和散文'){$taste+='，我想读《清晨摊上的第七只碗》'}
 if($taste){$card.Self=$card.Interests=$taste}else{$card.Interests+='，我想读《窗台上的旧钥匙》'}
 $null=[WhaleChat.CompanionProfiles]::SaveUser($s.CardPath,$card,$card.ProfileRevisionId,'isolated')
 return $s
}
function Session($s,$time){
 $ss=[WhaleChat.CompanionSession]::new($s,[G3Vectors]::new());$ss.Reload();$ss.Touch($time.AddMinutes(-5));return $ss
}
function TickAt($ss,$time,$a){
 $decision=$ss.Tick($time,$a)
 if($decision.Error){throw $decision.Error}
 return $decision
}
function Pages($s){@($s.Load()|Where-Object Reading)}
function Shares($s){@($s.Load()|Where-Object {$_.ReadingLink -and $_.Proactive})}
function OpenChat($s){
 $script:chat=[WhaleChat.ChatWindow]::new($s,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
 $script:w=$chat.View;$w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
}
function Talk($s,$text){
 Say $text $false;$rows=$s.Load()
 Assert ($rows[-2].Text -ceq $text) ('saved '+$text)
 return $rows[-1]
}
$start=[datetime]::UtcNow.AddMinutes(-1)
$a=[WhaleChat.AttentionSnapshot]::new()
$s=MakeStore 'week' $null;$before=(Get-FileHash $s.CardPath).Hash
$ss=Session $s $start
try{
 $a.HasDraft=$true;$null=TickAt $ss $start $a
 Assert (@(Pages $s).Count -eq 0) 'draft prevents starting a chapter'
 $a.HasDraft=$false;$a.Foreground=$false
 $null=TickAt $ss $start.AddSeconds(4) $a
 Assert (@(Pages $s).Count -eq 1 -and @(Shares $s).Count -eq 0) 'first chapter chosen autonomously; background stays silent'
 $a.Foreground=$true;$a.Composing=$true;$null=TickAt $ss $start.AddSeconds(8) $a
 Assert (@(Shares $s).Count -eq 0) 'typing defers share'
 $a.Composing=$false;$null=TickAt $ss $start.AddSeconds(12) $a
 Assert (@(Shares $s).Count -eq 1) 'first share uses saved chapter'
}finally{$ss.Dispose()}
OpenChat $s
try{
 $first=@(Pages $s)[0]
 $reply=Talk $s '最近在读什么书？'
 Assert ($reply.ReadingLink -ceq $first.MessageId -and $reply.Text.Contains($first.Reading.Quote)) 'book progress and quote point to exact saved chapter'
 $viewpoint=if($first.Reading.Book -eq 'key-v1'){'我倒觉得，他把钥匙留下，是不打算回来了。'}else{'我倒觉得，这只碗留给晚来的人。'}
 $reply=Talk $s $viewpoint
 Assert ($s.Load()[-2].ReadingComment -ceq $first.MessageId -and $reply.Text.Contains('你的解读')) 'reader interpretation bound to the chapter under the user identity'
 $reply=Talk $s '我觉得今天的天气不错。'
 Assert (!$s.Load()[-2].ReadingComment) 'unrelated opinion does not enter reading notes'
 Click $w ConsoleOpen;Click $w NearToggle;Pump
 $near=$chat.GetType().GetField('near',$flags).GetValue($chat)
 $view=$near.GetType().GetProperty('View',$flags).GetValue($near,$null)
 $view.FindName('StatusTab').IsSelected=$true;$view.FindName('ReadingNotebook').IsExpanded=$true;Pump
 Assert ($view.FindName('ReadingNotes').Text.Contains($first.Reading.Quote) -and $view.FindName('ReadingNotes').Text.Contains($viewpoint) -and $view.FindName('ReadingStatus').Text.Contains('第1节')) 'desktop status opens the exact text, note and separately attributed user view'
 $mode=[WhaleChat.CompanionProfiles]::Read($s.CardPath)
 Assert (!$mode.Deep.Learning.Enabled -and $mode.Deep.Learning.LockedDimensions.Count -eq 4) 'default growth switches preserved'
}finally{$w.Close()}
foreach($day in 1..6){
 $time=$start.AddDays($day);$ss=Session $s $time
 try{
  $null=TickAt $ss $time $a;$null=TickAt $ss $time.AddSeconds(5) $a;$null=TickAt $ss $time.AddMinutes(6) $a
  $pages=@(Pages $s);$shares=@(Shares $s)
  Assert ($pages.Count -eq $day+1 -and $pages[-1].Reading.Part -eq $day) ('one next chapter on active local day '+($day+1))
  Assert (@($shares|Group-Object ReadingLink|Where-Object Count -gt 1).Count -eq 0) ('restart leaves shares unique on day '+($day+1))
 }finally{$ss.Dispose()}
}
$pages=@(Pages $s);$shares=@(Shares $s);$first=$pages[0]
foreach($page in $pages){$timeline.Add([ordered]@{day=$page.When.ToLocalTime().ToString('yyyy-MM-dd');book=$page.Reading.Book;part=$page.Reading.Part+1;quote=$page.Reading.Quote;feeling=$page.Reading.Feeling;shared=[bool]($shares|Where-Object ReadingLink -ceq $page.MessageId)})}
Assert ($pages.Count -eq 7 -and $shares.Count -eq 3 -and $shares[-1].Text.Contains('读完')) 'seven active days finish a whole book with three shares'
Assert (@($shares|Where-Object {$_.Text.Contains($viewpoint.TrimEnd('。'))}).Count -eq 1) 'a later share recalls the user interpretation once'
Assert ((Get-FileHash $s.CardPath).Hash -ceq $before) 'reading never mutates the profile'
OpenChat $s
try{
 $reply=Talk $s $(if($first.Reading.Book -eq 'key-v1'){'上次那把钥匙，你后来怎么想？'}else{'上次说的第七只碗，你后来怎么想？'})
 Assert ($reply.ReadingLink -ceq $pages[-1].MessageId -and $reply.Text.Contains($viewpoint) -and $reply.Text.Contains($pages[-1].Reading.Feeling)) 'later discussion distinguishes saved final note and earlier user view'
}finally{$w.Close()}
$gap=MakeStore 'gap' '我喜欢生活细节和散文';OpenChat $gap
try{
 $reply=Talk $gap '最近在读什么书？';Assert ($reply.Text.Contains('还没有开始')) 'no invented prior reading'
 $reply=Talk $gap '先别聊书。';Assert ($gap.Load()[-2].ReadingMute -eq 'pause') 'natural request pauses voluntary reading shares'
}finally{$w.Close()}
$time=[datetime]::UtcNow.AddMinutes(5);$ss=Session $gap $time
try{
 $null=TickAt $ss $time $a;$null=TickAt $ss $time.AddSeconds(5) $a
 $null=TickAt $ss $time.AddDays(4) $a;$null=TickAt $ss $time.AddDays(4).AddSeconds(5) $a
 Assert (@(Pages $gap).Count -eq 2 -and (@(Pages $gap)[0].Reading.Book -eq 'stall-v1') -and @(Shares $gap).Count -eq 0) 'essay taste selects other book; offline days do not advance; mute survives'
}finally{$ss.Dispose()}
OpenChat $gap
try{
 $reply=Talk $gap '现在可以继续聊书了。';Assert ($gap.Load()[-2].ReadingMute -eq 'open') 'explicit resume stored'
}finally{$w.Close()}
# Frequency is independent of quiet mode and of the pace of reading.
$daily=MakeStore 'daily' '我喜欢散文，也喜欢阅读';OpenChat $daily
try{
 $reply=Talk $daily '每天读完书都跟我说说感受吧。'
 Assert ($daily.Load()[-2].ReadingFrequency -eq 'daily') 'daily sharing selected in conversation'
}finally{$w.Close()}
$ss=Session $daily $time
try{
 foreach($i in 0..1){$t=$time.AddDays($i);$null=TickAt $ss $t $a;$null=TickAt $ss $t.AddSeconds(5) $a}
 Assert (@(Shares $daily).Count -eq 2 -and @(Pages $daily).Count -eq 2) 'daily preference shares the normally private second chapter'
}finally{$ss.Dispose()}
OpenChat $daily
try{
 $reply=Talk $daily '读书的事，偶尔说说就好。'
 Assert ($daily.Load()[-2].ReadingFrequency -eq 'occasionally') 'user can return to occasional sharing'
}finally{$w.Close()}
$ss=Session $daily $time.AddDays(2)
try{$t=$time.AddDays(2);$null=TickAt $ss $t $a;$null=TickAt $ss $t.AddSeconds(5) $a
 Assert (@(Shares $daily).Count -eq 2 -and @(Pages $daily).Count -eq 3) 'switching cadence preserves bookmark'
}finally{$ss.Dispose()}
$quiet=MakeStore 'quiet' '我喜欢读书和小说';$r=$quiet.Load();$m=[WhaleChat.Message]::new($true,'开启安静模式');$m.QuietMode=$true;$r.Add($m);$quiet.Save($r)
$ss=Session $quiet $time
try{$null=TickAt $ss $time $a;$null=TickAt $ss $time.AddMinutes(5) $a
 Assert (@(Pages $quiet).Count -eq 1 -and @(Shares $quiet).Count -eq 0) 'quiet mode permits private reading but no proactive message'
}finally{$ss.Dispose()}
$race=MakeStore 'race' '我喜欢推理小说';$one=Session $race $time;$two=Session $race $time
try{
 $null=TickAt $one $time $a;$null=TickAt $two $time $a
 $null=TickAt $one $time.AddSeconds(5) $a;$null=TickAt $two $time.AddSeconds(5) $a
 Assert (@(Pages $race).Count -eq 1 -and @(Shares $race).Count -eq 1) 'two sessions cannot advance or share the same chapter twice'
}finally{$one.Dispose();$two.Dispose()}
$io=MakeStore 'save-retry' '我喜欢推理小说';$ss=Session $io $time
try{
 $null=TickAt $ss $time $a
 $locked=[IO.File]::Open((Join-Path (Split-Path $io.CardPath) 'conversation.json'),[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::None)
 try{$fail=$ss.Tick($time.AddSeconds(5),$a);Assert ($fail.Error -and !$fail.Changed) 'failed share is not announced'}finally{$locked.Dispose()}
 Assert (@(Shares $io).Count -eq 0) 'failed share is absent from durable history'
 $null=TickAt $ss $time.AddMinutes(2) $a;Assert (@(Shares $io).Count -eq 1) 'save retry publishes a single share'
}finally{$ss.Dispose()}
$negative=MakeStore 'no-reading' '我不喜欢读书，我喜欢音乐';$ss=Session $negative $time
try{$null=TickAt $ss $time $a;Assert (@(Pages $negative).Count -eq 0) 'book activity follows character taste'}finally{$ss.Dispose()}
if($Online){
 OpenChat $s
 try{
  $settings=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat/model-settings.json'))
  if(!$settings.Enabled -or $settings.BaseUrl.TrimEnd('/') -notin @('https://api.deepseek.com','https://api.deepseek.com/v1')){throw 'Configured official provider unavailable'}
  $api=$chat.GetType().GetField('api',$flags).GetValue($chat);$api.Live=$true
  $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
  $question='《窗台上的旧钥匙》里，你怎么看开头和结尾放钥匙的区别？'
  Say $question $false;$watch=[Diagnostics.Stopwatch]::StartNew()
  while($chat.GetType().GetField('request',$flags).GetValue($chat) -and $watch.Elapsed.TotalSeconds -lt 90){Start-Sleep -Milliseconds 50;Pump}
  $rows=$s.Load();$answer=$rows[-1]
  Assert ($api.Calls -eq 1 -and $rows[-2].Text -ceq $question -and $answer.ReadingLink -ceq $pages[-1].MessageId) 'official model discusses completed book in the normal chat window'
  Assert ($api.Body.Contains($first.Reading.Feeling) -and $api.Body.Contains($pages[-1].Reading.Feeling) -and $api.Body.Contains($viewpoint)) 'model receives the persisted opening, ending and actual user interpretation'
  Assert ($answer.Text -match '钥匙|窗台' -and $answer.Text -match '屋里|向内|朝内|回来|摆得|摆放' -and $answer.Text -match '向外|朝外|门外|接着|后来的人|接手') 'public reply discusses the visible contrast in the text'
  $modelSample=[ordered]@{model=$settings.Model;question=$question;reply=$answer.Text}
 }finally{$w.Close()}
}
[ordered]@{binary=$hash;clock='Seven local calendar dates from a simulated session clock';online=$modelSample;checks=$checks.ToArray();timeline=$timeline.ToArray();shares=@($shares|ForEach-Object Text)}|ConvertTo-Json -Depth 5|Set-Content -Encoding utf8 (Join-Path (Join-Path $root 'build') $Report)
Write-Host ($checks.Count.ToString()+' checks passed; '+$pages.Count+' chapters, '+$shares.Count+' shares')
