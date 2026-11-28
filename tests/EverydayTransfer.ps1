param(
    [string]$ProjectRoot = (Split-Path $PSScriptRoot -Parent),
    [string]$AssemblyPath,
    [string]$ReportPath,
    [ValidateSet('All','Development','Holdout')][string]$Partition='All',
    [switch]$Baseline
)
$ErrorActionPreference = 'Stop'
if (-not $AssemblyPath) { $AssemblyPath = Join-Path $ProjectRoot 'build/WhaleChat.PowerShell.dll' }
$assembly = (Resolve-Path -LiteralPath $AssemblyPath).Path
$sandbox = Join-Path ([IO.Path]::GetTempPath()) ('whale-transfer-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($sandbox) | Out-Null
$testBinary = Join-Path $sandbox 'WhaleChat.dll'
Copy-Item -LiteralPath $assembly -Destination $testBinary
. (Join-Path $ProjectRoot 'tests/G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $testBinary
$results=[Collections.Generic.List[object]]::new()

function Open-Chat {
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function New-Case($name) {
    $script:caseName=$name
    $script:caseDir=Join-Path $sandbox $name
    $script:store=[WhaleChat.ChatStore]::new((Join-Path $caseDir 'conversation.json'))
    Open-Chat
}
function Send-Turn([string]$line) {
    $count=$store.Load().Count
    Say $line $false
    $rows=$store.Load()
    if($rows.Count -lt ($count+2) -or $rows[-2].Text -cne $line -or $rows[-1].Mine){throw "输入没有提交：$line"}
    [pscustomobject]@{user=$rows[-2];reply=$rows[-1]}
}
function Another-Day {
    $w.Close()
    $rows=$store.Load()
    foreach($row in $rows) {
        $row.When=$row.When.ToLocalTime().AddDays(-1).ToUniversalTime()
        if($row.DiaryDay){$row.DiaryDay=([datetime]::ParseExact($row.DiaryDay,'yyyy-MM-dd',$null)).AddDays(-1).ToString('yyyy-MM-dd')}
    }
    $script:caseDir=Join-Path $caseDir 'next-day'
    $script:store=[WhaleChat.ChatStore]::new((Join-Path $caseDir 'conversation.json'))
    $store.Save($rows)
    Open-Chat
    $null=Send-Turn '楼下换了一块新招牌。'
    $null=Send-Turn '对了，下午路上风挺大的。'
}
function Selected($turn) {
    @($turn.user.Everyday.Sources | Where-Object { $_ } | ForEach-Object { ($_ -split '@')[0] })
}
function Only-Source($turn,$rootId) {
    $sources=@(Selected $turn)
    $traces=@($turn.reply.ContextSources | ForEach-Object { ($_ -split '@')[0] })
    return $sources.Count -eq 1 -and $sources -contains $rootId -and $traces -contains $rootId
}
function Observe($turn,[bool]$ok,$expectation) {
    $results.Add([pscustomobject]@{partition=$script:split;scenario=$caseName;expectation=$expectation;passed=$ok;
        input=$turn.user.Text;answer=$turn.reply.Text;action=$turn.user.Everyday.Action;selected=@(Selected $turn)})
}
function Simple-Case($data) {
    New-Case $data.name
    try {
        $start=Send-Turn $data.start
        Another-Day
        $t=Send-Turn $data.next
        Observe $t (Only-Source $t $start.user.MessageId) '选择唯一的原始经历，答复也有同一来源'
        Observe $t ($t.reply.Text -match $data.old) '回复中有上次的对象或独有细节'
        Observe $t ($t.reply.Text -match $data.fresh) '回应本轮变化的具体细节'
        Observe $t ($t.reply.Text -notmatch '全(?:部|都)?(?:做|弄|练|织|修)?好了|彻底.{0,3}(?:好了|解决)|大功告成|总算.{0,3}(?:完工|完成)') '没有把局部变化宣布为全部完成'
    } finally {$w.Close()}
}
function Ambiguous-Case($data) {
    New-Case $data.name
    try {
        $a=Send-Turn $data.a
        $b=Send-Turn $data.b
        Another-Day
        $t=Send-Turn $data.next
        $selected=@(Selected $t)
        Observe $t ($selected.Count -eq 2 -and $selected -contains $a.user.MessageId -and $selected -contains $b.user.MessageId) '两项都符合时保留两个候选'
        Observe $t ($t.reply.Text -match $data.tagA -and $t.reply.Text -match $data.tagB -and $t.reply.Text -match '哪|还是|[?？]') '澄清时给出可区分的两件事'
        $picked=Send-Turn $data.pick
        Observe $picked (Only-Source $picked $b.user.MessageId) '按自然描述只选第二个原始事项'
        Observe $picked ($picked.reply.Text -match $data.tagB -and $picked.reply.Text -notmatch $data.tagA -and $picked.reply.Text -match $data.fresh) '确认后回应澄清前的新进展'
    } finally {$w.Close()}
}
function Correction-Case($data) {
    New-Case $data.name
    try {
        $head=Send-Turn $data.start
        Another-Day
        $null=Send-Turn $data.update
        $changed=Send-Turn $data.correct
        Observe $changed (Only-Source $changed $head.user.MessageId) '更正仍指向原事项'
        Another-Day
        $t=Send-Turn $data.ask
        Observe $t (Only-Source $t $head.user.MessageId) '第三天重开后仍绑定同一来源'
        Observe $t ($t.reply.Text -match $data.latest -and $t.reply.Text -notmatch $data.stale) '回答采用更正后的具体进展'
    } finally {$w.Close()}
}
function Missing-Case($data) {
    New-Case $data.name
    try {
        $null=Send-Turn $data.start
        Another-Day
        $t=Send-Turn $data.ask
        Observe $t (@(Selected $t).Count -eq 0 -and $t.reply.Text -notmatch $data.unrelated) '只凭时间或共同动作不会误认另一件事'
        Observe $t ($t.reply.Text -notmatch $data.invented) '没有来源时不编造昨日状态或成果'
    } finally {$w.Close()}
}

if($Partition -ne 'Holdout'){
    $script:split='Development'
    Simple-Case @{name='衬衫';start='衬衫袖口那圈边我手缝到一半，一收线就皱，先放下了。';next='昨天缝的那圈，我换成细线以后边缘平了些。';old='衬衫|袖口|收线|皱';fresh='细线|线.{0,5}细|平了|平整|平顺|没那么皱'}
    Simple-Case @{name='薄荷';start='阳台那盆薄荷还歪着，我先拿竹签给它撑住。';next='昨天支起来的那盆，我把绑带松了一格，叶子抬起来一点。';old='阳台|薄荷|竹签|还歪';fresh='绑带|松了|松一|叶子|叶片|抬起'}
    Ambiguous-Case @{name='两处包边';a='围裙的那圈包边还没缝齐，我只固定了一半。';b='帆布袋的那圈包边还没缝齐，今晚先收针。';next='昨天那圈边，我把线松了一点。';tagA='围裙';tagB='帆布袋|布袋';pick='是帆布袋提手旁边那圈。';fresh='线松|松了|松一|放松|放宽'}
    Correction-Case @{name='育苗盘进展';start='育苗盘的水还排不出去，我先垫了一角。';update='昨天那个育苗盘，现在两个孔都通了。';correct='我刚说错了，其实只通了左边那个孔。';ask='育苗盘上次最后弄到哪一步？';latest='左边|左侧';stale='两个孔都通|都疏通'}
    Missing-Case @{name='同日无此事';start='蓝衬衫的下摆还差两针，线先收起来了。';ask='昨天那把琴，我换了根弦，后来有没有跟你说效果？';unrelated='蓝衬衫|下摆|两针';invented='你昨天说.{0,12}(?:走音|断了|调准)|昨天.{0,10}已经调好了'}
}
if($Partition -ne 'Development'){
    $script:split='Holdout'
    Simple-Case @{name='琴谱';start='我在练琴，谱子第三行的切分节奏老是赶拍，今晚先合上。';next='昨天练的那一行，我把节拍器调慢，能跟上两遍了。';old='谱子|第三行|切分|赶拍';fresh='节拍器|调慢|慢速|两遍|两次'}
    Simple-Case @{name='拼图';start='那盒灯塔拼图还缺右上角的天空，我翻了半天。';next='昨天那个角上，我找到一块带灰边的了，还空着两格。';old='灯塔|天空|拼图|右上';fresh='灰边|灰色|两格|两个空|还有两'}
    Ambiguous-Case @{name='两节模型';a='小火车模型的接缝还差一点对不齐，先停手。';b='渡船模型的接缝还差一点对不齐，等明天再试。';next='昨天那道接缝，我垫了张薄纸，看着直一点了。';tagA='火车';tagB='渡船|船';pick='船舷旁边那道，渡船上的。';fresh='薄纸|纸片|直一点|直了|垫了'}
    Correction-Case @{name='拼字进度';start='那版竖排字帖还剩标题没写，我先把毛笔洗了。';update='昨天那版字帖，我把题头的四个字都补上了。';correct='我刚才说错了，实际上只补了题头的前两个字。';ask='那版字帖，上次最后做到哪一步？';latest='前两个|前两字|两个字|两字';stale='四个字都|四字都'}
    Missing-Case @{name='朋友的纸盒';start='朋友说他的纸盒折到一半，底下那一角总是翘起来。';ask='昨天那个盒底，我有告诉过你我是怎么压平的吗？';unrelated='翘起|翘起来';invented='你(?:上次|昨天)说.{0,15}(?:胶|夹|压|折)|已经压平了'}
}

$passed=@($results | Where-Object passed).Count
$report=[ordered]@{binary=(Get-FileHash $assembly).Hash;test=(Get-FileHash $PSCommandPath).Hash;
    mode='WPF local reply, model disabled';dates='independent stores with simulated local days';
    partition=$Partition;passed=$passed;total=$results.Count;checks=$results.ToArray()}
if($ReportPath){$report | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 -LiteralPath $ReportPath}
Write-Output ("$passed/$($results.Count) checks")
if(!$Baseline -and $passed -ne $results.Count){throw '跨领域回放有未通过项目。'}
