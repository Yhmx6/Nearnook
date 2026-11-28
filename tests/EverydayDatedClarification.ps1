param([string]$AssemblyPath,[string]$ReportPath,[switch]$First)
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
if(!$AssemblyPath){$AssemblyPath=Join-Path $project 'build/WhaleChat.PowerShell.dll'}
if(!$ReportPath){
    $name=if($First){'First'}else{'Replay'}
    $ReportPath=Join-Path $project "build/EverydayDatedClarification-$name.json"
}
if($First -and (Test-Path -LiteralPath $ReportPath)){throw "首次报告已经冻结：$ReportPath"}
$release=(Resolve-Path -LiteralPath $AssemblyPath).Path
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('whale-dated-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$copy=Join-Path $scratch 'WhaleChat.dll'
Copy-Item -LiteralPath $release -Destination $copy
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $copy
$checks=[Collections.Generic.List[object]]::new()
function Open-Chat {
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function New-Chat($case) {
    $script:store=[WhaleChat.ChatStore]::new((Join-Path (Join-Path $scratch $case) 'conversation.json'))
    Open-Chat
}
function Next-Day {
    $w.Close()
    $history=$store.Load()
    foreach($m in $history){
        $m.When=$m.When.ToLocalTime().AddDays(-1).ToUniversalTime()
        if($m.DiaryDay){$m.DiaryDay=[datetime]::ParseExact($m.DiaryDay,'yyyy-MM-dd',$null).AddDays(-1).ToString('yyyy-MM-dd')}
    }
    $script:store=[WhaleChat.ChatStore]::new((Join-Path (Join-Path $scratch ([guid]::NewGuid().ToString('N'))) 'conversation.json'))
    $store.Save($history)
    Open-Chat
}
function Speak($text) {
    $count=$store.Load().Count
    Say $text $false
    $history=$store.Load()
    if($history.Count -lt $count+2 -or $history[-2].Text -cne $text -or $history[-1].Mine){throw "聊天未保存：$text"}
    return [pscustomobject]@{input=$history[-2];reply=$history[-1]}
}
function Bound($turn,$id) {
    $refs=@($turn.input.Everyday.Sources|Where-Object {$_})
    return $refs.Count -eq 1 -and $refs[0] -ceq ($id+'@input')
}
function Verify($label,$ok,$turn) {
    $checks.Add([ordered]@{label=$label;passed=[bool]$ok;action=$turn.input.Everyday.Action;reply=$turn.reply.Text})
    if(!$ok){Write-Host ('FAIL '+$label+' '+$turn.reply.Text)}
}

New-Chat '日期'
try{
    $start=Speak '桥拱的底稿擦了三回，先合上本子。'
    Next-Day
    $yesterday=Speak '桥拱那张，我先换了支软铅，只画到第二跨。'
    Next-Day
    $today=Speak '桥拱那张，今天总算改到第三跨，红线也补好了。'
    $r=Speak '昨天那张桥拱画到哪一步？'
    Verify '问昨天只返回第二跨' ((Bound $r $start.input.MessageId) -and $r.reply.Text -match '第二跨' -and $r.reply.Text -notmatch '第三跨|红线') $r
    $ids=@($r.reply.ContextSources|ForEach-Object {($_ -split '@')[0]})
    Verify '昨天的回复只引用当时的进度' ($ids -contains $yesterday.input.MessageId -and $ids -notcontains $today.input.MessageId) $r
    $r=Speak '桥拱那张，今天画到哪一步？'
    Verify '问今天返回第三跨' ((Bound $r $start.input.MessageId) -and $r.reply.Text -match '第三跨') $r
    $r=Speak '昨天那张桥拱，今天画到哪一步？'
    Verify '昨天指定对象、今天指定状态' ((Bound $r $start.input.MessageId) -and $r.reply.Text -match '第三跨') $r
}finally{$w.Close()}

foreach($dismiss in @($false,$true)){
    $label=if($dismiss){'否认'}else{'打岔'}
    New-Chat $label
    try{
        $bridge=Speak '石桥的桥拱我来回擦了几遍，先把这张稿收起来。'
        $window=Speak '圆窗的那道弧也老是偏，今天先搁着。'
        Next-Day
        $question=Speak '昨天画到一半那个，我试着改用红铅。'
        $refs=@($question.input.Everyday.Sources)
        Verify ($label+'前准确列出两个可能对象') ($question.input.Everyday.Action -eq 'clarify-update' -and $refs.Count -eq 2 -and $refs -contains ($bridge.input.MessageId+'@input') -and $refs -contains ($window.input.MessageId+'@input')) $question
        if($dismiss){$null=Speak '都不是。'}
        $null=Speak '等一下，我去开门。'
        $r=Speak '嗯。'
        Verify ($label+'之后的嗯不提交红铅进展') (!$r.input.Everyday -or $r.input.Everyday.Action -notin 'update','finish','correct') $r
        $r=Speak '回来了，是窗边那张。'
        if($dismiss){
            Verify '已经否认的旧问题不会复活' ($r.input.Everyday.QuestionId -ne $question.input.MessageId -and $r.reply.Text -notmatch '红铅') $r
        }else{
            Verify '明确回来回答时只绑定圆窗与原始问题' ((Bound $r $window.input.MessageId) -and $r.input.Everyday.QuestionId -eq $question.input.MessageId -and $r.reply.Text -match '红铅' -and $r.reply.Text -notmatch '石桥|桥拱') $r
        }
        $w.Close();Open-Chat
        $r=Speak '圆窗那张，上次弄到哪一步？'
        $ok=(Bound $r $window.input.MessageId) -and (($r.reply.Text -match '红铅') -ne $dismiss)
        Verify ($label+'后重开读取正确进度') $ok $r
    }finally{$w.Close()}
}

New-Chat '两盏台灯'
try{
    $office=Speak '书房的台灯底座还没拧紧，螺丝总打滑，先收工。'
    $hall=Speak '我又试了走廊的台灯，开关还是没装好，先收工。'
    Verify '第一人称开头的另一盏台灯单独成事' (!(Bound $hall $office.input.MessageId)) $hall
    Next-Day
    $r=Speak '走廊那盏台灯，上次弄到哪一步？'
    Verify '走廊那盏记得开关，来源只指走廊' ((Bound $r $hall.input.MessageId) -and $r.reply.Text -match '开关' -and $r.reply.Text -notmatch '螺丝总打滑') $r
    $r=Speak '书房那盏台灯，上次弄到哪一步？'
    Verify '书房那盏记得底座，来源只指书房' ((Bound $r $office.input.MessageId) -and $r.reply.Text -match '底座|螺丝' -and $r.reply.Text -notmatch '开关') $r
}finally{$w.Close()}
$passed=@($checks|Where-Object passed).Count
$json=[ordered]@{binary=(Get-FileHash -LiteralPath $copy).Hash;mode='isolated WPF, local reply, simulated local dates';passed=$passed;total=$checks.Count;checks=$checks.ToArray()}|ConvertTo-Json -Depth 5
if($First){
    $outputFile=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportPath)
    $stream=[IO.File]::Open($outputFile,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write,[IO.FileShare]::None)
    try{
        $writer=[IO.StreamWriter]::new($stream,[Text.UTF8Encoding]::new($true))
        try{$writer.WriteLine($json)}finally{$writer.Dispose()}
    }finally{$stream.Dispose()}
}else{$json|Set-Content -LiteralPath $ReportPath -Encoding UTF8}
Write-Host "$passed/$($checks.Count) dated clarification checks passed"
if(!$First -and $passed -ne $checks.Count){throw '有桌面日期或澄清回放未通过。'}
