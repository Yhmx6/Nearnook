param(
    [string]$ProjectRoot = (Split-Path $PSScriptRoot -Parent),
    [string]$AssemblyPath,
    [string]$ReportPath,
    [switch]$Baseline
)
$ErrorActionPreference = 'Stop'
if (-not $AssemblyPath) { $AssemblyPath = Join-Path $ProjectRoot 'build/WhaleChat.PowerShell.dll' }
$releasePath = (Resolve-Path -LiteralPath $AssemblyPath).Path
$testDir = Join-Path ([IO.Path]::GetTempPath()) ('whale-continuity-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($testDir) | Out-Null
# The helper's live mode writes a DLL into the project. Use a private copy in offline mode.
$testBinary = Join-Path $testDir 'WhaleChat.dll'
Copy-Item -LiteralPath $releasePath -Destination $testBinary
. (Join-Path $ProjectRoot 'tests/G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $testBinary
$checks = [Collections.Generic.List[object]]::new()

function Start-Case([string]$name) {
    $script:caseDir = Join-Path $testDir $name
    $script:store = [WhaleChat.ChatStore]::new((Join-Path $caseDir 'conversation.json'))
    Open-Chat
}
function Open-Chat {
    $script:chat = [WhaleChat.ChatWindow]::new($store, [WhaleChat.LocalDemo]::new(), [G3Api]::new(), [G3Vectors]::new())
    $script:w = $chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function Send-Chat([string]$line) {
    $count = $store.Load().Count
    Say $line $false
    $rows = $store.Load()
    if ($rows.Count -lt $count + 2 -or $rows[-2].Text -cne $line -or $rows[-1].Mine) {
        throw ('普通聊天入口未提交这一轮：' + $line)
    }
    return $rows[-1]
}
function Next-Day {
    $w.Close()
    # Move the test clock one local calendar day forward by dating an isolated copy of
    # the real submitted exchanges. Keep message IDs, revisions and reference fields.
    $rows = $store.Load()
    foreach ($m in $rows) {
        $m.When = $m.When.ToLocalTime().AddDays(-1).ToUniversalTime()
        if ($m.DiaryDay) { $m.DiaryDay = ([datetime]::ParseExact($m.DiaryDay, 'yyyy-MM-dd', $null)).AddDays(-1).ToString('yyyy-MM-dd') }
    }
    $script:caseDir = Join-Path $caseDir 'next'
    $script:store = [WhaleChat.ChatStore]::new((Join-Path $caseDir 'conversation.json'))
    $store.Save($rows)
    Open-Chat
}
function Verify-Reply($reply, [bool]$condition, [string]$name) {
    $checks.Add([pscustomobject]@{name=$name; passed=$condition; reply=$reply.Text})
    if (-not $condition) { Write-Host ('FAIL ' + $name + '  ' + $reply.Text) }
}
function Insert-OtherTopic {
    $null = Send-Chat '刚泡了杯热茶，手终于暖了。'
    $null = Send-Chat '今天的云看着很厚。'
}
function Get-BoundSources {
    $lastInput = $store.Load()[-2]
    return @($lastInput.Everyday.Sources | Where-Object { $_ } | ForEach-Object { ($_ -split '@')[0] })
}
function Test-Episode($name, $start, $return, $priorDetail) {
    Start-Case $name
    try {
        $null = Send-Chat $start
        $previous = $store.Load()[-2].MessageId
        Next-Day
        Insert-OtherTopic
        $answer = Send-Chat $return
        Verify-Reply $answer ($answer.Text -match $priorDetail) ($name + '：隔天换说法仍能接到昨天的细节')
        $origins = @(Get-BoundSources)
        $responseOrigins = @($answer.ContextSources | ForEach-Object { ($_ -split '@')[0] })
        Verify-Reply $answer ($origins.Count -eq 1 -and $origins -contains $previous -and $responseOrigins -contains $previous) ($name + '：本轮选择与答复都能追溯到昨天那条消息')
    } finally { $w.Close() }
}

Test-Episode '画稿' '桥拱擦了三回，先把速写本合上了。' '昨天那个弧度，我换了支软铅，好像顺了。' '桥|速写本'
Test-Episode '修理' '台灯底座那颗螺丝还是拧不进去，工具先收了。' '昨天卡住的地方，今天换了把小号起子，总算转动了。' '台灯|螺丝'
Test-Episode '做菜' '锅里的南瓜汤还是太稀，今晚先这样。' '昨天那锅，今天我多熬了十分钟，终于挂勺了。' '南瓜'

Start-Case '两个画稿'
try {
    $null = Send-Chat '石桥的桥拱我来回擦了几遍，先把这张稿收起来。'
    $bridge = $store.Load()[-2].MessageId
    $null = Send-Chat '圆窗的那道弧也老是偏，今天先搁着。'
    $windowId = $store.Load()[-2].MessageId
    Next-Day
    Insert-OtherTopic
    $ambiguous = Send-Chat '昨天画到一半的那个，今天想换个画法。'
    Verify-Reply $ambiguous ($ambiguous.Text -match '桥' -and $ambiguous.Text -match '窗' -and $ambiguous.Text -match '哪|还是|[？?]') '同一天两张未完的画，先列出两个可能对象让用户确认'
    $reply = Send-Chat '窗边那张。'
    $refs = @(Get-BoundSources)
    Verify-Reply $reply ($reply.Text -match '圆窗|窗' -and $reply.Text -notmatch '石桥|桥拱') '澄清窗后只接圆窗的经历'
    Verify-Reply $reply ($refs -contains $windowId -and $refs -notcontains $bridge) '选定后来源范围只落在圆窗上'
} finally { $w.Close() }

Start-Case '改口与暂缓'
try {
    $null = Send-Chat '台灯底座那颗螺丝还没拧紧，今天先搁着。'
    $null = Send-Chat '修台灯的事等我自己说，先别问了。'
    Next-Day
    $neutral = Send-Chat '刚从楼下回来，我们聊会儿吧。'
    Verify-Reply $neutral ($neutral.Text -notmatch '台灯|螺丝') '重开后闲聊不追问用户暂缓的台灯'
    $reply = Send-Chat '昨天那颗已经换好了，台灯现在能站稳了。'
    Verify-Reply $reply ($reply.Text -match '螺丝|底座') '用户自己接回话题时听得懂原来的零件'
    $null = Send-Chat '我刚说错了，其实还没换好，只试了一下。'
    Next-Day
    $reply = Send-Chat '那台灯，上次最后弄到哪一步？'
    Verify-Reply $reply ($reply.Text -match '还没|没换|未换|试了一下|试过') '重开后按最新改口回答维修进展'
} finally { $w.Close() }

foreach ($held in @($false, $true)) {
    $label = if ($held) { '等待自述' } else { '自然问候' }
    Start-Case $label
    try {
        $null = Send-Chat '桥边那张速写还差一道拱线，我画了几次总不顺，今天先收笔了。'
        if ($held) { $null = Send-Chat '画的事等我自己说，先别问了。' }
        Next-Day
        $offTopic = Send-Chat '今天楼下的面摊开门了。'
        Verify-Reply $offTopic ($offTopic.Text -notmatch '速写|拱线|桥' -and $offTopic.Everyday.Action -ne 'asked') ($label + '：不相关闲聊保持本轮话题')
        $first = Send-Chat '今天路过文具店，看见一排画笔。'
        $asked = $first.Everyday.Action -eq 'asked' -or $store.Load()[-2].Everyday.Action -eq 'asked'
        if ($held) {
            Verify-Reply $first (-not $asked -and $first.Text -notmatch '速写|拱线|桥') '要求等我自己说后，即使有相关机会也不追问'
            Next-Day
            $another = Send-Chat '刚又逛到了卖铅笔的架子。'
            Verify-Reply $another ($another.Text -notmatch '速写|拱线|桥' -and $store.Load()[-2].Everyday.Action -ne 'asked') '话题暂停在又一次跨天重开后仍生效'
            $returned = Send-Chat '之前那张的弧度，我后来又试了一下。'
            Verify-Reply $returned ($returned.Text -match '桥|速写|拱线') '同一暂停只限制主动追问，用户先提时仍接得住'
        } else {
            Verify-Reply $first ($asked -and $first.Text -match '速写|拱线|桥' -and $first.Text -match '[？?]|吗|怎么样') '开放话题在隔天自然相关时轻问一句并留下回执'
            $committed = $store.Load()
            $file = Join-Path $caseDir 'conversation.json'
            $savedHash = (Get-FileHash -LiteralPath $file).Hash
            $store.SaveExchange($committed, $committed[-2].MessageId)
            Verify-Reply $first ((Get-FileHash -LiteralPath $file).Hash -ceq $savedHash) '同一主动问候重复提交，归档字节和回执均保持一致'
            Next-Day
            $again = Send-Chat '刚又逛到了卖铅笔的架子。'
            $repeated = $again.Everyday.Action -eq 'asked' -or $store.Load()[-2].Everyday.Action -eq 'asked'
            Verify-Reply $again (-not $repeated -and $again.Text -notmatch '速写|拱线|桥') '同一件事问过以后，隔天重开再聊到也不会重复追问'
        }
    } finally { $w.Close() }
}

foreach ($scenario in @(
    @('转述', '朋友说他台灯底座的螺丝还是拧不进去，今天先搁着。'),
    @('假设', '假如我在修台灯，底座的螺丝拧不进去就先搁着。')
)) {
    Start-Case $scenario[0]
    try {
        $null = Send-Chat $scenario[1]
        Next-Day
        $question = Send-Chat '昨天卡住的地方，今天我换了把小号起子。'
        Verify-Reply $question (@(Get-BoundSources).Count -eq 0 -and $question.Text -notmatch '台灯|底座|螺丝') ($scenario[0] + '不成为用户自己的真实经历')
    } finally { $w.Close() }
}

Start-Case '同句开始并暂缓'
try {
    $null = Send-Chat '桥拱还没画完，等我自己说，先别问。'
    $original = $store.Load()[-2].MessageId
    Next-Day
    $occasion = Send-Chat '今天路过文具店，看见一排画笔。'
    Verify-Reply $occasion ($occasion.Text -notmatch '桥|拱线' -and $store.Load()[-2].Everyday.Action -ne 'asked') '同一句里报告未完画稿并要求等待，跨天有机会也不问'
    $return = Send-Chat '昨天那个弧度，我换了支软铅，好像顺了。'
    Verify-Reply $return ($return.Text -match '桥拱' -and @(Get-BoundSources) -contains $original) '同句暂缓后由用户先接回时，仍选中原来那张画'
} finally { $w.Close() }

$passed = @($checks | Where-Object passed).Count
$report = [ordered]@{
    binary=(Get-FileHash -LiteralPath $releasePath).Hash; mode='desktop-local'; calendar='isolated simulated days'
    passed=$passed; total=$checks.Count; checks=$checks
}
if ($ReportPath) { $report | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 -LiteralPath $ReportPath }
Write-Host ("$passed/" + $checks.Count + ' checks passed')
if (-not $Baseline -and $passed -ne $checks.Count) { throw '日常续聊专项未通过，详见失败项。' }
