# Windows PowerShell 5.1 STA. Only generated geometric shapes are used for vision tests.
param([switch]$Live)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$root=Split-Path $PSScriptRoot -Parent
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.PowerShell.dll'))
Add-Type -ReferencedAssemblies ([Net.Http.HttpClient].Assembly.Location) -TypeDefinition @'
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
public sealed class VisionProbe : HttpMessageHandler {
    public string Body;
    public TaskCompletionSource<bool> Gate = new TaskCompletionSource<bool>();
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken token) {
        Body = await r.Content.ReadAsStringAsync().ConfigureAwait(false);
        await Gate.Task.ConfigureAwait(false);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(
            "{\"choices\":[{\"message\":{\"content\":\"fixture visible answer\",\"reasoning_content\":\"fixture-internal-marker\"}}]}") };
    }
}
'@
[Threading.SynchronizationContext]::SetSynchronizationContext(
    [Windows.Threading.DispatcherSynchronizationContext]::new([Windows.Threading.Dispatcher]::CurrentDispatcher))
$dir=Join-Path ([IO.Path]::GetTempPath()) ('WhaleChat-vision-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($dir)
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
function Check($ok,$label){if (!$ok){throw "FAIL: $label"}; Write-Host "PASS: $label"}
function Click($window,$name){$window.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));$window.UpdateLayout()}
function WaitFor([scriptblock]$check){
    $until=[datetime]::UtcNow.AddSeconds(75)
    while (!(& $check)) {
        if ([datetime]::UtcNow -gt $until){throw 'Timed out waiting for desktop UI.'}
        $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
        Start-Sleep -Milliseconds 25
    }
}
function Shape([bool]$first){
    $path=Join-Path $dir ([guid]::NewGuid().ToString('N')+'.png')
    $visual=[Windows.Media.DrawingVisual]::new();$dc=$visual.RenderOpen()
    $dc.DrawRectangle([Windows.Media.Brushes]::White,$null,[Windows.Rect]::new(0,0,500,500))
    if($first){$dc.DrawGeometry([Windows.Media.Brushes]::Red,$null,[Windows.Media.Geometry]::Parse('M250,60 L440,425 L60,425 Z'))}
    else {$dc.DrawEllipse([Windows.Media.Brushes]::Blue,$null,[Windows.Point]::new(250,250),160,160)}
    $dc.Close()
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new(500,500,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual);$enc=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $out=[IO.File]::Create($path);try{$enc.Save($out)}finally{$out.Dispose()};return $path
}
function Attach([string[]]$paths){
    $arguments=[object[]]::new(1);$arguments[0]=$paths
    $chat.GetType().GetMethod('LoadPhotos',$flags).Invoke($chat,$arguments)
}
function OpenWindow($api,$settings){
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api)
    $script:w=$chat.View;$w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000
    $w.ShowInTaskbar=$false;$w.ShowActivated=$false;$w.Show()
    $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
}
try {
    $a=Shape $true;$b=Shape $false
    $rows=[Collections.Generic.List[WhaleChat.Message]]::new()
    foreach($i in 1..7){
        $m=[WhaleChat.Message]::new($true,"图谱样本 $i");$m.Branch='摄影';$m.When=[datetime]::UtcNow.AddDays($i-10)
        $rows.Add($m);$rows.Add([WhaleChat.Message]::new($false,"公开回应 $i"))
    }
    $store.Save($rows)
    $probe=[VisionProbe]::new();$http=[Net.Http.HttpClient]::new($probe)
    $settings=([WhaleChat.ModelSettings]::new()).Change([WhaleChat.ModelSettings]::OfficialBase,[WhaleChat.ModelSettings]::Flash,'fixture-only',$true)
    OpenWindow ([WhaleChat.ChatApi]::new($http)) $settings
    Click $w ConsoleOpen;Click $w ApiToggle
    $device=$w.FindName('QwenStatus').Parent
    while($device -and $device -isnot [Windows.Controls.Expander]){$device=[Windows.LogicalTreeHelper]::GetParent($device)}
    if($device){$device.IsExpanded=$true};$w.UpdateLayout()
    Check ($null -eq $w.FindName('ApiCharacterConfig') -and $w.FindName('QwenStatus').IsVisible) 'expanded device settings expose local retrieval'
    Click $w ChatNav
    Click $w CharacterName
    $n=$w.OwnedWindows[0]
    Check ($n.FindName('StatusTab').IsSelected) 'chat name opens current status'
    Click $w ConsoleOpen;Click $w NearToggle
    $near=$chat.GetType().GetField('near',$flags).GetValue($chat)
    $n=$near.GetType().GetProperty('View',$flags).GetValue($near,$null)
    Check ($w.FindName('RolePage').IsVisible -and $n.FindName('OverviewTab').IsSelected) 'character configuration opens evidence overview'
    Check ($n.FindName('SelfPortrait').Children.Count -gt 0) 'grown portrait has its own evidence'
    Click $n ExpandGraph
    $nodes=@($n.FindName('Graph').Children | Where-Object {$_ -is [Windows.Controls.Grid]} | ForEach-Object {$_.Children | Where-Object {$_ -is [Windows.Controls.Expander]}})
    $branch=@($nodes|Where-Object Tag -eq 'branch/摄影')[0]
    $evidence=($branch.Content.Children|ForEach-Object Text) -join ' '
    Check ($evidence.Contains('图谱样本 1') -and $evidence.Contains('公开回应 7') -and $branch.Content.Children.Count -eq 14) 'all seven evidence pairs available on the branch'
    Check ((@($nodes|Where-Object Tag -eq 'root')[0]).Content.Children.Count -eq 5) 'all five base persona settings visible'
    Click $n CollapseGraph;Check (!$branch.IsExpanded) 'graph collapses on request'
    Click $w ChatNav;Click $w CharacterName;$n=$w.OwnedWindows[0]
    Attach @($a,$b)
    Check ($w.FindName('Draft').Text.Length -eq 0 -and $w.FindName('Send').IsEnabled) 'two pictures can be sent with an empty draft'
    Click $w Send
    WaitFor {$null -ne $probe.Body}
    $request=$probe.Body|ConvertFrom-Json;$blocks=@($request.messages[-1].content)
    Check ($blocks.Count -eq 3 -and $blocks[1].type -eq 'image_url' -and $blocks[2].type -eq 'image_url' -and $blocks[1].image_url.url -ne $blocks[2].image_url.url) 'both selected images are distinct ordered blocks'
    Check ($blocks[1].image_url.url.StartsWith('data:image/jpeg;base64,') -and !$probe.Body.Contains($dir)) 'request contains image pixels and no local paths'
    $events=($n.FindName('Activity').Children|ForEach-Object Text) -join ' '
    Check ($events.Contains('等待识图回复') -and !$events.Contains('对话已保存')) 'configuration shows pending vision request before reply'
    $probe.Gate.SetResult($true);WaitFor {!$w.FindName('CancelRequest').IsVisible}
    $last=$store.Load()[-1].Text;$events=($n.FindName('Activity').Children|ForEach-Object Text) -join ' '
    Check ($last -eq 'fixture visible answer' -and $events.Contains('对话已保存') -and !$events.Contains('fixture-internal-marker')) 'public reply and completed activity only'
    $w.FindName('Draft').Text='聊聊窗外天气';Click $w Send;WaitFor {!$w.FindName('CancelRequest').IsVisible}
    Check (!$probe.Body.Contains('data:image/')) 'next text-only turn does not retransmit pictures'
    $n.Close();$w.Close();$http.Dispose()
    if($Live){
        $main=[WhaleChat.ChatStore]::new((Join-Path $env:LOCALAPPDATA 'WhaleChat\conversation.json'))
        $official=[WhaleChat.ModelSettings]::Load($main.ModelSettingsPath)
        if (!$official.Enabled -or !$official.HasKey -or $official.BaseUrl.TrimEnd('/') -notin @('https://api.deepseek.com','https://api.deepseek.com/v1')){throw 'Configured DeepSeek Flash required for live check.'}
        OpenWindow ([WhaleChat.ChatApi]::new()) $official
        Attach @($a);Click $w Send;WaitFor {!$w.FindName('CancelRequest').IsVisible}
        $visible=$store.Load()[-1].Text
        Write-Host "LIVE VISIBLE REPLY: $visible"
        Check ($visible -match '红' -and $visible -match '三角') 'real DeepSeek identified red triangle with zero user caption'
    }
} finally {
    if ($w -and $w.IsVisible){$w.Close()}
    foreach($f in [IO.Directory]::GetFiles($dir)){[IO.File]::Delete($f)}
    if (![IO.Directory]::GetFileSystemEntries($dir).Length){[IO.Directory]::Delete($dir)}
}
