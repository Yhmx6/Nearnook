param(
    [string]$AssemblyPath = (Join-Path (Split-Path $PSScriptRoot -Parent) 'build/WhaleChat.PowerShell.dll'),
    [string]$ReportPath
)
$ErrorActionPreference = 'Stop'
$release = (Resolve-Path -LiteralPath $AssemblyPath).Path
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('whale-everyday-bounds-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch) | Out-Null
$copy = Join-Path $scratch 'WhaleChat.dll'
Copy-Item -LiteralPath $release -Destination $copy
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $copy
$results = [Collections.Generic.List[object]]::new()
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$bridge = '桥拱擦了三回，先把速写本合上了。'
$window = '圆窗的线稿还差几笔，先把夹板收起来了。'
$lamp = '台灯底座那枚铜色螺丝还是拧不进去，工具先收了。'
$stationery = '今天路过文具店，看见一排画笔。'

function Verify([string]$name, [bool]$ok) {
    $results.Add([pscustomobject]@{ name=$name; passed=$ok })
    if (-not $ok) { Write-Host ('FAIL ' + $name) }
}
function New-Archive([string]$name, [string[]]$subjects, [switch]$ArchivedFact, [switch]$LegacyScope) {
    $dir = Join-Path $scratch $name
    [IO.Directory]::CreateDirectory($dir) | Out-Null
    $script:file = Join-Path $dir 'conversation.json'
    $stamp = [datetimeoffset]::UtcNow.AddDays(-1).ToUnixTimeMilliseconds()
    $data = @(foreach ($line in $subjects) {
        foreach ($mine in @($true, $false)) {
            $row = [ordered]@{
                MessageId=('msg_' + [guid]::NewGuid().ToString('N')); Revision=1; Scope='companion'
                Text=$(if ($mine) { $line } else { '歇一会儿吧。' }); Mine=$mine; When=('/Date(' + $stamp + ')/')
            }
            if ($LegacyScope) { foreach ($key in @('Scope','Revision','MessageId')) { $row.Remove($key) } }
            if ($ArchivedFact -and $mine) {
                $row.MemoryTier='long'; $row.MemoryName='修灯的进展'; $row.MemoryNote=$line
                $row.MemoryId='memory_' + [guid]::NewGuid().ToString('N')
            }
            $stamp++; $row
        }
    })
    [IO.File]::WriteAllText($file, (ConvertTo-Json $data -Depth 6), [Text.UTF8Encoding]::new($false))
    $script:store = [WhaleChat.ChatStore]::new($file)
}
function Open-Case([switch]$UseModel) {
    $script:api = [G3Api]::new()
    $script:chat = [WhaleChat.ChatWindow]::new($store, [WhaleChat.LocalDemo]::new(), $api, [G3Vectors]::new())
    $script:w = $chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
    $script:session = $chat.GetType().GetField('session', $flags).GetValue($chat)
    if ($UseModel) {
        # An injected local IChatApi builds the production payload without credentials or transport.
        $settings = [WhaleChat.ModelSettings]::new().Change('https://fixture.invalid','fixture',$null,$false)
        $settings.GetType().GetProperty('Enabled').GetSetMethod($true).Invoke($settings,@($true)) | Out-Null
        $chat.GetType().GetField('settings', $flags).SetValue($chat,$settings)
    }
}
function Send-Line([string]$line) {
    $before=$store.Load().Count
    Say $line $false
    $rows=$store.Load()
    if ($rows.Count -lt $before+2 -or $rows[-2].Text -cne $line) { throw ('消息没有提交：' + $line) }
    return $rows[-2]
}
function Payload([string]$line) {
    $calls = $api.Calls
    $null = Send-Line $line
    if ($api.Live -or $api.Calls -ne $calls+1) { throw '应恰好截获一次本地模拟请求。' }
    return ($api.Body | ConvertFrom-Json)
}

New-Archive 'old-companion' @($bridge)
$hash = (Get-FileHash -LiteralPath $file).Hash
$preview = $store.PreviewMigration()
Verify '旧 companion 记录只读预演保留字节和消息 ID' ((Get-FileHash -LiteralPath $file).Hash -eq $hash -and $preview[0].MessageId -eq $store.Load()[0].MessageId)
Open-Case
try {
    $u=Send-Line $stationery
    Verify '此前没有日常字段的作用域明确旧档仍能自然接回' ($u.Everyday.Action -eq 'asked' -and $u.Everyday.Sources -contains ($preview[0].MessageId+'@input'))
} finally { $w.Close() }

New-Archive 'legacy-unscoped' @($bridge) -LegacyScope
$hash = (Get-FileHash -LiteralPath $file).Hash
$null=$store.PreviewMigration()
Verify '缺少作用域与消息 ID 的旧档预演保持字节一致' ((Get-FileHash -LiteralPath $file).Hash -eq $hash)
Open-Case
try {
    $u=Send-Line $stationery
    Verify '未标注作用域的旧话不会被主动当作现实经历' (-not $u.Everyday -and $store.Load()[-1].Text -notmatch '桥拱|速写本')
} finally { $w.Close() }

foreach ($mode in @('quiet','sensitive','multiple','roleplay')) {
    if ($mode -eq 'multiple') { New-Archive $mode @($bridge,$window) } else { New-Archive $mode @($bridge) }
    Open-Case
    try {
        $text = $stationery
        if ($mode -eq 'quiet') { $quietTurn=Send-Line '先安静一会儿'; Verify '全局安静模式确实生效' ($quietTurn.QuietMode -eq $true) }
        if ($mode -eq 'sensitive') { $text='我今天路过文具店看见了画笔，但现在好难受。' }
        if ($mode -eq 'roleplay') {
            $definition=[WhaleChat.RoleplayDefinition]::new(); $definition.Name='邻居'; $definition.Identity='山里的邻居'
            $null=$session.ChangeRoleplay('start',$definition,'none','bounds-role');
        }
        $u=Send-Line $text
        $reply=$store.Load()[-1]
        Verify ($mode + ' 不主动追问现实中的画') (-not $u.Everyday -and $reply.Text -notmatch '桥拱|速写本|圆窗')
        if ($mode -eq 'roleplay') { Verify '测试确实走到浅层扮演' ($u.Scope -eq 'roleplay') }
    } finally { $w.Close() }
}

foreach ($mode in @('blocked','forgotten')) {
    New-Archive $mode @($lamp) -ArchivedFact:($mode -eq 'forgotten')
    $source=$store.Load()[0]
    Open-Case -UseModel
    try {
        $u=Send-Line '修台灯的事等我自己说，先别问了。'
        Verify ($mode + ' 暂缓准确关联旧台灯') ($u.Everyday.Action -eq 'hold' -and $u.Everyday.Sources -contains ($source.MessageId+'@input'))
        $payload=Payload '玻璃表面为什么有时会留下彩色的斑纹？'
        $system=$payload.messages[0].content
        Verify ($mode + ' 生产请求系统消息含有效暂停规则及来源标识') ($system.Contains('用户选择了亲自重提') -and $system.Contains($source.MessageId+'@') -and $system.Contains('台灯'))
        Verify ($mode + ' 系统指令只收话题片段') (-not $system.Contains($lamp))
        $response=$store.Load()[-1]
        Verify ($mode + ' 模型答复记录有效暂停来源版本') ($response.ContextSources -contains ($source.MessageId+'@'+$source.Revision))
    } finally { $w.Close() }
    if ($mode -eq 'forgotten') { $store.ReviseMemory('bounds-forget',$source.MemoryId,$source.Revision,'',$true,$false) }
    else { $rows=$store.Load(); $rows[0].ContextBlocked=$true; $store.Save($rows) }
    Open-Case -UseModel
    try {
        $payload=Payload '云层的厚度要怎么估计？'
        $system=$payload.messages[0].content
        Verify ($mode + ' 重开后模型不再接收失效来源或它的暂停指令') (-not $system.Contains($source.MessageId) -and -not $system.Contains('用户选择了亲自重提'))
        Verify ($mode + ' 撤回的原文细节不进入生产请求') (-not $api.Body.Contains('铜色螺丝'))
        $u=Send-Line '昨天台灯那颗后来弄到哪一步？'
        Verify ($mode + ' 主动重提不能召回失效来源') (-not $u.Everyday -and $store.Load()[-1].Text -notmatch '铜色螺丝')
    } finally { $w.Close() }
}

New-Archive 'long-hold' @($lamp)
$source=$store.Load()[0]
Open-Case
try { $null = Send-Line '台灯的事等我自己说，先别问了。' } finally { $w.Close() }
# Age an isolated copy of both the original message and its explicit hold. The
# chat history itself carries the relation, as it would after a cold restart.
$aged=$store.Load()
foreach ($m in $aged) { $m.When=$m.When.AddDays(-9) }
$dir=Join-Path $scratch 'long-hold-restart'
[IO.Directory]::CreateDirectory($dir) | Out-Null
$file=Join-Path $dir 'conversation.json'
$serializer=[Runtime.Serialization.Json.DataContractJsonSerializer]::new($aged.GetType())
$stream=[IO.File]::Create($file)
try { $serializer.WriteObject($stream,$aged) } finally { $stream.Dispose() }
$store=[WhaleChat.ChatStore]::new($file)
Open-Case -UseModel
try {
    $payload=Payload '雨后怎么从空气里闻到泥土的气味？'
    $system=$payload.messages[0].content
    Verify '七日近期窗口结束且重开后，明确暂停仍传入模型' ($system.Contains('用户选择了亲自重提') -and $system.Contains($source.MessageId+'@') -and $system.Contains('台灯'))
    Verify '过期近期对话没有随暂停规则整段回流' (-not $api.Body.Contains('铜色螺丝'))
} finally { $w.Close() }

$passed=@($results | Where-Object passed).Count
$summary=[ordered]@{binary=(Get-FileHash -LiteralPath $release).Hash; mode='WPF desktop, captured production payload; no live calls'; passed=$passed; total=$results.Count; checks=$results}
if ($ReportPath) { $summary | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $ReportPath -Encoding UTF8 }
Write-Host ($passed.ToString() + '/' + $results.Count + ' checks passed')
if ($passed -ne $results.Count) { throw '日常续聊边界验证未通过。' }
