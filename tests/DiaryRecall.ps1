$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root 'build/WhaleChat.PowerShell.dll')
$dir=Join-Path $root ('build/diary-recall-'+[guid]::NewGuid().ToString('N'))
$checks=[Collections.Generic.List[string]]::new()
$s=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
function Assert($ok,$name){if(!$ok){throw $name};$checks.Add($name)}
function OpenWindow {
 $script:chat=[WhaleChat.ChatWindow]::new($s,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show();Pump
}
function Talk($line){$n=$s.Load().Count;Say $line $false;$rows=$s.Load();if($rows.Count -le $n -or $rows[-2].Text -cne $line){throw "未保存：$line $($w.FindName('Notice').Visibility)"};return $rows[-1].Text}
function Seed($line,$days){
 $rows=$s.Load();$m=[WhaleChat.Message]::new($true,'记进日记：'+$line);$m.When=[datetime]::UtcNow.AddDays(-$days);$m.DiaryDay=$m.When.ToLocalTime().ToString('yyyy-MM-dd')
 $a=[WhaleChat.Message]::new($false,'我记下了。');$a.When=$m.When;$a.ContextSources=@($m.MessageId+'@input');$rows.Add($m);$rows.Add($a);$s.Save($rows);return $m
}
function Diary {
 $session=$chat.GetType().GetField('session',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($chat)
 $book=$session.GetType().GetMethod('OpenBooks',[Reflection.BindingFlags]'Instance,NonPublic').Invoke($session,$null)
 return $book.GetType().GetField('Diary',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($book)|ForEach-Object {$_.GetType().GetField('Body',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($_)}
}
$river=Seed '我们给溪边的小船取名叫晚潮。' 26
$clock=Seed '我修好了阁楼的挂钟。' 22
OpenWindow
try{
 $a=Talk '我又画了那艘船。';Assert ($a.Contains('晚潮') -and $a.Contains($river.DiaryDay) -and !$a.Contains('我看见')) '跨二十六个模拟日、换说法，定位到用户告诉她的事'
 $rows=$s.Load();Assert ($rows[-2].DiaryTurn.Sources[0] -eq $river.MessageId -and $rows[-1].ContextSources.Count -eq 2) '回忆引用当前段落和本次输入'
 $a=Talk '我准备买一本日记本。';Assert (!$s.Load()[-2].DiaryTurn -and !$a.Contains('翻了日记')) '普通聊到日记本时不触发翻阅'
 $a=Talk '你还记得自行车锁放哪里了吗？';Assert (!$a.Contains('晚潮') -and !$s.Load()[-2].DiaryTurn) '无关询问不借用船的经历'
 $a=Talk '阁楼里那只钟，日记里还记得吗？';Assert ($a.Contains('修好了') -and !$a.Contains('晚潮')) '第二种物件与措辞检索独立'
}finally{$w.Close()}
$coast=Seed '海湾里的小船名叫青羽。' 15
OpenWindow
try{
 $a=Talk '还记得那艘船叫什么吗？';Assert ($a.Contains('哪一段') -and $a.Contains('晚潮') -and $a.Contains('青羽')) '两艘都符合，先列出两段询问'
 $a=Talk '我指的是溪边那艘。';Assert ($a.Contains('晚潮') -and !$a.Contains('青羽')) '短句澄清只取一段'
 $a=Talk '它其实叫晨汐。';Assert ($a.Contains('晨汐') -and !$a.Contains('晚潮')) '随口更正后回复只展示新版本'
 $diary=(Diary) -join ' ';Assert ($diary.Contains('晨汐') -and $diary.Contains('青羽') -and !$diary.Contains('晚潮')) '翻开的日记与对话同步更正'
 $a=Talk '上次溪边那艘船后来叫什么来着？';Assert ($a.Contains('晨汐') -and !$a.Contains('晚潮')) '再次提起只唤回更正后的内容'
 1..2|%{$null=Talk '那艘溪边的小舟，你还记得吗？'}
 $rows=$s.Load();Assert (@($rows|Where-Object {$_.DiaryEcho -and ($_.OwnChoice -or $_.Proposal -or $_.Growth -or $_.DiaryDay)}).Count -eq 0) '重复翻阅没有造出新日记、选择或成长证据'
 $before=@(Diary).Count;$a=Talk '如果我说把那艘船忘掉会怎样？';Assert (@(Diary).Count -eq $before -and !$s.Load()[-2].DiaryTurn) '假设不是遗忘指令'
 $a=Talk '把那艘船忘掉。';Assert ($a.Contains('哪一段') -and @(Diary).Count -eq $before) '遗忘指代不清时保留两段'
 $a=Talk '是海湾那艘。';Assert ($a.Contains('撤下') -and ((Diary) -join ' ') -notmatch '青羽') '澄清遗忘只撤下海湾那页'
}finally{$w.Close()}
OpenWindow
try{
 $a=Talk '我又画了那艘船。';Assert ($a.Contains('晨汐') -and !$a.Contains('青羽') -and !$a.Contains('晚潮')) '重启后只回忆幸存的新版本'
 $a=Talk '把这件事忘掉。';Assert ($a.Contains('撤下')) '可以忘掉刚刚唤回的那件事'
 $a=Talk '日记里那艘船叫什么来着？';Assert ($a.Contains('没找到') -and !$a.Contains('晨汐')) '明确遗忘后无法通过日记找回'
 $a=Talk '那只钟你还记得吗？';Assert ($a.Contains('挂钟')) '遗忘两条船的经历不会影响挂钟'
 $ctx=[WhaleChat.MemoryCycle]::Recent($s.Load(),[DateTime]::UtcNow,'讲点往事')|% Text
 Assert (($ctx -join ' ') -notmatch '青羽|晚潮|晨汐') '普通模型的近期上下文不再转述已撤回的内容'
 $a=Talk '把这件事从日记里移除。';Assert ($a.Contains('原来的聊天') -and ((Diary) -join ' ') -notmatch '阁楼') '通过聊天只从日记移除'
}finally{$w.Close()}
OpenWindow
try{
 $a=Talk '日记里阁楼的挂钟呢？';Assert ($a.Contains('没找到') -and !$s.Load().Find({param($m)$m.MessageId -eq $clock.MessageId}).ContextBlocked) '仅从日记移除后，原聊天仍有效，日记不再唤回'
 $a=Talk '记进日记：今天给纸鸢系上了一条蓝尾巴。'
 $a=Talk '日记那只纸鸢后来怎么样？';Assert ($a.Contains('蓝尾巴')) '从真实聊天写入的新段落也能立即使用'
 $stale=$s.Load();$oldPage=$stale[-2].DiaryTurn.Sources[0]
 $a=Talk '不是蓝尾巴，是绿尾巴。';Assert ($a.Contains('绿尾巴') -and !$a.Contains('蓝尾巴')) '指明旧词和新词可订正非名字细节'
 $a=Talk '更正日记：不是绿尾巴，是红尾巴。';Assert ($a.Contains('红尾巴') -and !$a.Contains('绿尾巴')) '连续更正只沿当前版本继续'
 $null=Talk '我们换个话题吧。'
 $count=@(Diary).Count;$a=Talk '那只纸鸢叫北斗。';Assert (!$s.Load()[-2].DiaryTurn -and @(Diary).Count -eq $count) '普通分享一个名字不会暗中改写上页'
 $current=$s.Load();$command=[WhaleChat.Message]::new($true,'忘掉旧页');$command.DiaryTurn=[WhaleChat.DiaryTurn]::new();$command.DiaryTurn.Action='forget';$command.DiaryTurn.Sources=@($oldPage)
 $current.Add($command);$failed=$false;try{$s.Save($current)}catch{$failed=$true};Assert ($failed -and ((Diary) -join ' ').Contains('红尾巴')) '过期的旧页操作在持久化时被拒绝，当前更正保留'
 $current=$s.Load();$before=(Get-FileHash (Join-Path $dir 'conversation.json')).Hash;$s.Save($current)
 Assert ((Get-FileHash (Join-Path $dir 'conversation.json')).Hash -eq $before) '相同记录重复提交不复制段落或操作'
 $api=[WhaleChat.MemoryCycle]::Recent($s.Load(),[DateTime]::UtcNow,'纸鸢')|% Text
 Assert (($api -join ' ') -notmatch '蓝尾巴|绿尾巴') '更正指令里提到的旧词也不会被送入近期上下文'
}finally{$w.Close()}
# A separate local archive contains an actual completed photo activity and two dated reading passages.
$s=[WhaleChat.ChatStore]::new((Join-Path $dir 'works/conversation.json'))
$base=[DateTime]::UtcNow.Date.AddDays(-12).AddHours(8)
$img=Get-ChildItem -LiteralPath (Join-Path $root 'build/real-scenes-data/coco128/images/train2017') -Filter '*.jpg'|Sort-Object Name|Select-Object -First 1
$reader=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.PhotoAttachments').GetMethod('Read',[Reflection.BindingFlags]'NonPublic,Static')
$photo=[WhaleChat.Message]::new($true,'一张午餐便当的照片');$photo.When=$base.AddHours(-1);$photo.PhotoPreviews=$reader.Invoke($null,(,[string[]]@($img.FullName)));$photo.PhotoDescriptions=@('便当盒')
$rows=$s.Load();$rows.Add($photo);$s.Save($rows)
$sess=[WhaleChat.CompanionSession]::new($s,[G3Vectors]::new())
try{$sess.Reload();$sess.Touch($base.AddMinutes(-5));foreach($i in @(0,3,6,9)){$res=$sess.Tick($base.AddSeconds($i),[WhaleChat.AttentionSnapshot]::new());if($res.Error){throw $res.Error}}}finally{$sess.Dispose()}
$rows=$s.Load();$saved=$rows|Where-Object {$_.Journal.State -eq 'saved'}|Select-Object -First 1
if(!$saved){throw '缺少已保存的照片页'}
foreach($i in @(0,1)){
 $m=[WhaleChat.Message]::new($true,'');$m.ConsoleEvent=$true;$m.When=$base.AddDays($i+1);$m.Owner='character'
 $m.Reading=[WhaleChat.ReadingPage]::new();$m.Reading.Book='bell-classic-v1';$m.Reading.Part=$i;$m.Reading.Quote='一钟独鸣';$m.Reading.Feeling=@('第一次读，我在等它再响。','再读，我更想留住安静的那一刻。')[$i];$rows.Add($m)
}
$s.Save($rows)
OpenWindow
try{
 $a=Talk '日记里那张照片写了什么？';Assert ($a.Contains($saved.Journal.Caption) -and $s.Load()[-2].DiaryTurn.Sources[0] -eq $saved.MessageId) '聊天可翻到真正保存的照片题注'
 $null=Talk '便当盒那张先别点评。';$a=Talk '日记里那张照片写了什么？';Assert ($a.Contains('没找到') -and !$a.Contains($saved.Journal.Caption)) '指定照片暂停后日记回忆也立即失效'
 $null=Talk '便当盒那张现在可以聊了。';$a=Talk '日记里那张照片写了什么？';Assert ($a.Contains($saved.Journal.Caption)) '照片恢复后仍引用原题注'
 $a=Talk '日记里的读书短笺呢？';Assert ($a.Contains('哪一段') -and $a.Contains('再读')) '同一部作品有两段真实感受时先澄清'
 $a=Talk '第二条';Assert ($a.Contains('安静的那一刻') -and !$a.Contains('在等它再响')) '只取选定日期的读后感'
 $day=$base.AddDays(1).ToLocalTime().ToString('yyyy-MM-dd')
 $a=Talk ($day+' 的日记写了什么？');Assert ($a.Contains('我在等它再响') -and !$a.Contains('安静的那一刻')) '按旧日期翻阅能保留当时的感受'
}finally{$w.Close()}
[ordered]@{binary=(Get-FileHash (Join-Path $root 'build/WhaleChat.PowerShell.dll')).Hash;checks=$checks;fixtures=$dir}|ConvertTo-Json|Set-Content -Encoding utf8 (Join-Path $root 'build/DiaryRecall-Acceptance.json')
Write-Host ($checks.Count.ToString()+' checks passed '+$dir)
