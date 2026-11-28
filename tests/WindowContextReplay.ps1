param([switch]$Baseline)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. (Join-Path $root 'tests/G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root 'build/WhaleChat.PowerShell.dll')
$dir=Join-Path $root ('build/window-context-'+[guid]::NewGuid().ToString('N'))
$checks=[Collections.Generic.List[object]]::new()
function Probe($label,$ok,$observed){
    $checks.Add([ordered]@{label=$label;passed=[bool]$ok;observed=$observed})
}
function NewWindow($store){
    $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $w=$chat.View
    $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000
    $w.ShowInTaskbar=$false;$w.ShowActivated=$false
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
    $w.Show();Pump
    return $chat
}
function Talk($chat,$line){
    $w=$chat.View
    Say $line $false
    $rows=$s.Load()
    if($rows[-2].Text -cne $line){throw "消息没有提交：$line"}
    return $rows[-1].Text
}
function Store($label){[WhaleChat.ChatStore]::new((Join-Path $dir "$label/conversation.json"))}
function Session($store){$ss=[WhaleChat.CompanionSession]::new($store,[G3Vectors]::new());$ss.Reload();return $ss}
$s=Store 'diary'
$a=NewWindow $s
try{
    $null=Talk $a '记进日记：我给溪边的小船起名叫晚潮。'
    $null=Talk $a '记进日记：我修好了阁楼的挂钟。'
    $null=Talk $a '你还记得溪边那艘船叫什么吗？'
    $b=NewWindow $s
    try{
        $null=Talk $b '你还记得阁楼的挂钟吗？'
        $ans=Talk $a '把这件事忘掉。'
        $rows=$s.Load()
        $boat=$rows|Where-Object Text -ceq '记进日记：我给溪边的小船起名叫晚潮。'
        $clock=$rows|Where-Object Text -ceq '记进日记：我修好了阁楼的挂钟。'
        Probe '跨窗用“这件事”只遗忘眼前那页' ($boat.ContextBlocked -and !$clock.ContextBlocked) @{reply=$ans;boatBlocked=$boat.ContextBlocked;clockBlocked=$clock.ContextBlocked}
    }finally{$b.View.Close()}
}finally{$a.View.Close()}

$s=Store 'withdrawn-focus'
$a=NewWindow $s
try{
    $null=Talk $a '记进日记：小舟叫柳叶。'
    $null=Talk $a '记进日记：阁楼的挂钟叫青铜。'
    $null=Talk $a '你还记得小舟叫什么吗？'
    $b=NewWindow $s
    try{
        $null=Talk $b '把小舟忘掉。'
        $null=Talk $b '你还记得阁楼的挂钟吗？'
        $ans=Talk $a '它其实叫白羽。'
        $clock=$s.Load()|Where-Object Text -ceq '记进日记：阁楼的挂钟叫青铜。'
        Probe '原页已撤回时旧窗口改口不会落到下一页' (!$clock.ContextBlocked -and $ans.Contains('变动') -and !$s.Load()[-2].DiaryTurn) $ans
    }finally{$b.View.Close()}
}finally{$a.View.Close()}

$s=Store 'cancel'
$a=NewWindow $s
try{
    $null=Talk $a '1小时后问我鱼缸换水了吗'
    $b=NewWindow $s
    try{
        $null=Talk $b '2小时后问我画稿装裱好了吗'
        $ans=Talk $a '取消回访。'
        $pending=@($s.Load()|Where-Object FollowUpState -eq 'pending')
        Probe '旧窗取消回访不会取消另一窗口新建的约定' ($pending.Count -eq 1 -and $pending[0].FollowUpTopic.Contains('装裱') -and $ans.Contains('装裱')) $ans
        $confirmed=Talk $a '取消回访。'
        Probe '看过新约定后可正常取消' (@($s.Load()|Where-Object FollowUpState -eq 'pending').Count -eq 0 -and $confirmed.Contains('约定取消了')) $confirmed
    }finally{$b.View.Close()}
}finally{$a.View.Close()}

$s=Store 'stale-control'
$a=NewWindow $s
try{
    $null=Talk $a '1小时后问我画稿装框了吗'
    $w=$a.View;Click $w ConsoleOpen;Click $w BehaviorToggle
    $b=NewWindow $s
    try{
        $null=Talk $b '2小时后问我书柜组装了吗'
        Click $w CancelDue
        $label=$w.FindName('AppointmentInfo').Text
        $pending=@($s.Load()|Where-Object FollowUpState -eq 'pending')
        Probe '控制台第一次点击保留新回访并显示更新话题' ($label.Contains('书柜') -and $pending.Count -eq 1) $label
        Click $w CancelDue
        Probe '控制台核对后第二次点击可取消新回访' (@($s.Load()|Where-Object FollowUpState -eq 'pending').Count -eq 0 -and $w.FindName('BehaviorResult').Text.Contains('已保存')) $w.FindName('BehaviorResult').Text
    }finally{$b.View.Close()}
}finally{$a.View.Close()}

$s=Store 'console-cancel'
$a=NewWindow $s
try{
    $null=Talk $a '1小时后问我竹架装好了吗'
    $stale=$s.Load()
    $w=$a.View
    Click $w ConsoleOpen
    Click $w BehaviorToggle
    Click $w CancelDue
    $cancelled=($s.Load()|Where-Object FollowUpTopic).FollowUpState
    $stale.Add([WhaleChat.Message]::new($true,'隔壁窗口先前准备好的草稿'))
    $rejected=$false
    try{$s.Save($stale)}catch{$rejected=$_.Exception.GetBaseException().GetType().Name -eq 'ConversationConflictException'}
    $stored=($s.Load()|Where-Object FollowUpTopic).FollowUpState
    Probe '控制台取消后，使用旧快照的提交无法复活回访' ($cancelled -eq 'cancelled' -and $rejected -and $stored -eq 'cancelled') @{afterClick=$cancelled;afterStaleSave=$stored;rejected=$rejected}
}finally{$a.View.Close()}

$s=Store 'quiet-rename'
$a=NewWindow $s
try{
    $null=Talk $a '记进日记：溪边的小船叫晚潮。'
    $null=Talk $a '1小时后问我晚潮的小船在晚潮出版社门口补漆完了吗'
    $due=($s.Load()|Where-Object FollowUpState -eq 'pending').FollowUpDue
    $null=Talk $a '暂停回访。'
    $null=Talk $a '你还记得溪边那艘船叫什么吗？'
    $null=Talk $a '它其实叫晨汐。'
    $ans=Talk $a '它其实叫归帆。'
    $pending=@($s.Load()|Where-Object FollowUpState -eq 'pending')
    Probe '连续两次改船名只更新船名并保留原期限' ($pending.Count -eq 1 -and $pending[0].FollowUpDue -eq $due -and $pending[0].FollowUpTopic -ceq '归帆的小船在晚潮出版社门口补漆完了吗') $ans
    $ss=Session $s
    try{
        $t=$due.AddSeconds(2)
        $null=$ss.Tick($t,[WhaleChat.AttentionSnapshot]::new())
        Probe '到期时仍尊重暂停' (@($s.Load()|Where-Object {$_.Proactive -and $_.Text.Contains('补漆')}).Count -eq 0) $ss.LastDecision.Kind
        $null=Talk $a '恢复回访。'
        $null=$ss.Tick($t.AddMinutes(2),[WhaleChat.AttentionSnapshot]::new())
        $delivered=@($s.Load()|Where-Object {$_.Proactive -and $_.Text.Contains('补漆')})
        Probe '已打开的旧会话也能收到另一窗口恢复的到期约定' ($delivered.Count -eq 1) $ss.LastDecision.Kind
        $fresh=Session $s
        try{$null=$fresh.Tick($t.AddMinutes(3),[WhaleChat.AttentionSnapshot]::new())}finally{$fresh.Dispose()}
        $sent=@($s.Load()|Where-Object {$_.Proactive -and $_.Text.Contains('补漆')})
        Probe '重启后总共只提醒一次且对象名称准确' ($sent.Count -eq 1 -and $sent[0].Text.Contains('归帆的小船在晚潮出版社')) @($sent|ForEach-Object Text)
    }finally{$ss.Dispose()}
}finally{$a.View.Close()}
$report=[ordered]@{binary=(Get-FileHash (Join-Path $root 'build/WhaleChat.PowerShell.dll')).Hash;checks=$checks.ToArray()}
$name=if($Baseline){'WindowContext-Baseline.json'}else{'WindowContext-Acceptance.json'}
$report|ConvertTo-Json -Depth 6|Set-Content -Encoding UTF8 (Join-Path $root "build/$name")
$checks|ForEach-Object {Write-Host ($_.passed.ToString()+' '+$_.label)}
if(!$Baseline -and @($checks|Where-Object {!$_.passed}).Count){throw '跨窗口专项未通过'}
