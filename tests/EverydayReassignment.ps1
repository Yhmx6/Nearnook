param(
    [string]$ProjectRoot=(Split-Path $PSScriptRoot -Parent),
    [string]$AssemblyPath,
    [string]$ReportPath,
    [switch]$Baseline
)
$ErrorActionPreference='Stop'
if(!$AssemblyPath){$AssemblyPath=Join-Path $ProjectRoot 'build/WhaleChat.PowerShell.dll'}
$release=(Resolve-Path -LiteralPath $AssemblyPath).Path
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('whale-reassign-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$privateDll=Join-Path $scratch 'WhaleChat.dll'
Copy-Item -LiteralPath $release -Destination $privateDll
. (Join-Path $ProjectRoot 'tests/G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $privateDll
$checks=[Collections.Generic.List[object]]::new()

function Open-Window {
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function Send-Turn([string]$line) {
    $count=$store.Load().Count
    Say $line $false
    $rows=$store.Load()
    if($rows.Count -lt $count+2 -or $rows[-2].Text -cne $line -or $rows[-1].Mine){throw ('桌面未提交这条合成消息：'+$line)}
    $u=$rows[-2];$reply=$rows[-1]
    [pscustomobject]@{input=$line;answer=$reply.Text;id=$u.MessageId;action=$u.Everyday.Action;
        selected=@($u.Everyday.Sources|Where-Object {$_}|ForEach-Object {($_ -split '@')[0]});
        cited=@($reply.ContextSources|Where-Object {$_}|ForEach-Object {($_ -split '@')[0]})}
}
function Record($turn,[bool]$ok,[string]$goal) {
    $checks.Add([pscustomobject]@{scenario=$case;phase=$stage;test=$goal;passed=$ok;input=$turn.input;answer=$turn.answer;action=$turn.action;selected=$turn.selected})
    if(!$ok){Write-Host ('FAIL '+$case+' '+$goal+' '+$turn.answer)}
}
function Restore {
    $w.Close()
    $script:store=[WhaleChat.ChatStore]::new($path)
    Open-Window
}
function Setup([string]$label){
    $script:case=$label
    $script:stage='setup'
    $script:path=Join-Path $scratch ($label+'/conversation.json')
    $script:store=[WhaleChat.ChatStore]::new($path)
    Open-Window
    $script:lamp=Send-Turn '书桌上的台灯底座老是歪，先把工具收好，明天再弄。'
    $script:drawer=Send-Turn '玄关的抽屉轨道还有一小截没装好，今天先搁着。'
    $script:first=Send-Turn '上次那个台灯，我把底座的凹槽擦干净了，先做到这里。'
    $script:moved=Send-Turn '那盏台灯，我后来换了片毛毡，现在终于不晃了。'
    Record $first ($first.selected.Count -eq 1 -and $first.selected[0] -ceq $lamp.id) '改口前，擦凹槽是台灯的前序进展'
    Record $moved ($moved.selected.Count -eq 1 -and $moved.selected[0] -ceq $lamp.id) '改口前，换毛毡最初确实绑在台灯'
}
function Check-States([bool]$movedToDrawer) {
    $a=Send-Turn '那盏台灯，上次最后弄到哪一步？'
    $b=Send-Turn '玄关的抽屉，上次最后弄到哪一步？'
    if($movedToDrawer){
        Record $a ($a.selected -contains $lamp.id -and $a.answer -match '凹槽|擦干净' -and $a.answer -notmatch '毛毡|不晃') '原事项回到移动前的那条进展，仍保留凹槽'
        Record $b ($b.selected -contains $drawer.id -and $b.answer -match '毛毡' -and $b.answer -match '不晃|稳了' -and $b.answer -notmatch '那盏台灯.{0,12}换了|台灯.{0,7}不晃了') '目的事项得到原话中的材料和效果，而非只复述更正指令'
    }else{
        Record $b ($b.selected -contains $drawer.id -and $b.answer -match '轨道|没装好' -and $b.answer -notmatch '毛毡|不晃') '缺少有效归属时不把进展写入最近的另一个事项'
    }
}

foreach($scenario in 'material','reverse-order','unknown-target','withdrawn-progress') {
    Setup $scenario
    try{
        $question=Send-Turn '玄关的抽屉，上次最后弄到哪一步？'
        Record $question ($question.selected -contains $drawer.id -and $question.answer -match '轨道|没装好') '再问另一件事不会把这次查进度当作修改'
        $null=Send-Turn '楼下新开了家面摊，门口挺热闹。'
        if($scenario -eq 'withdrawn-progress'){
            $w.Close()
            $rows=$store.Load()
            $withdrawn=$rows|Where-Object MessageId -ceq $moved.id|Select-Object -First 1
            $withdrawn.ContextBlocked=$true
            $store.Save($rows)
            Open-Window
        }else{Restore}
        $line=switch($scenario){
            'reverse-order' {'刚才换毛毡的那件，其实我说的是玄关的抽屉，不是台灯。'}
            'unknown-target' {'刚才说换了毛毡的不是台灯，是厨房那张折叠桌。'}
            default {'刚才说换了毛毡的不是台灯，是玄关的抽屉。'}
        }
        $script:stage='after-correction'
        $change=Send-Turn $line
        if($scenario -in @('material','reverse-order')){
            Check-States $true
            Restore
            $script:stage='reopened'
            Check-States $true
        }else{
            Check-States $false
            Restore
            $script:stage='reopened'
            Check-States $false
        }
    }finally{$w.Close()}
}
$passed=@($checks|Where-Object passed).Count
$report=[ordered]@{binary=(Get-FileHash -LiteralPath $release).Hash;test=(Get-FileHash -LiteralPath $PSCommandPath).Hash;mode='synthetic desktop, no network, store reopened';passed=$passed;total=$checks.Count;checks=$checks.ToArray()}
if(!$ReportPath){
    $name=if($Baseline){'EverydayReassignment-Baseline.json'}else{'EverydayReassignment-Acceptance.json'}
    $ReportPath=Join-Path (Join-Path $ProjectRoot 'build') $name
}
$report|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $ReportPath -Encoding UTF8
Write-Host ("$passed/$($checks.Count) checks")
if(!$Baseline -and $passed -ne $checks.Count){throw '日常进展更正归属回放未通过'}
