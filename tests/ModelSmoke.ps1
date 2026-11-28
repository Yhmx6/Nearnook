# Run with Windows PowerShell 5.1 and -STA after Build.cmd.
param([string]$DataRoot = [IO.Path]::GetTempPath(),[switch]$FixtureKeys)
$ErrorActionPreference = 'Stop'
$testBinary = if ($FixtureKeys) { 'build\WhaleChat.Fixture.dll' } else { 'build/WhaleChat.PowerShell.dll' }
if ($FixtureKeys) { Write-Host 'Testing with synthetic, process-local tokens. User-profile DPAPI is tested separately.' }
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$exe = Join-Path (Split-Path $PSScriptRoot -Parent) $testBinary
$null = [Reflection.Assembly]::LoadFrom($exe)
Add-Type -ReferencedAssemblies ([Net.Http.HttpClient].Assembly.Location) -TypeDefinition @'
using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
public sealed class ModelFixture : HttpMessageHandler {
    public int Count, Status = 200;
    public bool Wait, Offline, IgnoreCancel;
    public TaskCompletionSource<bool> Late = new TaskCompletionSource<bool>();
    public string Body, Url, Token;
    public string Output = "{\"choices\":[{\"message\":{\"content\":\"fixture answer\",\"reasoning_content\":\"private trace\"}}]}";
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation) {
        Count++;
        Url = request.RequestUri.AbsoluteUri;
        Token = request.Headers.Authorization.ToString();
        Body = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (IgnoreCancel) await Late.Task.ConfigureAwait(false);
        if (Wait) await Task.Delay(Timeout.Infinite, cancellation).ConfigureAwait(false);
        if (Offline) throw new HttpRequestException("fixture network");
        return new HttpResponseMessage((HttpStatusCode)Status) { Content = new StringContent(Output) };
    }
}
'@
$fixture = [ModelFixture]::new()
$http = [Net.Http.HttpClient]::new($fixture)
$api = [WhaleChat.ChatApi]::new($http)
$folder = Join-Path $DataRoot ([guid]::NewGuid().ToString('N'))
$file = Join-Path $folder 'conversation.json'
$store = [WhaleChat.ChatStore]::new($file)
$local = [WhaleChat.LocalDemo]::new()
$fixtureKey = 'only-a-local-test-fixture'
function Window {
    $script:controller = [WhaleChat.ChatWindow]::new($store,$local,$api)
    $w = $controller.View
    $w.WindowStartupLocation='Manual'; $w.Top=-15000; $w.Left=-15000
    $w.ShowActivated=$false; $w.ShowInTaskbar=$false; $w.Show()
    return $w
}
function Ctrl($name) { return $w.FindName($name) }
function Click($name) { (Ctrl $name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent)) }
function Say($text) {
    (Ctrl 'Draft').Text=$text; Click 'Send'
    if (!$fixture.Wait) { WaitFor { !(Ctrl CancelRequest).IsVisible } }
}
function Check($ok,$name) { if (!$ok) { throw "FAILED: $name" }; Write-Host "PASS: $name" }
function DeskAdd($name,$value,$kind=1) {
    Click ConsoleOpen; Click MemoryToggle
    (Ctrl NewKind).SelectedIndex=$kind; (Ctrl NewName).Text=$name; (Ctrl NewValue).Text=$value
    Click NewRecord; Click ChatNav
}
function DeskPick($name,$value=$null) {
    Click ConsoleOpen; Click MemoryToggle
    $picker=Ctrl RecordPicker
    $entry=@($picker.Items|Where-Object { $parts=$_.ToString() -split ' · ',3; $parts[1] -eq $name -and (!$value -or $parts[2] -in @($value,('不喜欢'+$value))) })[0]
    if(!$entry){throw "Record missing: $name $value"}
    $picker.SelectedItem=$entry
}
function DeskForget($name,$value=$null) {
    DeskPick $name $value
    Click RecordForget; Click RecordForget; Click ChatNav
}
function DeskCorrect($name,$value) {
    DeskPick $name
    (Ctrl RecordValue).Text=$value; Click RecordSave; Click ChatNav
}
function Quiet($value) {
    Click ConsoleOpen; Click BehaviorToggle; (Ctrl QuietBox).IsChecked=$value; Click QuietBox; Click ChatNav
}
function Drain { $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle) }
function WaitFor([scriptblock]$ready) {
    $deadline=[DateTime]::UtcNow.AddSeconds(5)
    while (!(& $ready)) {
        if ([DateTime]::UtcNow -gt $deadline) { throw 'UI response timed out' }
        Drain; Start-Sleep -Milliseconds 10
    }
}
[Threading.SynchronizationContext]::SetSynchronizationContext(
    [Windows.Threading.DispatcherSynchronizationContext]::new([Windows.Threading.Dispatcher]::CurrentDispatcher))
