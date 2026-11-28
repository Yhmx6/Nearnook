param([string]$Binary='build/WhaleChat.PowerShell.dll',[switch]$Baseline,[switch]$Desktop)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path (Join-Path $root $Binary)))
$respond=$asm.GetType('WhaleChat.SlowReading').GetMethod('Respond',[Reflection.BindingFlags]'Static,NonPublic')
$now=([datetime]::Today.AddHours(12)).ToUniversalTime()
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
function Page($book,$part,$time,$code){
 $m=[WhaleChat.Message]::new($false,'');$m.ConsoleEvent=$true;$m.Scope='companion';$m.When=$time;$m.MessageId=$code
 $m.Reading=[WhaleChat.ReadingPage]::new();$m.Reading.Book=$book;$m.Reading.Part=$part;$m.Reading.Quote='划线-'+$code;$m.Reading.Feeling='感受-'+$code;$rows.Add($m)
}
Page 'key-v1' 0 $now.AddDays(-2) 'key-first'
Page 'key-v1' 1 $now.AddDays(-1).AddHours(-1) 'key-yesterday'
Page 'stall-v1' 0 $now.AddDays(-1) 'stall-yesterday'
Page 'key-v1' 2 $now.AddHours(-1) 'key-today'
Page 'key-v1' 3 $now.AddHours(1) 'key-future'
function Ask($question,$online=$false){
 $u=[WhaleChat.Message]::new($true,$question);$u.When=$now;$u.Scope='companion'
 $argsForCall=[object[]]@($u,$rows,$online,$null)
 $answer=$respond.Invoke($null,$argsForCall)
 [pscustomobject]@{answer=$answer;id=$argsForCall[3].MessageId}
}
$checks=[Collections.Generic.List[string]]::new()
function Verify($condition,$name){if(!$condition){throw $name};$checks.Add($name)}
$first=Ask '《窗台上的旧钥匙》昨天读到哪一节了？'
if($Baseline){Write-Output ("expected=key-yesterday actual="+$first.id+" text="+$first.answer);exit}
Verify ($first.id -eq 'key-yesterday' -and $first.answer.Contains('划线-key-yesterday')) '点名旧钥匙，只取昨天该书的记录'
foreach($online in $false,$true){
 $r=Ask '前天读《窗台上的旧钥匙》时，你当时怎么想？' $online
 Verify ($r.id -eq 'key-first' -and $r.answer.Contains('感受-key-first') -and !$r.answer.Contains('感受-key-today')) "前天的看法保持在当时 online=$online"
 $r=Ask '《清晨摊上的第七只碗》昨天那段，读到哪了？只报进度，别剧透。' $online
 Verify ($r.id -eq 'stall-yesterday' -and $r.answer.Contains('第1节') -and $r.answer -notmatch '划线-|感受-|空位') "点名另一作品，只报节数 online=$online"
 $r=Ask '今天《清晨摊上的第七只碗》读了哪一节？' $online
 Verify (!$r.id -and $r.answer.Contains('没有') -and $r.answer -notmatch '旧钥匙') "空日期不借用另一本 online=$online"
}
$r=Ask '今天《窗台上的旧钥匙》读到哪了？'
Verify ($r.id -eq 'key-today') '同日未来时间的书签不能提前出现'
$r=Ask '昨天读了什么书？'
Verify (!$r.id -and $r.answer.Contains('窗台上的旧钥匙') -and $r.answer.Contains('清晨摊上的第七只碗')) '同日两本给出候选'
$r=Ask '前天读《不在书架上的书》时读到第几节？'
Verify (!$r.id -and $r.answer.Contains('没有')) '陌生书名不套用现有记录'
$rows[1].ContextBlocked=$true
$r=Ask '昨天《窗台上的旧钥匙》你怎么想？'
Verify (!$r.id -and $r.answer -notmatch '划线-|感受-' -and $r.answer.Contains('第2节')) '失效短笺只返回书签进度'
$rows[1].ContextBlocked=$false
$folder=Join-Path $root ('build/reading-date-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $folder 'conversation.json'))
$store.Save($rows);$rows=$store.Load()
$r=Ask '昨天那本《窗台上的旧钥匙》，你读到哪啦？别剧透。'
Verify ($r.id -eq 'key-yesterday' -and $r.answer.Contains('第2节') -and $r.answer -notmatch '划线-|感受-') '重新读取存档后复问仍定位同一页'
$r=Ask '截至昨天，《窗台上的旧钥匙》读到哪儿了？'
Verify ($r.id -eq 'key-yesterday') '截至日期也排除后来进度'
$r=Ask '前天《清晨摊上的第七只碗》读到哪？'
Verify (!$r.id -and $r.answer.Contains('没有')) '尚未开始的那天没有记录'
$linked=[WhaleChat.Message]::new($false,'我们刚聊到昨天那一页。');$linked.Scope='companion';$linked.When=$now.AddMinutes(-2);$linked.ReadingLink='key-yesterday';$rows.Add($linked)
$r=Ask '只报进度，别剧透。'
Verify ($r.id -eq 'key-yesterday' -and $r.answer.Contains('第2节') -and $r.answer -notmatch '划线-|感受-') '邻近追问只报刚讨论的那一页'
$unrelated=[WhaleChat.Message]::new($true,'换个话题，聊聊电影');$unrelated.Scope='companion';$unrelated.When=$now.AddMinutes(-1);$rows.Add($unrelated)
$r=Ask '只报进度，别剧透。'
Verify (!$r.id -and !$r.answer) '换话题后不误绑定上一本书'
if($Desktop){
 . (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root $Binary)
 foreach($round in 1,2){
  $vector=[G3Vectors]::new();$api=[G3Api]::new()
  $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,$vector)
  $w=$chat.View;$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false
  try{
   [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
   $w.Show();Pump
   $q=if($round -eq 1){'你昨天读《窗台上的旧钥匙》时，当时怎么想？'}else{'昨天那本《窗台上的旧钥匙》读到哪啦？只说进度，别剧透。'}
   Say $q $false;$saved=$store.Load();$reply=$saved[-1]
   Verify ($saved[-2].Text -ceq $q -and $reply.ReadingLink -eq 'key-yesterday') "桌面发送并保存正确来源 round=$round"
   if($round -eq 1){Verify ($reply.Text.Contains('感受-key-yesterday')) '真实聊天入口使用当日短笺'}
   else{Verify ($reply.Text.Contains('第2节') -and $reply.Text -notmatch '感受-|划线-') '重开窗口后只答进度'}
  }finally{$w.Close()}
 }
}
$report=[ordered]@{binary=(Get-FileHash $asm.Location).Hash;checks=$checks.ToArray()}
$report|ConvertTo-Json -Depth 4|Set-Content -Encoding UTF8 (Join-Path $root 'build/ReadingDateRecall.json')
Write-Output ($checks.Count.ToString()+' checks passed')