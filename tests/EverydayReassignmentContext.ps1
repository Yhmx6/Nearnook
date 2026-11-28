param([string]$AssemblyPath=(Join-Path (Split-Path $PSScriptRoot -Parent) 'build/WhaleChat.PowerShell.dll'),[string]$ReportPath)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$release=(Resolve-Path -LiteralPath $AssemblyPath).Path
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('whale-reattribution-context-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$privateDll=Join-Path $scratch 'WhaleChat.dll'
Copy-Item -LiteralPath $release -Destination $privateDll
. (Join-Path $root 'tests/G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $privateDll
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$static=[Reflection.BindingFlags]'Static,NonPublic'
$checks=[Collections.Generic.List[object]]::new()
$file=Join-Path $scratch 'case/conversation.json'
$store=[WhaleChat.ChatStore]::new($file)
function Open-Case([switch]$Model){
    $script:api=[G3Api]::new()
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
    if($Model){
        $script:settings=[WhaleChat.ModelSettings]::new().Change('https://fixture.invalid','fixture',$null,$false)
        $settings.GetType().GetProperty('Enabled').GetSetMethod($true).Invoke($settings,@($true))|Out-Null
        $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
    }
}
function Speak([string]$line){
    $count=$store.Load().Count;Say $line $false
    $rows=$store.Load()
    if($rows.Count -lt $count+2 -or $rows[-2].Text -cne $line){throw ('桌面未提交：'+$line)}
    [pscustomobject]@{user=$rows[-2];reply=$rows[-1]}
}
function Verify([string]$name,[bool]$ok){$checks.Add([pscustomobject]@{name=$name;passed=$ok});if(!$ok){Write-Host ('FAIL '+$name)}}
function Capture([string]$q){
    $count=$api.Calls
    $null=Speak $q
    if($api.Live -or $api.Calls -ne $count+1){throw '需要一次生产请求格式的本地捕获'}
    $packet=$api.Body|ConvertFrom-Json
    return (($packet.messages|ForEach-Object content) -join [Environment]::NewLine)
}
Open-Case
try{
    $lamp=Speak '书桌上的台灯底座老是歪，先把工具收好，明天再弄。'
    $drawer=Speak '玄关的抽屉轨道还有一小截没装好，今天先搁着。'
    $step=Speak '那盏台灯，我后来换了片毛毡，现在终于不晃了。'
    Verify '待更正的进展在旧归属产生' ($step.user.Everyday.Sources -contains ($lamp.user.MessageId+'@input'))
}finally{$w.Close()}

# Simulate two earlier assistant answers that rely on the now-obsolete evidence.
# Keep the independently authored user sentences next to them in their original order.
$rows=$store.Load()
$untouched='周末听见有人在阳台吹口琴。'
$derived='当时错误归属导致的合成旧答复：灰色齿鲸。'
$indirect='间接引用上一条旧答复的合成词：纸面燕子。'
$first=[WhaleChat.Message]::new($true,$untouched)
$firstReply=[WhaleChat.Message]::new($false,$derived);$firstReply.ContextSources=@($step.user.MessageId+'@input')
$second=[WhaleChat.Message]::new($true,'忙完以后我去看了云。')
$secondReply=[WhaleChat.Message]::new($false,$indirect);$secondReply.ContextSources=@($firstReply.MessageId+'@input')
foreach($row in $first,$firstReply,$second,$secondReply){$rows.Add($row)}
$store.Save($rows)
Open-Case
try{
    $fix=Speak '刚才说换了毛毡的不是台灯，是玄关的抽屉。'
    Verify '桌面提交的更正引用原进展的稳定 ID' ($fix.user.Everyday.Action -eq 'reassign' -and $fix.user.Everyday.ReplacesId -ceq $step.user.MessageId)
}finally{$w.Close()}
Open-Case -Model
try{
    $packet=Capture '随便给我讲一句关于云会飘去哪儿的感想。'
    Verify '普通模型请求排除完整旧断言' (!$packet.Contains($step.user.Text))
    Verify '普通模型请求排除原来的助手复述' (!$packet.Contains($step.reply.Text))
    Verify '直接、间接引用错归属的旧回复均排除' (!$packet.Contains($derived) -and !$packet.Contains($indirect))
    Verify '伴随旧回复的两句无关用户原话仍在' ($packet.Contains($untouched) -and $packet.Contains($second.Text))
    Verify '合法的新归属说明可进入请求' ($packet.Contains($fix.user.Text) -or $packet.Contains($fix.reply.Text))
    $rows=$store.Load()
    $recent=[WhaleChat.MemoryCycle].GetMethod('SelectRecent',$static)
    $ledger=$recent.Invoke($null,[object[]]@($rows,[datetime]::UtcNow,'',[int]::MaxValue,$true,$true))
    Verify '归属重建的原始链路保留旧进展与更正' (($ledger|Where-Object MessageId -ceq $step.user.MessageId).Count -eq 1 -and ($ledger|Where-Object MessageId -ceq $fix.user.MessageId).Count -eq 1)
    $model=$recent.Invoke($null,[object[]]@($rows,[datetime]::UtcNow,'',[int]::MaxValue,$true,$false))
    Verify '普通近七日回忆排除旧进展' (@($model|Where-Object MessageId -ceq $step.user.MessageId).Count -eq 0)

    # An old structured-memory or semantic hit must not bypass the recent-text filter.
    # Alter only the detached, synthetic read used to build this payload.
    $old=$rows|Where-Object MessageId -ceq $step.user.MessageId|Select-Object -First 1
    $old.MemoryTier='long';$old.MemoryNote='记忆摘要专属哨兵青松针';$old.MemoryName='毛毡';$old.MemoryId='memory_'+$old.MessageId
    $hits=[Collections.Generic.List[WhaleChat.Message]]::new();$hits.Add($old)
    $settings.GetType().GetProperty('SemanticHits',$flags).SetValue($settings,$hits,$null)
    $wire=[WhaleChat.ChatApi].GetMethod('Payload',$static).Invoke($null,[object[]]@($settings,'还记得我之前说过的毛毡吗？',$rows,$false))
    Verify '失效的合成长记忆命中不能从归档重新进入请求' (!$wire.Contains($old.MemoryNote))

    $count=$api.Calls
    $next=Speak '上次那个玄关抽屉，我又把轨道对了一遍，这回推进去挺顺。'
    Verify '转移后的后续进展仍针对新事项' ($next.user.Everyday.Sources -contains ($drawer.user.MessageId+'@input') -and $next.user.Everyday.Action -in @('update','finish'))
    Verify '专用措辞不会把原来讲台灯的进展当作抽屉的旧原话外发' ($api.Calls -eq $count -or !$api.Body.Contains($step.user.Text))
}finally{$w.Close()}

$rows=$store.Load()
($rows|Where-Object MessageId -ceq $step.user.MessageId).ContextBlocked=$true
$store.Save($rows)
Open-Case -Model
try{
    $packet=Capture '再跟我说说晚霞颜色给你的感觉吧。'
    Verify '撤回原进展后不复活旧断言或旧引文' (!$packet.Contains($step.user.Text) -and !$packet.Contains($derived) -and !$packet.Contains($indirect))
    Verify '撤回后的请求排除复述原材料的归属更正' (!$packet.Contains($fix.user.Text) -and !$packet.Contains($fix.reply.Text))
    Verify '撤回这次进展不影响无关原话' ($packet.Contains($untouched))
}finally{$w.Close()}
$passed=@($checks|Where-Object passed).Count
$report=[ordered]@{binary=(Get-FileHash -LiteralPath $release).Hash;mode='WPF and captured production payload, synthetic, no network';passed=$passed;total=$checks.Count;checks=$checks.ToArray()}
if(!$ReportPath){$ReportPath=Join-Path $root 'build/EverydayReassignmentContext.json'}
$report|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 -LiteralPath $ReportPath
Write-Host ("$passed/$($checks.Count) checks")
if($passed -ne $checks.Count){throw '重归属上下文专项未通过'}
