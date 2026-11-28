# Windows PowerShell 5.1, STA. Run against the desktop executable.
param([switch]$Live)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$root = Split-Path $PSScriptRoot -Parent
$exe = if ($env:WHALECHAT_TEST_EXE) { $env:WHALECHAT_TEST_EXE } else { Join-Path $root 'build/WhaleChat.PowerShell.dll' }
$null = [Reflection.Assembly]::LoadFrom($exe)
Add-Type -ReferencedAssemblies ([Net.Http.HttpClient].Assembly.Location) -TypeDefinition @'
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
public sealed class PreferenceRequestProbe : DelegatingHandler {
    public string LastBody;
    public bool Live;
    public PreferenceRequestProbe() : base(new HttpClientHandler()) {}
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) {
        LastBody = await request.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (Live) return await base.SendAsync(request, token).ConfigureAwait(false);
        return new HttpResponseMessage(HttpStatusCode.OK) {
            Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"fixture reply\"}}]}")
        };
    }
}
'@
[Threading.SynchronizationContext]::SetSynchronizationContext(
    [Windows.Threading.DispatcherSynchronizationContext]::new([Windows.Threading.Dispatcher]::CurrentDispatcher))
$folder = Join-Path ([IO.Path]::GetTempPath()) ('WhaleChat-pref-' + [guid]::NewGuid().ToString('N'))
$file = Join-Path $folder 'conversation.json'
$store = [WhaleChat.ChatStore]::new($file)
$probe = [PreferenceRequestProbe]::new()
$http = [Net.Http.HttpClient]::new($probe)
$http.Timeout = [TimeSpan]::FromSeconds(60)
$api = [WhaleChat.ChatApi]::new($http)
$settings = [WhaleChat.ModelSettings]::new()
if ($Live) {
    $main = [WhaleChat.ChatStore]::new((Join-Path $env:LOCALAPPDATA 'WhaleChat\conversation.json'))
    $settings = [WhaleChat.ModelSettings]::Load($main.ModelSettingsPath)
    if (!$settings.Enabled -or !$settings.HasKey -or $settings.BaseUrl -ne [WhaleChat.ModelSettings]::OfficialBase) {
        throw 'Live run requires the configured official DeepSeek endpoint.'
    }
    $probe.Live = $true
} else {
    $settings = $settings.Change('https://fixture.invalid','fixture','local-test-only',$true)
}
function Open-Chat {
    $chat = [WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api)
    $view = $chat.View
    $view.WindowStartupLocation = 'Manual'
    $view.Top = -15000
    $view.Left = -15000
    $view.ShowInTaskbar = $false
    $view.ShowActivated = $false
    $view.Show()
    # Use the normal provider without copying the user's settings to the test folder.
    $chat.GetType().GetField('settings','Instance,NonPublic').SetValue($chat,$settings)
    return $view
}
function Say([string]$text) {
    $before = $store.Load().Count
    $probe.LastBody = $null
    $view.FindName('Draft').Text = $text
    $view.FindName('Send').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $deadline = [DateTime]::UtcNow.AddSeconds(70)
    do {
        $view.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
        if ([DateTime]::UtcNow -gt $deadline) { throw 'Desktop conversation timed out.' }
        Start-Sleep -Milliseconds 25
    } while ($view.FindName('CancelRequest').IsVisible)
    if ($store.Load().Count -ne $before + 2) {
        $notice = $view.FindName('Notice')
        $messages = @($notice.Children | Where-Object { $_ -is [Windows.Controls.TextBlock] } | ForEach-Object Text)
        throw ('Desktop did not save a reply. ' + ($messages -join ' '))
    }
}
function Check($condition,[string]$label) {
    if (!$condition) { throw "FAIL: $label" }
    Write-Host "PASS: $label"
}
function Check-Context {
    $messages = ($probe.LastBody | ConvertFrom-Json).messages
    $facts = @($messages | Where-Object { $_.content.StartsWith('本地偏好本（当前生效）') })
    Check ($facts.Count -eq 1) 'one active preference block in the request'
    $rows = @(($facts[0].content -split "`n",2)[1] | ConvertFrom-Json | ForEach-Object { $_ })
    $drink = @($rows | Where-Object { $_.name -eq '饮品' })
    Check ($drink.Count -eq 1 -and $drink[0].value -ceq '不喜欢乌龙茶') 'request contains the current drink aversion'
    Check (!($messages | Where-Object { $_.content.Contains('我喜欢喝乌龙茶') })) 'superseded claim excluded from request'
}
try {
    $view = Open-Chat
    Say '我喜欢喝乌龙茶'
    $entries = @([WhaleChat.PreferenceMemory]::Entries($store.Load()))
    Check ($entries.Count -eq 1 -and !$entries[0].Disliked -and $entries[0].PreferenceValue -eq '乌龙茶') 'initial positive preference persisted'
    Say '现在不爱喝了'
    $entries = @([WhaleChat.PreferenceMemory]::Entries($store.Load()))
    Write-Host ('Active after correction: ' + (($entries | ForEach-Object DisplayValue) -join ', '))
    Check ($entries.Count -eq 1 -and $entries[0].Disliked -and $entries[0].PreferenceValue -eq '乌龙茶') 'implicit correction replaces the original preference'
    Check-Context
    $view.Close()
    $history = $store.Load()
    foreach ($message in $history) { $message.When = $message.When.AddDays(-9) }
    $store.Save($history)
    $view = Open-Chat
    Say '下午喝点什么？'
    Check-Context
    $reply = $store.Load()[-1].Text
    Check (![string]::IsNullOrWhiteSpace($reply)) 'visible reply persisted after restart outside the seven-day window'
    if ($Live) { Write-Host "DEEPSEEK VISIBLE REPLY: $reply" }
    if (!$Live) {
        Say '我喜欢听爵士乐'
        Say '现在不爱喝了'
        $entries = @([WhaleChat.PreferenceMemory]::Entries($store.Load()))
        $music = @($entries | Where-Object PreferenceValue -eq '爵士乐')
        Check ($music.Count -eq 1 -and !$music[0].Disliked -and $entries.Count -eq 2) 'drink shorthand does not reverse music or create a phantom item'
    }
} finally {
    if ($view -and $view.IsVisible) { $view.Close() }
    $http.Dispose()
    if ([IO.Directory]::Exists($folder)) {
        foreach ($entry in [IO.Directory]::GetFiles($folder)) { [IO.File]::Delete($entry) }
        if (![IO.Directory]::GetFileSystemEntries($folder).Length) { [IO.Directory]::Delete($folder) }
    }
}
