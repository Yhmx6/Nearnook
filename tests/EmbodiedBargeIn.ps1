param([string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$ev=if($EvidenceDirectory){$EvidenceDirectory}else{Join-Path $root 'build/v32-embodied-presence'}
$env:TEMP=Join-Path $ev 'temp';$env:TMP=$env:TEMP
$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'qwen';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
[void][IO.Directory]::CreateDirectory($env:TEMP)
Add-Type -AssemblyName PresentationFramework
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.Fixture.dll'))
$checks=[Collections.Generic.List[string]]::new()
function Check($ok,$name){if(!$ok){throw "FAIL $name"};$checks.Add($name);Write-Output "PASS $name"}
function Reject($fn,$name){$rejected=$false;try{& $fn}catch{$rejected=$true};Check $rejected $name}
$path=Join-Path $ev ('session-'+[guid]::NewGuid().ToString('N')+'/conversation.json')
$store=[WhaleChat.ChatStore]::new($path)
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
$user=[WhaleChat.Message]::new($true,'说说海边吧')
$bot=[WhaleChat.Message]::new($false,'海风吹过🌊，远方的灯塔还有一句未播出的尾声。')
$rows.Add($user);$rows.Add($bot);$store.Save($rows)
$session=[WhaleChat.CompanionSession]::new($store);$session.Reload()
try{
 $run='test-1';$null=$session.StartSpeech($bot.MessageId,$bot.Text,$run)
 $a=$session.RecordSpeech($bot.MessageId,$run,5,'progress');Check ($a.SpokenLength -eq 4) '不拆分 UTF-16 代理对'
 $a=$session.RecordSpeech($bot.MessageId,$run,6,'interrupted');Check ($a.SpokenLength -eq 6 -and $a.SpeechState -eq 'interrupted' -and $a.SpeechInterrupted) '插话持久化精确确认位置'
 $late=$session.RecordSpeech($bot.MessageId,$run,$bot.Text.Length,'completed');Check ($late.SpokenLength -eq 6 -and $late.SpeechInterrupted) '迟到结束事件不能覆盖中断'
 $a.SpokenLength=99;Check (($session.Snapshot()|Where-Object MessageId -eq $bot.MessageId).SpokenLength -eq 6) '返回快照不泄漏可变账本'
 $persisted=$store.Load()|Where-Object MessageId -eq $bot.MessageId
 Check ([WhaleChat.EmbodiedVoice]::HeardText($persisted) -eq $bot.Text.Substring(0,6)) '上下文只认已读前缀'
 $settings=[WhaleChat.ModelSettings]::new()
 $payload=[WhaleChat.ChatApi].GetMethod('Payload',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($settings,'继续说吧',$store.Load(),$false))
 Check ($payload.Contains('语音交付已中断') -and !$payload.Contains('未播出的尾声')) '真实 ModelApi 请求不包含未播尾声'
 $session.Dispose();$session=[WhaleChat.CompanionSession]::new($store);$session.Reload()
 $persisted=$session.Snapshot()|Where-Object MessageId -eq $bot.MessageId
 Check ($persisted.SpokenLength -eq 6 -and $persisted.SpeechState -eq 'interrupted') '重建会话仍保留中断回执'
 $late=$session.RecordSpeech($bot.MessageId,$run,$bot.Text.Length,'completed');Check ($late.SpeechState -eq 'interrupted') '重启旧 run 不可升级完成'
 Reject {$null=$session.StartSpeech($user.MessageId,$user.Text,'invalid')} '不能朗读用户消息'
 Reject {$null=$session.StartSpeech($bot.MessageId,'过时正文','invalid')} '正文版本不匹配拒绝'
 $null=$session.StartSpeech($bot.MessageId,$bot.Text,'test-2')
 Reject {$null=$session.RecordSpeech($bot.MessageId,'test-2',$bot.Text.Length+1,'completed')} '越界回执拒绝'
 $null=$session.RecordSpeech($bot.MessageId,'test-2',8,'progress')
 Reject {$null=$session.RecordSpeech($bot.MessageId,'test-2',2,'progress')} '回执位置不能倒退'
 $a=$session.RecordSpeech($bot.MessageId,'test-2',$bot.Text.Length,'completed')
 Check ($a.SpokenLength -eq $bot.Text.Length -and $a.SpeechState -eq 'completed' -and !$a.SpeechInterrupted) '播放完成记录全文'
 $null=$session.StartSpeech($bot.MessageId,$bot.Text,'test-3');$null=$session.RecordSpeech($bot.MessageId,'test-3',6,'progress')
 $turn=$session.BeginTurn();try{$late=$session.RecordSpeech($bot.MessageId,'test-3',$bot.Text.Length,'completed');Check ($late.SpokenLength -eq 6) '新回合封存朗读不干扰在途提交'}finally{$turn.Dispose()}
 Check (($store.Load()|Where-Object MessageId -eq $bot.MessageId).Text -eq $bot.Text) '原文未裁剪或覆盖'
 $null=$session.StartSpeech($bot.MessageId,$bot.Text,'test-4')
 $lock=[IO.File]::Open($path,'Open','Read','Read')
 try{Reject {$null=$session.RecordSpeech($bot.MessageId,'test-4',6,'interrupted')} '磁盘锁定时不冒充回执成功';Check (($session.Snapshot()|Where-Object MessageId -eq $bot.MessageId).SpokenLength -eq 0) '写入失败不提前变更内存账本'}finally{$lock.Dispose()}
 $a=$session.RecordSpeech($bot.MessageId,'test-4',6,'interrupted');Check ($a.SpokenLength -eq 6) '释放文件锁后可重试回执'
 [ordered]@{passed=$true;checks=$checks;archive=$path}|ConvertTo-Json -Depth 4|Set-Content -Encoding UTF8 (Join-Path $ev 'barge-in-session.json')
}finally{$session.Dispose()}
