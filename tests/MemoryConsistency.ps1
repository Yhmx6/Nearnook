$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. (Join-Path $root 'tests/G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root 'build/WhaleChat.PowerShell.dll')
$dir=Join-Path $root ('build/memory-consistency-'+[guid]::NewGuid().ToString('N'))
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

$s=Store 'homonym';OpenWindow
try{
 $a=Talk '我喜欢喝茉莉花茶。'
 $b=Talk '记进日记：我把画稿交给了茉莉花茶包装设计组。'
 $before=(Diary) -join ' '
 $pref=$s.Load()|Where-Object PreferenceId|Select -First 1;if(!$pref){throw 'missing tea'};$s.ReviseMemory('audit-forget',$pref.PreferenceId,$pref.Revision,$null,$true,$false);$c='控制台相同的按 ID 忘记'
 $after=(Diary) -join ' '
 $results.homonym=@($a,$c,$before,$after,($s.Load()|Where-Object {$_.Text.StartsWith('记进日记')}).ContextBlocked)
}finally{$w.Close()}
$s=Store 'age';OpenWindow
try{
 $a=Talk '今天我终于通过了素描考试。'
 $before=(Diary) -join ' ';$m=$s.Load()|Where-Object Mine|Select -Last 1
 $results.age=@($a,$before,$m.MemoryTier,$m.DiaryDay)
}finally{$w.Close()}
foreach($days in @(8,181)){
 $rows=$s.Load();$changed=[WhaleChat.MemoryCycle]::Advance($rows,[DateTime]::UtcNow.AddDays($days));if($changed){$s.Save($rows)}
 $m=$s.Load()|Where-Object Mine|Select -Last 1
 $results.age+=@("$days days, tier=$($m.MemoryTier), blocked=$($m.ContextBlocked)")
}
OpenWindow
try{$results.age+=@('diary after: '+((Diary) -join ' '))}finally{$w.Close()}
$s=Store 'remind';OpenWindow
try{
 $results.remind=@((Talk '记进日记：我们给小船起名叫晚潮。'),(Talk '1小时后问我晚潮的小船刷好了没有'),(Talk '把小船那件事忘掉。'),(Talk '查看约定'),(Talk '日记里那艘船叫什么？'))
}finally{$w.Close()}
$s=Store 'omitted';OpenWindow
try{
 $results.omitted=@((Talk '记进日记：我修好了阁楼的挂钟。'),(Talk '把挂钟那件事从日记里移除。'),(Talk '把阁楼挂钟那件事忘掉。'),(Talk '回看：挂钟'))
}finally{$w.Close()}
$s=Store 'books';$card=[WhaleChat.WhalePersona]::Apply([WhaleChat.CompanionProfiles]::Read($s.CardPath));$card.Interests+='，我想读《窗台上的旧钥匙》';$null=[WhaleChat.CompanionProfiles]::SaveUser($s.CardPath,$card,$card.ProfileRevisionId,'audit')
$start=[DateTime]::UtcNow.AddDays(-10)
$marks=@();foreach($i in @(0,1)){$marks+=Wave $s $start.AddDays($i)}
$raw=@($s.Load()|Where-Object Reading);$latest=$raw[-1];$q=$latest.DiaryDay+' 的日记写了什么？'
OpenWindow
try{$marks+=Talk $q;$marks+=Talk '把这件事忘掉。'}finally{$w.Close()}
$control=Store 'book-control';$null=[WhaleChat.CompanionProfiles]::SaveUser($control.CardPath,$card,([WhaleChat.CompanionProfiles]::Read($control.CardPath)).ProfileRevisionId,'audit-control')
foreach($i in @(0,1,2,3,4)){$null=Wave $control $start.AddDays($i)}
foreach($i in @(2,3,4)){$marks+=Wave $s $start.AddDays($i)}
$results.reading=@($marks;"active="+@($s.Load()|Where-Object {$_.Reading -and !$_.ContextBlocked}).Count;"all="+@($s.Load()|Where-Object Reading).Count;"control="+@($control.Load()|Where-Object Reading).Count)
$s=Store 'remind';$decision=Wave $s ([DateTime]::UtcNow.AddMinutes(61));$results.remind+=@($decision;($s.Load()|Where-Object Proactive|Select -Last 1).Text)
$s=Store 'fact-edit';OpenWindow
try{
 $null=Talk '今天我终于通过了素描考试。'
 $rows=$s.Load();$null=[WhaleChat.MemoryCycle]::Advance($rows,[DateTime]::UtcNow.AddDays(8));$s.Save($rows);$w.Close();OpenWindow
 $initial=$s.Load()|Where-Object {$_.MemoryName -ne $null}|Select -First 1
 $results.dualEdit=@('before='+$initial.MemoryName)
 $results.dualEdit+=Talk '回忆往事：素描考试'
 $results.dualEdit+=Talk '你还记得那次素描考试吗？'
 $results.dualEdit+=Talk '更正日记：不是素描考试，是水彩考试。'
 $results.dualEdit+=Talk '日记里那次水彩考试呢？'
 $rows=$s.Load();$null=[WhaleChat.MemoryCycle]::Advance($rows,[DateTime]::UtcNow.AddDays(16));$s.Save($rows);$w.Close();OpenWindow
 $results.dualEdit+=Talk '回忆往事：水彩考试'
 $results.dualEdit+=@('old tier='+($s.Load()|Where-Object MessageId -eq $initial.MessageId).MemoryTier)
}finally{$w.Close()}
$checks=[Collections.Generic.List[string]]::new()
function Verify($ok,$label){if(!$ok){throw $label};$checks.Add($label)}
Verify ($results.homonym[2] -ceq $results.homonym[3] -and $results.homonym[2].Contains('包装设计组') -and !$results.homonym[4]) '按偏好 ID 遗忘保留同词画稿日记'
Verify ($results.age -contains '8 days, tier=long, blocked=False' -and $results.age -contains '181 days, tier=removed, blocked=False' -and $results.age[-1].Contains('素描考试')) '第181个模拟日重新打开，书页保留而归档到期'
Verify ($results.remind[3].Contains('没有待回访') -and $results.remind[4].Contains('没找到') -and $results.remind[-2] -ne 'FollowUp' -and !$results.remind[-1]) '重启后到点不发送已遗忘对象的回访'
Verify ($results.omitted[1].Contains('原来的聊天') -and $results.omitted[2].Contains('撤下') -and $results.omitted[3].Contains('没有找到')) '先从日记移除再遗忘，普通回看也同步失效'
Verify ($results.reading -contains 'active=4' -and $results.reading -contains 'all=5' -and $results.reading -contains 'control=5') '遗忘第二段感受后续读三天，进度与对照书架一致'
$readRows=(Store 'books').Load()
Verify ((@($readRows | Where-Object Reading | ForEach-Object {$_.Reading.Part}) -join ',') -ceq '0,1,2,3,4' -and ($readRows|Where-Object {$_.Reading -and $_.Reading.Part -eq 1}).ContextBlocked) '书签连续无重复，第二段短笺仍已撤回'
Verify ($results.dualEdit[1].Contains('长期 · 素描考试') -and $results.dualEdit[-2].Contains('长期 · 水彩考试') -and $results.dualEdit[-3].Contains('水彩考试')) '从日记更正的事实同步到长期回忆'
$rows=$s.Load();$current=$rows|Where-Object {$_.MemoryTier -eq 'long' -and $_.MemoryName -eq '水彩考试'}
Verify ($current.MemoryId -ceq $initial.MemoryId -and $current.Revision -gt $initial.Revision -and $current.MemoryDate -ceq $initial.MemoryDate) '更正保留事实 ID 及发生日期，版本递增'
$s.ReviseMemory('console-note',$current.MemoryId,$current.Revision,'水彩考试成绩优秀',$false,$false)
OpenWindow
try{
 $body=(Diary) -join ' ';Verify ($body.Contains('水彩考试成绩优秀') -and !$body.Contains('素描考试')) '控制台更正同一事实后日记显示当前内容'
 $a=Talk '日记里水彩考试怎么样？';Verify ($a.Contains('水彩考试成绩优秀')) '日记聊天从控制台更正后的一页取值'
 $a=Talk '把这件事忘掉。';Verify ($a.Contains('撤下') -and !((Diary) -join ' ').Contains('考试') -and !(@($s.Load()|Where-Object {$_.MemoryId -ceq $initial.MemoryId -and $_.MemoryTier -eq 'long'}).Count)) '更正后再次遗忘，同时撤下两个入口'
}finally{$w.Close()}
$s=Store 'other-boat';OpenWindow
try{
 $null=Talk '记进日记：溪边的小船起名叫晚潮。'
 $null=Talk '记进日记：海湾的小船起名叫青羽。'
 $a=Talk '1小时后问我那艘船刷好了没有';Verify ($a.Contains('不止一段') -and !@($s.Load()|Where-Object {$_.FollowUpState -eq 'pending'}).Count) '两艘船都匹配时先询问，尚未创建约定'
 $null=Talk '1小时后问我青羽刷好了没有'
 $msg=Talk '把溪边那艘船忘掉。';$pending=Talk '查看约定'
 Verify ($msg.Contains('撤下') -and $pending.Contains('青羽') -and !$pending.Contains('晚潮')) '同类两艘船只撤回被指定的一艘'
}finally{$w.Close()}
$d=Wave $s ([DateTime]::UtcNow.AddMinutes(61));$reply=@($s.Load()|Where-Object Proactive)
Verify ($d -ceq 'FollowUp' -and $reply.Count -eq 1 -and $reply[0].Text.Contains('青羽')) '另一艘船的回访照常到期发送一次'
$s=Store 'old-link';OpenWindow
try{
 $null=Talk '记进日记：我们给小船起名叫晚潮。'
 $null=Talk '1小时后问我晚潮的小船刷好了没有'
}finally{$w.Close()}
# Match the previous release's serialized shape without replacing the originals.
$file=Join-Path $s.DataDirectory 'conversation.json'
$raw=[IO.File]::ReadAllText($file);$plain=[regex]::Replace($raw,'"FollowUpSourceId":"[^"]*",','')
Verify ($plain -cne $raw) '旧格式副本确实缺少回访来源字段'
[IO.File]::WriteAllText($file,$plain,[Text.UTF8Encoding]::new($false))
$before=(Get-FileHash $file).Hash;$pending=$s.Load()|Where-Object {$_.FollowUpState -eq 'pending'}
Verify ($pending.FollowUpSourceId -and (Get-FileHash $file).Hash -ceq $before) '读旧档时在内存补齐来源，不写回文件'
# Keep one client open on the old snapshot while the other commits the withdrawal.
$stale=[WhaleChat.CompanionSession]::new($s,[G3Vectors]::new());$stale.Reload()
try{
 OpenWindow
 try{$null=Talk '把小船那件事忘掉。'}finally{$w.Close()}
 $tick=[DateTime]::UtcNow.AddMinutes(61);$stale.Touch($tick.AddMinutes(-5));$d=$stale.Tick($tick,[WhaleChat.AttentionSnapshot]::new())
 Verify (!$d.Error -and $d.Kind -ne 'FollowUp' -and !@($s.Load()|Where-Object Proactive).Count) '另一个早已打开的会话在到期时重读存档，撤回后不会投递'
}finally{$stale.Dispose()}
$d=Wave $s ([DateTime]::UtcNow.AddMinutes(61));$delivered=@($s.Load()|Where-Object {$_.Proactive -and ($_.DecisionKind -eq 'FollowUp' -or $_.Text.Contains('晚潮'))})
Verify ($d -ne 'FollowUp' -and $delivered.Count -eq 0) '旧版创建的约定也遵守遗忘'
$s=Store 'age';OpenWindow
try{
 $null=Talk '日记里那次素描考试呢？';$a=Talk '把这件事忘掉。'
 Verify ($a.Contains('撤下') -and !((Diary) -join ' ').Contains('素描考试')) '普通归档过期后仍能明确撤回日记'
}finally{$w.Close()}
$results.checks=$checks
$results.binary=(Get-FileHash (Join-Path $root 'build/WhaleChat.PowerShell.dll')).Hash
$results.fixtures=$dir
$results|ConvertTo-Json -Depth 5|Set-Content -Encoding utf8 (Join-Path $root 'build/MemoryConsistency-Acceptance.json')
Write-Host ($checks.Count.ToString()+' checks passed '+$dir)
