param([string]$PreviousAudit)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root 'build/WhaleChat.PowerShell.dll')
$folder=Join-Path $root ('build/mechanism-repair-'+[guid]::NewGuid().ToString('N'))
$checks=[Collections.Generic.List[string]]::new()
function Verify($ok,$name){if(!$ok){throw "FAIL $name"};$checks.Add($name);Write-Host "PASS $name"}
function Store($label){return [WhaleChat.ChatStore]::new((Join-Path $folder "$label/conversation.json"))}
function Speak($line){Say $line $false;$list=$s.Load();if($list[-2].Text -cne $line){throw "未保存 $line"};return $list[-2]}
function Hash($p){(Get-FileHash -LiteralPath $p).Hash}
function Stale($action){try{&$action;return $false}catch{return $_.Exception.GetBaseException().GetType().Name -eq 'ConversationConflictException'}}

$s=Store 'objects'
$chat=[WhaleChat.ChatWindow]::new($s,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new());$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show();Pump
try{
    $west=Speak '记进日记：西廊的壁灯叫松照。'
    $null=Speak '记进日记：东廊的壁灯叫松照。'
    $positive=Speak '还记得西廊那盏名为松照的壁灯吗？'
    Verify ($positive.DiaryTurn.Action -eq 'recall' -and $positive.DiaryTurn.Sources[0] -eq $west.MessageId) '同名壁灯的自然描述能直接定位'
    $wrong=Speak '还记得西廊那盏名为海贝的壁灯吗？'
    Verify ($wrong.DiaryTurn.Action -ne 'recall') '地点吻合但名字冲突时不会错认'
    $wrong=Speak '还记得西廊那只叫松照的猫吗？'
    Verify ($wrong.DiaryTurn.Action -ne 'recall') '名称地点都相同仍尊重物件类型'
    $pending=Speak '1小时后问我西廊的松照修好了吗'
    Verify ($pending.FollowUpSourceId -eq $west.MessageId) '省略量词的地点描述同样能定位回访'
    $null=Speak '1小时后问我长途车票拿到了吗'
    Verify (@($s.Load()|Where-Object {$_.FollowUpState -eq 'pending' -and !$_.FollowUpSourceId -and $_.FollowUpTopic.Contains('长途车票')}).Count -eq 1) '独立提醒无需已有日记对象'
}finally{$w.Close()}

$s=Store 'receipts';$p=Join-Path $s.DataDirectory 'conversation.json'
$attempt=$s.Load();$u=[WhaleChat.Message]::new($true,'试验观察')
$attempt.Add($u);$attempt.Add([WhaleChat.Message]::new($false,'已记录'))
$retry=[Collections.Generic.List[WhaleChat.Message]]::new($attempt)
$s.SaveExchange($attempt,$u.MessageId)
$more=$s.Load();$more.Add([WhaleChat.Message]::new($true,'另一扇窗口后来的输入'));$s.Save($more);$hash=Hash $p
$s.SaveExchange($retry,$u.MessageId)
Verify ((Hash $p) -eq $hash -and $retry.Count -eq 3) '迟到的相同请求读回已提交结果并保留后来写入'
$retry[0].Text='换了操作内容'
$denied=$false;try{$s.SaveExchange($retry,$u.MessageId)}catch{$denied=$_.Exception.GetBaseException().Message.Contains('发生了变化')}
Verify ($denied -and (Hash $p) -eq $hash) '相同请求标识不能提交另一内容'
$old=$s.Load();$update=$s.Load();$update[0].MemoryLastUsed=[DateTime]::UtcNow;$s.Save($update)
$update[0].MemoryLastUsed=$null;$s.Save($update)
$old.Add([WhaleChat.Message]::new($true,'已过期的草稿'))
Verify (Stale {$s.Save($old)}) '字段改动后又恢复原值也拒绝旧快照'
$before=Hash $p;$s.Save($s.Load())
Verify ((Hash $p) -eq $before) '空保存保持现有字节和提交版本'
$uncertain=$s.Load();$uncertain.Add([WhaleChat.Message]::new($true,'等待重试的孤立提交'))
$held=[IO.File]::Open($p,'Open','Read','Read')
try{
    $failed=$false;try{$s.Save($uncertain)}catch{$failed=$true}
    Verify ($failed -and (Hash $p) -eq $before) '替换失败时原文件和版本同时保留'
}finally{$held.Dispose()}
$s.Save($uncertain);Verify ($s.Load()[-1].Text -eq '等待重试的孤立提交') '解除占用后的同一快照可再保存'

