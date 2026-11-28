param([string]$Binary='build/WhaleChat.PowerShell.dll',[string]$Report='WorldReading-Acceptance.json')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$release=(Resolve-Path (Join-Path $root $Binary)).Path
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $release
$asm=[WhaleChat.ChatStore].Assembly
$static=[Reflection.BindingFlags]'Static,NonPublic'
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$books=$asm.GetType('WhaleChat.WorldShelf').GetMethod('Create',$static).Invoke($null,$null)
$slow=$asm.GetType('WhaleChat.SlowReading');$taste=$asm.GetType('WhaleChat.ReadingTaste')
$checks=[Collections.Generic.List[string]]::new();$samples=[Collections.Generic.List[object]]::new()
$dir=Join-Path $root ('build/world-reading-'+[guid]::NewGuid().ToString('N'))
function Check($ok,$name){if(!$ok){throw $name};$checks.Add($name)}
function Field($o,$k){$o.GetType().GetField($k,$flags).GetValue($o)}
$profiles=@{
 '哈姆雷特'='我偏爱英国戏剧的独白。';'乌鸦与狐狸'='我想读法国寓言。';'奥之细道'='我喜欢日本的俳句和纪行。';
 '堂吉诃德'='我更喜欢西班牙的长篇小说。';'友谊地久天长'='我爱苏格兰民歌。';'野玫瑰'='我对德国艺术歌曲的歌词很好奇。'
}
$start=[datetime]::UtcNow.Date.AddDays(-30).AddHours(8)
$a=[WhaleChat.AttentionSnapshot]::new();$a.Foreground=$true
function TickDay($store,$n){
 $at=$start.AddDays($n);$ss=[WhaleChat.CompanionSession]::new($store,[G3Vectors]::new())
 try{$ss.Reload();$ss.Touch($at.AddMinutes(-5));foreach($offset in @(0,6)){$result=$ss.Tick($at.AddSeconds($offset),$a);if($result.Error){throw $result.Error}}}
 finally{$ss.Dispose()}
}
foreach($b in $books){
 $name=Field $b Title;$id=Field $b Id;$scope=Field $b Scope;$genre=Field $b Genre;$orig=Field $b OriginalTitle
 $s=[WhaleChat.ChatStore]::new((Join-Path $dir ($id+'/conversation.json')))
 $card=[WhaleChat.WhalePersona]::Apply([WhaleChat.CompanionProfiles]::Read($s.CardPath));$card.Self=$card.Interests=$profiles[$name]
 $card=[WhaleChat.CompanionProfiles]::SaveUser($s.CardPath,$card,$card.ProfileRevisionId,'isolated')
 foreach($day in 0..6){TickDay $s $day}
 $rows=$s.Load();$notes=@($rows|Where-Object Reading);$shared=@($rows|Where-Object {$_.Proactive -and $_.ReadingLink})
 Check ($notes.Count -eq 3 -and ($notes.Reading.Part -join ',') -eq '0,1,2' -and @($notes|Where-Object {$_.Reading.Book -ne $id}).Count -eq 0) ($name+' 按兴趣挑选并重启续读')
 Check ((@($notes|% {($_.When.Date-$start.Date).Days}) -join ',') -eq '0,3,6') ($name+' 在七日内分三次读完选段')
 Check ($shared.Count -eq 2 -and $shared[-1].Text.Contains($scope) -and $shared[-1].Text.Contains('读完')) ($name+' 主动分享准确限定已读范围')
 foreach($p in (Field $b Parts)){
  $body=Field $p Text;Check ($body.StartsWith('原文选句') -and $body.Contains('项目译文') -and $body.Contains((Field $p Quote))) ($name+' 双语选句和她的短笺分开')
 }
 $ctx=$slow.GetMethod('Context',$static).Invoke($null,@($rows,$notes[0].PSObject.BaseObject))
 Check ($ctx.Contains($scope) -and $ctx.Contains($notes[0].Reading.Quote) -and !$ctx.Contains($notes[-1].Reading.Quote)) ($name+' 模型上下文只可见已读选段')
 $samples.Add([ordered]@{title=$name;edition=(Field $b Edition);genre=$genre;scope=$scope;opening=$notes[0].Reading.PickReason;lastShare=$shared[-1].Text})
 if($name -eq '野玫瑰'){
  $songStore=$s;$songRows=$rows;$neutral=[WhaleChat.CompanionProfiles]::Read($s.CardPath);$neutral.Self=$neutral.Interests='我喜欢阅读。'
  $pages=$slow.GetMethod('Pages',$static).Invoke($null,(,$rows))
  $pick=$taste.GetMethod('Choose',$static).Invoke($null,@($rows,$neutral,$pages,[datetime]::UtcNow))
  Check ((Field (Field $pick Book) Title) -eq '友谊地久天长' -and (Field $pick Why) -match '几种体裁') '在不同体裁中独立选过歌词后，另一首歌能凭实际经历胜出'
  $control=$s.Load();($control|Where-Object Reading|Select-Object -First 1).Reading.Candidates=@($id)
  $pages=$slow.GetMethod('Pages',$static).Invoke($null,(,$control))
  $other=$taste.GetMethod('Choose',$static).Invoke($null,@($control,$neutral,$pages,[datetime]::UtcNow))
  Check ((Field (Field $other Book) Title) -ne '友谊地久天长') '仅剩一首可选时不能推出同样的体裁偏好'
  $neutral.Self=$neutral.Interests='我不喜欢古文，喜欢英国戏剧'
  $pick=$taste.GetMethod('Choose',$static).Invoke($null,@($rows,$neutral,$pages,[datetime]::UtcNow))
  Check ((Field (Field $pick Book) Title) -eq '哈姆雷特' -and (Field $pick Candidates) -notcontains 'bell-classic-v1') '拒绝古文可以同时保留外国经典'
 }
 if($name -eq '哈姆雷特'){$playStore=$s}
}
function OpenChat($store){
 $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
}
OpenChat $songStore
try{
 Say '你最近读了哪首歌的歌词？' $false;$reply=$songStore.Load()[-1];Check ($reply.ReadingLink -and $reply.Text.Contains('《野玫瑰》的歌词选句')) '聊天能按体裁找回歌词'
 Say 'Heidenröslein 的演唱怎么样？' $false;$reply=$songStore.Load()[-1];Check ($reply.ReadingLink -and $reply.Text.Contains('只有词页')) '按原文名追问录音时准确说明只读过歌词'
 Click $w ConsoleOpen;Click $w NearToggle;Pump
 $near=$chat.GetType().GetField('near',$flags).GetValue($chat);$view=$near.GetType().GetProperty('View',$flags).GetValue($near,$null)
 $view.FindName('StatusTab').IsSelected=$true;$view.FindName('ReadingNotebook').IsExpanded=$true;Pump
 $text=$view.FindName('ReadingNotes').Text
 Check ($text.Contains('奥地利作曲、德国诗作') -and $text.Contains('歌德（词）、舒伯特（曲）') -and $text.Contains('Heidenröslein') -and $text.Contains('项目译文')) '桌面笔记展示地域、词曲署名、作品原名和译文'
}finally{$w.Close()}
OpenChat $playStore
try{Say '你读完整部 Hamlet 了吗？' $false;$reply=$playStore.Load()[-1]
 Check ($reply.ReadingLink -and $reply.Text.Contains('独白选句') -and !$reply.Text.Contains('读完了《哈姆雷特》')) '读完戏剧选段不会声称读完全剧'
}finally{$w.Close()}
[ordered]@{binary=(Get-FileHash $release).Hash;clock='simulated dates';checks=$checks;works=$samples}|ConvertTo-Json -Depth 5|Set-Content -Encoding utf8 (Join-Path (Join-Path $root 'build') $Report)
Write-Host ($checks.Count.ToString()+' world reading checks passed')
