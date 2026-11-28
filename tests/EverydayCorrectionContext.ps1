param(
    [string]$AssemblyPath=(Join-Path (Split-Path $PSScriptRoot -Parent) 'build/WhaleChat.PowerShell.dll'),
    [string]$ReportPath,
    [switch]$Baseline
)
$ErrorActionPreference='Stop'
$release=(Resolve-Path -LiteralPath $AssemblyPath).Path
Add-Type -AssemblyName PresentationFramework,System.Web.Extensions,System.Net.Http
$assembly=[Reflection.Assembly]::LoadFrom($release)
$static=[Reflection.BindingFlags]'Static,NonPublic'
$instance=[Reflection.BindingFlags]'Instance,NonPublic'
$payload=$assembly.GetType('WhaleChat.ChatApi').GetMethod('Payload',$static)
$recall=$assembly.GetType('WhaleChat.MemoryCycle').GetMethod('RecallForReply',$static)
$timelineType=$assembly.GetType('WhaleChat.EverydayContinuity')
$settings=[WhaleChat.ModelSettings]::new().Change('https://fixture.invalid','fixture',$null,$false)
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
$checks=[Collections.Generic.List[object]]::new()
$now=[datetime]::UtcNow
$start=$now.ToLocalTime().Date.AddDays(-4).AddHours(8).ToUniversalTime()
function Check($label,[bool]$ok){
    $checks.Add([pscustomobject]@{name=$label;passed=$ok})
    if(!$ok){Write-Host ("FAIL "+$label)}
}
function Exchange($text,$when,$source,$action,$response){
    $u=[WhaleChat.Message]::new($true,$text);$u.When=$when
    if($source){
        $u.Everyday=[WhaleChat.EverydayTurn]::new()
        $u.Everyday.Action=$action;$u.Everyday.Sources=@($source.MessageId+'@input');$u.ContextSources=$u.Everyday.Sources
    }
    $a=[WhaleChat.Message]::new($false,$response);$a.When=$when.AddSeconds(1);$a.ContextSources=@($u.MessageId+'@input')
    $rows.Add($u);$rows.Add($a)
    [pscustomobject]@{user=$u;answer=$a}
}
function Packet {
    $body=$payload.Invoke($null,[object[]]@($settings,'给我讲讲云团为什么会散开。',$rows,$false))
    (($body|ConvertFrom-Json).messages|ForEach-Object content) -join [Environment]::NewLine
}
function Recall-At($query){
    $u=[WhaleChat.Message]::new($true,$query);$u.When=$now
    $t=[Activator]::CreateInstance($timelineType,$instance,$null,[object[]]@($rows,$u),$null)
    $m=$timelineType.GetMethod('Respond',$instance)
    $m.Invoke($t,[object[]]@($u,$rows,$null))
}
function Archive($m,$note){
    $m.MemoryTier='long';$m.MemoryId='memory_'+$m.MessageId
    $m.MemoryName='摊位号牌';$m.MemoryNote=$note;$m.MemoryDate=$start.ToLocalTime().ToString('yyyy-MM-dd')
}
$item=Exchange '操场的旧物集市我还没排好，摊位号牌空着两块。' $start $null $null '好，你接着说。'
$other=Exchange '文化站的旧物集市还差三个摊位，入口的桌子先不摆。' $start.AddMinutes(2) $null $null '嗯。'
$normal=Exchange '操场那场的桌子今天搬到了北门。' $start.AddDays(1) $item.user 'update' '北门的桌子摆好了。'
$old=Exchange '操场那场的号牌，我给它扣上了绿夹子。' $start.AddDays(2) $item.user 'update' '操场号牌扣上绿夹子了。'
$otherProgress=Exchange '文化站那场的号牌由黄绳吊着。' $start.AddDays(2).AddMinutes(3) $other.user 'update' '文化站用的是黄绳。'
$echo=Exchange '刚在操场旁边买了瓶水。' $start.AddDays(2).AddMinutes(5) $null $null '旧断言的派生回复：翠色风铃。'
$echo.answer.ContextSources=@($old.user.MessageId+'@input')
$echo2=Exchange '傍晚风小多了。' $start.AddDays(2).AddMinutes(7) $null $null '转述旧派生回复：石纹雨滴。'
$echo2.answer.ContextSources=@($echo.answer.MessageId+'@input')
$later=Exchange '操场那场我把地图拿到服务台了。' $start.AddDays(3) $item.user 'update' '地图在服务台。'
$uncorrected=Packet
Check '普通推进期间保留多次独立报告' ($uncorrected.Contains($normal.user.Text) -and $uncorrected.Contains($old.user.Text) -and $uncorrected.Contains($later.user.Text))
$fixed=Exchange '操场那场我说错了，其实夹的是蓝夹子，不是绿的。' $start.AddDays(3).AddMinutes(2) $item.user 'correct' '好，我按蓝夹子记。'
$after=Packet
Check '当前模型请求不再发送已经否认的完整旧断言和助手复述' (!$after.Contains($old.user.Text) -and !$after.Contains($old.answer.Text))
Check '当前模型请求不携带依赖旧断言的多层复述' (!$after.Contains($echo.answer.Text) -and !$after.Contains($echo2.answer.Text))
Check '同一物件的早一步进展、插在改口前的另一动作仍在' ($after.Contains($normal.user.Text) -and $after.Contains($later.user.Text))
Check '原始事项、另一物件和与旧复述邻接的用户原话仍在' ($after.Contains($item.user.Text) -and $after.Contains($otherProgress.user.Text) -and $after.Contains($echo.user.Text) -and $after.Contains($echo2.user.Text))
Check '当前请求保留新说法' ($after.Contains($fixed.user.Text) -and $after.Contains($fixed.answer.Text))
$dated=Recall-At '操场那场的摊位号牌，前天最后弄到哪一步？'
Check '明确追问前天时仍可回看当时的原话' ($dated -match '绿夹子' -and $dated -notmatch '蓝夹子')
$current=Recall-At '操场那场的摊位号牌，现在最后弄到哪一步？'
Check '普通当前状态能够定位就地更正' ($current -match '蓝夹子')
Archive $old.user '摊位号牌旧档案哨兵'
Archive $otherProgress.user '摊位号牌有效档案哨兵'
$hits=[Collections.Generic.List[WhaleChat.Message]]::new();$hits.Add($old.user);$hits.Add($otherProgress.user)
$archiveQuery=[WhaleChat.Message]::new($true,'回想摊位号牌')
$fromHits=$recall.Invoke($null,[object[]]@($archiveQuery,$rows,'摊位号牌',$now,$hits)) -join ' '
Check '本地语义命中排除被改口的摘要' ($fromHits -notmatch '旧档案哨兵' -and $fromHits -match '有效档案哨兵')
$local=$recall.Invoke($null,[object[]]@($archiveQuery,$rows,'摊位号牌',$now,$null)) -join ' '
Check '本地关键词检索同样排除过期摘要' ($local -notmatch '旧档案哨兵' -and $local -match '有效档案哨兵')
$live=$rows | Where-Object MessageId -eq $otherProgress.user.MessageId
$retired=$rows | Where-Object MessageId -eq $old.user.MessageId
Check '仅有效的长期命中写回访问时间' ($live.MemoryLastUsed -eq $now -and !$retired.MemoryLastUsed)
$retired.ContextBlocked=$true
$withdrawn=Packet
Check '撤回旧依据后旧断言与可能复述该来源的纠正都不外发' (!$withdrawn.Contains($old.user.Text) -and !$withdrawn.Contains($fixed.user.Text) -and !$withdrawn.Contains($fixed.answer.Text) -and !$withdrawn.Contains($echo2.answer.Text))
Check '撤回原证据后当前状态不再复述该条更正内容' ((Recall-At '操场那场的摊位号牌，现在最后弄到哪一步？') -notmatch '绿夹子|蓝夹子')
$retired.ContextBlocked=$false
$fixed.user.ContextBlocked=$true
$withdrawn=Packet
Check '撤回更正不会复活旧断言，另一事项仍可见' (!$withdrawn.Contains($old.user.Text) -and !$withdrawn.Contains($fixed.user.Text) -and $withdrawn.Contains($otherProgress.user.Text))
# Also cover an archive with no intervening progress that could mask a resurrection.
$null=$rows.Remove($later.user);$null=$rows.Remove($later.answer)
Check '撤回更正后当前状态也不能退回被否认的断言' ((Recall-At '操场那场的摊位号牌，现在最后弄到哪一步？') -notmatch '绿夹子')
$passed=@($checks|Where-Object passed).Count
$result=[ordered]@{binary=(Get-FileHash $release).Hash;test=(Get-FileHash $PSCommandPath).Hash;mode='synthetic turns, production payload and local recall; no network';passed=$passed;total=$checks.Count;checks=$checks.ToArray()}
if($ReportPath){$result|ConvertTo-Json -Depth 4|Set-Content -Encoding utf8 -LiteralPath $ReportPath}
Write-Output ("$passed/$($checks.Count)")
if(!$Baseline -and $passed -ne $checks.Count){throw '就地更正上下文验收失败'}