$s=Store 'album-links'
$page=[WhaleChat.Message]::new($false,'没有原图的一页')
$page.ConsoleEvent=$true;$page.Journal=[WhaleChat.JournalPage]::new()
$page.Journal.Created=[datetime]::UtcNow;$page.Journal.Saved=$page.Journal.Created
$page.Journal.Id='page_missing_source';$page.Journal.SourceId='msg_missing';$page.Journal.State='saved'
$share=[WhaleChat.Message]::new($false,'旧相册分享');$share.Proactive=$true;$share.JournalLink=$page.Journal.Id
$tail=[WhaleChat.Message]::new($false,'隔天又提过相册');$tail.Proactive=$true;$tail.ContextSources=@($share.MessageId+'@1')
$orphan=[WhaleChat.Message]::new($false,'页已缺失的分享');$orphan.Proactive=$true;$orphan.JournalLink='page_absent'
$other=[WhaleChat.Message]::new($false,'今天的薄荷');$other.Proactive=$true
$entries=$s.Load();foreach($row in @($tail,$other,$share,$orphan,$page)){$entries.Add($row)}
$s.Save($entries);$saved=$s.Load()
Verify ($saved[4].ContextBlocked -and $saved[2].ContextBlocked -and $saved[0].ContextBlocked) '原图缺失的相册页及两层转述全部退出上下文'
Verify ($saved[3].ContextBlocked -and !$saved[1].ContextBlocked) '失去相册页的分享被撤回，活动标识为空不影响独立记忆'

if($PreviousAudit){
    $audit=Get-Content -Raw -Encoding UTF8 $PreviousAudit|ConvertFrom-Json
    $oldFile=Join-Path $audit.fixtureDirectory 'sources-reading-link-only/conversation.json'
    $original=Hash $oldFile
    $s=Store 'reversed';$p=Join-Path $s.DataDirectory 'conversation.json'
    $null=[IO.Directory]::CreateDirectory($s.DataDirectory)
    $legacy=Get-Content -Raw -Encoding utf8 $oldFile|ConvertFrom-Json
    $entries=@($legacy|Where-Object {$_.Reading -or $_.ReadingLink -or $_.Proactive})
    [Array]::Reverse($entries)
    [IO.File]::WriteAllText($p,(ConvertTo-Json -InputObject $entries -Depth 30 -Compress),[Text.UTF8Encoding]::new($false))
    $before=Hash $p;$loaded=$s.PreviewMigration()
    $share=$loaded|Where-Object ReadingLink
    $echo=$loaded|Where-Object {$_.Text.Contains('上次分享里')}
    $other=$loaded|Where-Object {$_.Text.Contains('薄荷')}
    Verify ($share.ContextBlocked -and $echo.ContextBlocked -and !$other.ContextBlocked -and (Hash $p) -eq $before) '逆序旧档只读预演可撤回两层转述并保留无关经历'
    $s.Save($loaded);$after=Hash $p
    Verify ((Hash ($p+'.pre-generation.bak')) -eq $before -and (Hash $oldFile) -eq $original) '旧格式首次升级保留逐字节备份且不修改输入副本来源'
    $s.Save($s.Load())
    Verify ((Hash $p) -eq $after) '迁移后再次读取保存保持字节稳定'
}
[ordered]@{binary=(Hash (Join-Path $root 'build/WhaleChat.PowerShell.dll'));fixture=$folder;checks=$checks.ToArray()}|ConvertTo-Json -Depth 4|Set-Content -Encoding UTF8 (Join-Path $root 'build/MechanismRepair-Acceptance.json')
