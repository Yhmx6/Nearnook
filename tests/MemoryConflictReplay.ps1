$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
. (Join-Path $root 'tests/G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root 'build/WhaleChat.PowerShell.dll')
$dir=Join-Path $root ('build/consistency-recheck-'+[guid]::NewGuid().ToString('N'))
$results=[ordered]@{}
function Store($label){return [WhaleChat.ChatStore]::new((Join-Path $dir "$label/conversation.json"))}
function Wave($s,$now){
 $ss=[WhaleChat.CompanionSession]::new($s,[G3Vectors]::new());try{$ss.Reload();$ss.Touch($now.AddMinutes(-6));$r=$ss.Tick($now,[WhaleChat.AttentionSnapshot]::new());return $r.Kind}finally{$ss.Dispose()}
}
function OpenWindow {
 $script:chat=[WhaleChat.ChatWindow]::new($s,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show();Pump
}
function Talk($line){$n=$s.Load().Count;Say $line $false;$rows=$s.Load();if($rows.Count -le $n -or $rows[-2].Text -cne $line){throw "未保存：$line $($w.FindName('Notice').Visibility)"};return $rows[-1].Text}
function Diary {
 $session=$chat.GetType().GetField('session',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($chat)
 $book=$session.GetType().GetMethod('OpenBooks',[Reflection.BindingFlags]'Instance,NonPublic').Invoke($session,$null)
 return $book.GetType().GetField('Diary',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($book)|ForEach-Object {$_.GetType().GetField('Body',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($_)}
}


function RunCase($key,[scriptblock]$fn){
 $results[$key]=&$fn
}
function Assert-Case($condition,[string]$label){
 if(!$condition){throw "FAIL $label"}
 $script:checks.Add($label)
 Write-Host "PASS $label"
}
$checks=[Collections.Generic.List[string]]::new()
RunCase 'wrongTarget' {
 $s=Store 'wrongTarget';OpenWindow
 try{
 $null=Talk '记进日记：我给溪边的小船起名叫晚潮。'
 $null=Talk '记进日记：我修好了阁楼的挂钟。'
 $before=@(Diary);$answer=Talk '把港口那艘叫白鹭的船忘掉。'
 $rows=$s.Load();$kept=@(Diary)
 $null=Talk '我指的是昨天溪边那艘船。'
 Assert-Case (@(Diary).Count -eq 2 -and $s.Load()[-2].DiaryTurn.Action -eq 'ask-forget') '澄清中的日期与原记录冲突时保留两页'
 $null=Talk '我指的是溪边那艘叫晚潮的船。'
 [ordered]@{final=@(Diary);before=$before;answer=$answer;action=$rows[-2].DiaryTurn.Action;actualTarget=@($rows|Where-Object {$rows[-2].DiaryTurn.Sources -contains $_.MessageId}|% Text);after=$kept}
 }finally{$w.Close()}
}
RunCase 'nameCollision' {
 $s=Store 'nameCollision';OpenWindow
 try{
 $null=Talk '记进日记：我们给溪边的小船起名叫晚潮。'
 $a=Talk '1小时后问我晚潮出版社的合同签了吗'
 $r=$s.Load();$bind=($r|Where-Object FollowUpTopic|Select -First 1).FollowUpSourceId
 $b=Talk '把溪边的小船忘掉。';$c=Talk '查看约定'
 }finally{$w.Close()}
 $kind=Wave $s ([DateTime]::UtcNow.AddMinutes(61))
 [ordered]@{scheduled=$a;wasBound=[bool]$bind;forget=$b;current=$c;tick=$kind;delivered=@($s.Load()|Where-Object {$_.Proactive -and $_.Text -match '出版社'}).Count}
}
RunCase 'correctionReminder' {
 $s=Store 'correctionReminder';OpenWindow
 try{
 $null=Talk '记进日记：溪边的小船叫晚潮。'
 $a=Talk '1小时后问我晚潮的小船补漆完了吗'
 $due=($s.Load()|Where-Object FollowUpState -eq 'pending').FollowUpDue
 $null=Talk '你还记得溪边那艘船叫什么吗？'
 $b=Talk '它其实叫晨汐。';$c=Talk '查看约定'
 $new=($s.Load()|Where-Object FollowUpState -eq 'pending')
 Assert-Case ($new.FollowUpDue -eq $due -and $new.FollowUpTopic.Contains('晨汐') -and $c.Contains('晨汐')) '改名后仍使用原来的到期时间'
 }finally{$w.Close()}
 $kind=Wave $s $due.AddSeconds(2)
 $null=Wave $s $due.AddSeconds(5)
 $sent=@($s.Load()|Where-Object {$_.Proactive -and $_.Text -match '补漆'})
 Assert-Case ($kind -eq 'FollowUp' -and $sent.Count -eq 1 -and $sent[0].Text.Contains('晨汐') -and !$sent[0].Text.Contains('晚潮')) '重开两次会话，仅以新船名提醒一次'
 [ordered]@{scheduled=$a;edit=$b;current=$c;delivered=$sent[0].Text;due=$due.ToString('o')}
}
RunCase 'twoWindows' {
 $s=Store 'twoWindows';OpenWindow;$first=$w;$firstChat=$chat
 $other='我来测试两扇窗口的对话。';$line='窗边那盆薄荷开花了。'
 try{
  OpenWindow;$second=$w;$secondChat=$chat
  try{
   $null=Talk $other
   $script:w=$first;$script:chat=$firstChat
   $null=Talk $line
   Assert-Case ($w.FindName('Draft').Text -ceq '') '旧窗口第一次发送成功并清空草稿'
   $flags=[Reflection.BindingFlags]'Instance,NonPublic'
   $settings=[WhaleChat.ModelSettings]::new().Change('https://fixture.invalid','fixture','local-fixture-only',$true)
   $firstChat.GetType().GetField('settings',$flags).SetValue($firstChat,$settings)
   $slow=$firstChat.GetType().GetFields($flags)|Where-Object {$_.GetValue($firstChat) -is [G3Api]}|Select -First 1
   $api=$slow.GetValue($firstChat);$api.Fault='delay'
   $question='我们下次聊天时可以怎么开始？';Say $question $true
   Assert-Case ($null -ne $api.Delayed) '第一扇窗口有一条实际等待中的本地模型请求'
   $script:w=$second;$script:chat=$secondChat
   $extra='记进日记：工作台上放着一只纸鹤。';$null=Talk $extra
   $script:w=$first;$script:chat=$firstChat
   $api.Delayed.SetResult('ready');Pump
   Assert-Case ($w.FindName('Draft').Text -ceq $question -and @($s.Load()|Where-Object Text -ceq $question).Count -eq 0) '并发写入时丢弃过期回答并保留草稿'
   $api.Fault='';Say $question $true
   Assert-Case ($api.Calls -eq 2 -and $api.Body.Contains('纸鹤') -and $w.FindName('Draft').Text -ceq '') '重新发送读取新上下文且只重新请求一次'
  }finally{$second.Close()}
 }finally{$first.Close()}
 OpenWindow
 try{
  $rows=$s.Load()
  foreach($msg in @($line,$other,$extra,$question)){Assert-Case (@($rows|Where-Object Text -ceq $msg).Count -eq 1) ('重开后只保留一次：'+$msg)}
  [ordered]@{storedUserTurns=@($rows|Where-Object Mine).Count;modelCalls=$api.Calls}
 }finally{$w.Close()}
}
RunCase 'revisited' {
 $s=Store 'revisited';$card=[WhaleChat.WhalePersona]::Apply([WhaleChat.CompanionProfiles]::Read($s.CardPath))
 $card.Self='我很好奇，喜欢探索不同角度。';$card.Interests='我想读《哈姆雷特》，我喜欢戏剧和独白。'
 $null=[WhaleChat.CompanionProfiles]::SaveUser($s.CardPath,$card,$card.ProfileRevisionId,'audit')
 $start=[DateTime]::UtcNow.AddDays(-10)
 foreach($i in 0..6){$null=Wave $s $start.AddDays($i)}
 $rows=$s.Load();$pages=@($rows|Where-Object Reading);$first=$pages[0];$last=$pages[-1]
 if(!$first -or $last.Reading.RevisitedId -ne $first.MessageId){throw ('missing real revisit '+$last.Reading.Book)}
 OpenWindow
 try{
 $old=Talk '最近在读什么书？'
 Assert-Case ($old.Contains($first.Reading.Quote)) '撤回前普通对话确实引用了第一段'
 $before=Talk ($first.DiaryDay+' 的日记写了什么？')
 $forget=Talk '把这件事忘掉。'
 $w.Close();OpenWindow
 $visible=@(Diary);$lookup=Talk '最近在读什么书？'
 $rows=$s.Load();$payload=[WhaleChat.ChatApi].GetMethod('Payload',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@([WhaleChat.ModelSettings]::new(),'聊聊近况',$rows,$false))
 [ordered]@{payloadLeaks=$payload.Contains($first.Reading.Quote);book=$last.Reading.Book;openingQuote=$first.Reading.Quote;firstBlocked=($s.Load()|Where-Object MessageId -eq $first.MessageId).ContextBlocked;finalVisibleInDiary=($visible -join ' ').Contains($last.Reading.Feeling);before=$before;forget=$forget;answer=$lookup;returnsOldQuote=$lookup.Contains($first.Reading.Quote)}
 }finally{$w.Close()}
}
RunCase 'legacyAmbiguous' {
 $s=Store 'legacyAmbiguous';OpenWindow
 try{$null=Talk '记进日记：溪边的小船叫晚潮。';$null=Talk '记进日记：海湾的小船叫青羽。'}finally{$w.Close()}
 $rows=$s.Load();$m=[WhaleChat.Message]::new($true,'1小时后问我那艘船刷好没有');$m.FollowUpTopic='那艘船刷好没有';$m.FollowUpState='pending';$m.FollowUpDue=[DateTime]::UtcNow.AddHours(1);$rows.Add($m);$rows.Add([WhaleChat.Message]::new($false,'好，到时来问你。'));$s.Save($rows)
 $p=Join-Path $s.DataDirectory 'conversation.json';$raw=[IO.File]::ReadAllText($p)
 $old=[regex]::Replace($raw,'"FollowUpSourceId":"[^"]*",','');if($old -ceq $raw){throw 'legacy shape missing'};$old=$old.Replace('"FollowUpState":"needs-clarification"','"FollowUpState":"pending"');if(!$old.Contains('"FollowUpState":"pending"')){throw 'expected legacy pending state'};[IO.File]::WriteAllText($p,$old,[Text.UTF8Encoding]::new($false))
 $hash=(Get-FileHash $p).Hash;$legacy=$s.Load()
 Assert-Case ((Get-FileHash $p).Hash -eq $hash) '读取旧约定副本不会改写文件'
 OpenWindow
 try{$left=Talk '把溪边的小船忘掉。';$right=Talk '把海湾的小船忘掉。';$scheduled=Talk '查看约定';$visible=@(Diary)}finally{$w.Close()}
 $d=Wave $s ([DateTime]::UtcNow.AddMinutes(61))
 [ordered]@{legacySourceFieldRemoved=$true;first=$left;second=$right;diaryAfter=$visible;pending=$scheduled;decision=$d;publication=@($s.Load()|Where-Object {$_.Proactive -and $_.Text -match '那艘船'}|% Text)}
}
RunCase 'eventDate' {
 $s=Store 'eventDate';OpenWindow
 try{
 $null=Talk '今天我终于通过了素描考试。'
 $rows=$s.Load();$null=[WhaleChat.MemoryCycle]::Advance($rows,[DateTime]::UtcNow.AddDays(8));$s.Save($rows);$w.Close();OpenWindow
 $null=Talk '还记得那次素描考试吗？'
 $a=Talk '更正日记：不是今天，是前天。'
 $b=Talk '更正日记：不是前天，是昨天。'
 }finally{$w.Close()}
 OpenWindow
 try{
 $latest=Talk '日记里素描考试是怎么说的？';$arch=Talk '回忆往事：素描考试'
 $fact=@($s.Load()|Where-Object {$_.MemoryTier -eq 'long' -and $_.MemoryName -eq '素描考试'})
 [ordered]@{firstCorrection=$a;secondCorrection=$b;afterRestart=$latest;archived=$arch;expectedEventDate=[DateTime]::Today.AddDays(-1).ToString('yyyy-MM-dd');storedEventDate=$fact[0].MemoryDate;activeCount=$fact.Count;diary=@(Diary)}
 }finally{$w.Close()}
}
$bad=$results.wrongTarget
Assert-Case ($bad.action -eq 'ask-forget' -and $bad.before.Count -eq 2 -and ($bad.after -join '|') -ceq ($bad.before -join '|')) '无匹配的港口白鹭只请求澄清，两篇日记都保留'
Assert-Case ($bad.final.Count -eq 1 -and $bad.final[0].Contains('挂钟')) '用户补全溪边晚潮后只删除该条'
$n=$results.nameCollision
Assert-Case (!$n.wasBound -and $n.delivered -eq 1 -and $n.tick -eq 'FollowUp') '同名出版社约定独立保留并按时送达'
$r=$results.revisited
Assert-Case ($r.firstBlocked -and !$r.finalVisibleInDiary -and !$r.returnsOldQuote -and !$r.payloadLeaks -and $r.answer.Contains('已读完')) '重启后日记、读书回答和模型上下文都撤下旧引文，同时保留书签'
$l=$results.legacyAmbiguous
Assert-Case ($l.legacySourceFieldRemoved -and $l.pending.Contains('暂停') -and $l.publication.Count -eq 0) '旧版无来源的模糊回访重启后暂停，到期不投递'
$d=$results.eventDate
Assert-Case ($d.activeCount -eq 1 -and $d.expectedEventDate -ceq $d.storedEventDate -and $d.archived.Contains($d.expectedEventDate) -and $d.afterRestart.Contains('昨天')) '连续改口后重启，长期事件日与日记一致'
$results.checks=$checks.ToArray()
$results.binary=(Get-FileHash (Join-Path $root 'build/WhaleChat.PowerShell.dll')).Hash
$results.fixtureDirectory=$dir
$path=Join-Path $root 'build/MemoryConflictReplay-Acceptance.json'
$results|ConvertTo-Json -Depth 6|Set-Content -Encoding utf8 $path
Write-Host ($checks.Count.ToString()+' checks passed '+$path)