$w=Window
try {
    Say '我喜欢喝乌龙'
    $seed=$store.Load(); $seed[0].When=[datetime]::UtcNow.AddDays(-35); $seed[1].When=$seed[0].When
    $store.Save($seed); $w.Close(); $w=Window
    foreach($i in 1..18) { DeskAdd "收藏编号$i" "条目$i" }
    Say '回忆：帮我挑个喝的'
    Check ($store.Load()[-1].Text.Contains('我喜欢喝乌龙') -and $store.Load()[-1].Text.Contains($seed[0].When.ToLocalTime().ToString('yyyy-MM-dd'))) 'topic recall returns the older source and date after newer preferences'
    Click ConsoleOpen; Click 'ApiToggle'
    Check ((Ctrl ApiUrl).Text -eq 'https://api.deepseek.com' -and (Ctrl ApiModel).Text -eq 'deepseek-flash') 'official defaults'
    Click 'ApiApply'
    Check ((Ctrl ApiPanel).IsVisible -and (Ctrl ApiIssue).Text.Length -gt 0) 'empty key blocks enabling'
    (Ctrl ApiKey).Password=$fixtureKey
    Click 'ApiTest'; WaitFor { (Ctrl ApiTest).IsEnabled }
    if (!$fixture.Body) { throw ('Model test request did not reach the HTTP fixture: '+(Ctrl ApiIssue).Text) }
    $testBody=$fixture.Body | ConvertFrom-Json
    Check ($testBody.messages.Count -eq 2 -and !$fixture.Body.Contains('乌龙') -and (Ctrl ApiIssue).Text.Contains('已收到') -and !(Test-Path $store.ModelSettingsPath)) 'isolated test sends only synthetic message and does not save settings'
    Click 'ApiApply'
    $encrypted=[IO.File]::ReadAllText($store.ModelSettingsPath)
    Check (!$encrypted.Contains($fixtureKey) -and (Ctrl ModelStatus).Text.Contains('deepseek-flash')) 'saved settings omit the plaintext token and enable the model'
    Click ConsoleOpen; Click 'NearToggle'
    $editor=$controller.GetType().GetField('near','Instance,NonPublic').GetValue($controller)
    $near=$editor.GetType().GetProperty('View',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($editor,$null)
    $near.FindName('Identity').Text='潮声记录员'
    $near.FindName('SaveCard').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Click ChatNav
    $w.Close(); $w=Window
    Say '晚饭想喝点什么'; Drain
    $body=$fixture.Body | ConvertFrom-Json
    Check ($fixture.Url -ceq 'https://api.deepseek.com/chat/completions' -and $fixture.Token -ceq "Bearer $fixtureKey" -and $body.model -ceq 'deepseek-flash' -and $body.thinking.type -ceq 'disabled' -and $body.stream -eq $false) 'reopened settings reach official wire format with bearer auth'
    Check ($body.messages[0].content.Contains('潮声记录员') -and $body.messages[0].content.Contains('心情指数 6/10')) 'persisted persona and current state reach actual model payload'
    Check ($body.messages[0].role -eq 'system' -and $fixture.Body.Contains('乌龙') -and $body.messages[-1].content -eq '晚饭想喝点什么' -and $store.Load()[-1].Text -ceq 'fixture answer') 'persona, active preference, latest question, visible response only'
    Check (!$body.messages[-2].content.Contains('收藏编号')) 'wire preference snapshot excludes unrelated newer entries'
    foreach($i in 1..7) { Say "第 ${i} 次聊天"; Drain }
    $body=$fixture.Body | ConvertFrom-Json
    Check ($body.messages.Count -gt 12 -and ($body.messages.content -contains '第 1 次聊天') -and !$fixture.Body.Contains('本地偏好本')) 'seven-day context extends past five turns without a preference snapshot'
    $calls=$fixture.Count; Say '回忆：放首歌吧'
    Check ($fixture.Count -eq $calls -and $store.Load()[-1].Text.Contains('还没找到')) 'topic lookup returns a local miss even in online mode'
    $oldCount=$fixture.Count
    DeskForget '饮品' '乌龙'; Drain
    Check ($fixture.Count -eq $oldCount) 'explicit memory changes stay local'
    Say '还有什么可喝的'; Drain
    Check (!$fixture.Body.Contains('乌龙')) 'forgotten preference and its old transcript boundary excluded'
    DeskAdd '饮品' '美式'; Say '我喜欢喝柠檬水'; Drain
    Check ($store.Load()[-2].PreferenceKey -eq '饮品' -and !$w.FindName('Suggestion')) 'ordinary reply commits automatic preference'
    Say '我不喜欢喝柠檬水了'; Drain
    $snapshot=($fixture.Body|ConvertFrom-Json).messages[-2].content
    Check ($snapshot.Contains('不喜欢柠檬水') -and !$snapshot.Contains('"value":"柠檬水"')) 'model sees new negative stance during reversal turn'
    Say '晚上喝什么'; Drain
    Check ($fixture.Body.Contains('美式') -and $fixture.Body.Contains('不喜欢柠檬水')) 'recommendation receives other like and negative preference'
    $w.Close(); $w=Window; Say '给我点杯喝的吧'
    Check ($fixture.Body.Contains('不喜欢柠檬水') -and $fixture.Body.Contains('美式')) 'corrected preference and independent drink survive restart in payload'
    $fixture.IgnoreCancel=$true; $pendingCount=$store.Load().Count
    (Ctrl Draft).Text='如果给我点饮品呢'; Click Send
    WaitFor { (Ctrl CancelRequest).IsVisible }
    try {
        DeskForget '饮品' '柠檬水'
    } finally {$fixture.IgnoreCancel=$false; $null=$fixture.Late.TrySetResult($true)}
    WaitFor { !(Ctrl Draft).IsReadOnly }
    Check ($store.Load().Count -eq $pendingCount+1 -and (Ctrl Draft).Text -eq '如果给我点饮品呢') 'late provider reply from before a committed deletion cannot become chat history'
    $w.Close(); $w=Window; Click ConsoleOpen; Click NearToggle
    $roleEditor=$controller.GetType().GetField('near','Instance,NonPublic').GetValue($controller)
    $roleView=$roleEditor.GetType().GetProperty('View',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($roleEditor,$null)
    $portrait=($roleView.FindName('Facts').Children|ForEach-Object Text) -join ' '
    Check ($portrait.Contains('美式') -and !$portrait.Contains('柠檬水') -and ($store.Load().Text -contains '我喜欢喝柠檬水')) 'profile loses only the forgotten drink and transcript keeps source'
    Click ChatNav; Say '给我点杯喝的吧'
    Check ($fixture.Body.Contains('美式') -and !$fixture.Body.Contains('柠檬水')) 'next recommendation payload uses sibling drink only after reopening'
    Say '过一会儿再说'; Drain
    Check (!$fixture.Body.Contains('柠檬水')) 'forget also removes confirmed natural preference from model context'
    Say '以后叫我小姜'; Say '今晚有月亮吗'
    $snapshot=($fixture.Body|ConvertFrom-Json).messages[-2].content
    Check ($snapshot.Contains('小姜') -and !$snapshot.Contains('收藏编号') -and !$snapshot.Contains('饮品')) 'stable name can accompany an otherwise unrelated query'
    $before=$store.Load().Count
    foreach($code in 401,402,429,503) {
        $fixture.Status=$code; Say "错误 $code"; Drain
        Check ($store.Load().Count -eq $before -and (Ctrl Draft).Text -eq "错误 $code" -and (Ctrl Notice).IsVisible) "HTTP $code preserves draft and history"
    }
    $fixture.Status=200; $fixture.Offline=$true; Say '断网'; Drain
    Check ((Ctrl Issue).Text.Contains('网络连接失败') -and $store.Load().Count -eq $before) 'offline failure is not saved as a reply'
    $fixture.Offline=$false; $good=$fixture.Output; $fixture.Output='{"choices":[]}'
    Say '空回复'; Drain
    Check ((Ctrl Draft).Text -eq '空回复' -and $store.Load().Count -eq $before) 'empty server response is recoverable'
    $fixture.Output=$good; $fixture.Wait=$true; Say '取消我'; $calls=$fixture.Count; Click 'Send'
    Check ($fixture.Count -eq $calls -and (Ctrl Draft).IsReadOnly -and (Ctrl CancelRequest).IsVisible) 'in-flight request suppresses double send'
    Click 'CancelRequest'
    $limit=[DateTime]::UtcNow.AddSeconds(3)
    do { Drain; Start-Sleep -Milliseconds 10 } while ((Ctrl CancelRequest).IsVisible -and [DateTime]::UtcNow -lt $limit)
    Check (!(Ctrl Draft).IsReadOnly -and (Ctrl Draft).Text -eq '取消我' -and $store.Load().Count -eq $before) 'cancel restores the editor without recording a turn'
    $fixture.Wait=$false
    $lock=[IO.File]::Open($file,'Open','Read','Read')
    try { Say '只计费一次'; Drain } finally { $lock.Dispose() }
    $calls=$fixture.Count; Click 'Send'; Drain
    Check ($calls -eq $fixture.Count -and $store.Load().Count -eq $before+2) 'disk retry persists cached answer without a second model call'
    Click ConsoleOpen; Click 'ApiToggle'; (Ctrl ApiUrl).Text='https://example.invalid/v1'; Click 'ApiApply'
    Check ((Ctrl ApiPanel).IsVisible -and (Ctrl ApiIssue).Text.Contains('密钥')) 'a different service cannot inherit the previous key'
    (Ctrl ApiModel).Text='other-model'; (Ctrl ApiKey).Password='another-test-key'; Click 'ApiApply'
    Say '兼容服务'; Drain
    Check ($fixture.Url -ceq 'https://example.invalid/v1/chat/completions' -and !$fixture.Body.Contains('"thinking"')) 'compatible endpoint and model without vendor extensions'
    $calls=$fixture.Count
    Say '8天后问我旅行怎么样了'
    Check ($store.Load()[-1].Text.Contains('7 天') -and !$store.Load()[-2].FollowUpState) 'out-of-range appointment is rejected locally'
    Say '两小时后问我稿子写完了吗'
    $first=$store.Load()[-2]
    Check ($first.FollowUpState -eq 'pending' -and ($first.FollowUpDue-$first.When).TotalHours -eq 2) 'Chinese numeral and due time persist'
    Say '1分钟后问我简历改得怎么样了？'
    $items=$store.Load()
    Check ($items[-4].FollowUpState -eq 'replaced' -and $items[-2].FollowUpTopic -eq '简历改得怎么样了') 'new appointment replaces the old topic'
    Say '查看约定'
    Check ($store.Load()[-1].Text.Contains('简历') -and $fixture.Count -eq $calls) 'schedule and lookup stay local in online mode'
    Quiet $true
    $w.Close(); $items=$store.Load()
    ($items | Where-Object FollowUpState -eq 'pending').FollowUpDue=[datetime]::UtcNow.AddMinutes(-2)
    $store.Save($items); $w=Window; Drain
    Check ((Ctrl FollowStatus).Text.Contains('已暂停') -and !($store.Load() | Where-Object Proactive)) 'quiet mode survives restart with overdue appointment'
    Quiet $false
    (Ctrl Draft).Text='我正在写'
    $until=[datetime]::UtcNow.AddSeconds(2.6)
    do { Drain; Start-Sleep -Milliseconds 50 } while ([datetime]::UtcNow -lt $until)
    Check (!($store.Load() | Where-Object Proactive) -and (Ctrl Draft).Text -eq '我正在写') 'timer defers during composition of a draft'
    (Ctrl Draft).Clear()
    $lock=[IO.File]::Open($file,'Open','Read','Read')
    try {
        WaitFor { (Ctrl Issue).Text.Contains('回访暂时无法保存') }
        Check (($store.Load() | Where-Object FollowUpState -eq 'pending') -and !($store.Load() | Where-Object Proactive)) 'failed delivery does not consume appointment'
    } finally { $lock.Dispose() }
    $w.Close(); $w=Window; Drain
    $items=$store.Load()
    Check ($items[-1].Proactive -and !$items[-1].Mine -and $items[-1].Text.Contains('简历') -and ($items | Where-Object FollowUpState -eq 'delivered')) 'reopen delivers one standalone assistant follow-up'
    $w.Close(); $w=Window; Drain
    Check (@($store.Load() | Where-Object Proactive).Count -eq 1 -and $fixture.Count -eq $calls) 'delivery requires no API and does not repeat on restart'
    Say '我刚改好了'; Drain
    $lines=($fixture.Body | ConvertFrom-Json).messages
    Check (($lines | Where-Object role -eq 'assistant' | Select-Object -Last 1).content -eq $items[-1].Text -and !($lines.content -contains '恢复回访') -and $lines[-1].role -eq 'user') 'model sees appointment and standalone follow-up in order'
    Say '十分钟后问我作业怎么样'; Click ConsoleOpen; Click BehaviorToggle; Click CancelDue; Click ChatNav
    Check ((Ctrl FollowStatus).Text.Contains('暂无') -and ($store.Load() | Where-Object FollowUpState -eq 'cancelled')) 'cancellation clears pending appointment'
    Say '一天后问我旅途如何'
    $w.Close(); $items=$store.Load()
    ($items | Where-Object FollowUpState -eq 'pending').FollowUpDue=[datetime]::UtcNow.AddDays(-2)
    $store.Save($items); $w=Window; Drain
    Check (($store.Load() | Where-Object FollowUpState -eq 'expired') -and @($store.Load() | Where-Object Proactive).Count -eq 1) 'stale appointment expires without a follow-up'
    . (Join-Path $PSScriptRoot 'DialogueCases.ps1')
    . (Join-Path $PSScriptRoot 'WeekCases.ps1')
    . (Join-Path $PSScriptRoot 'VectorCases.ps1')
    Click ConsoleOpen; Click 'ApiToggle'; (Ctrl ApiEnabled).IsChecked=$false; Click 'ApiApply'; $calls=$fixture.Count; Say '晚安'
    Check ($fixture.Count -eq $calls -and (Ctrl ModelStatus).Text.Contains('本地')) 'switching back to local chat makes no network request'
} finally {
    $w.Close(); $http.Dispose()
    foreach($f in @($file,$store.ModelSettingsPath,$store.CardPath)) { if ([IO.File]::Exists($f)) { [IO.File]::Delete($f) } }
    if ([IO.Directory]::Exists($folder)) { [IO.Directory]::Delete($folder,$false) }
}
