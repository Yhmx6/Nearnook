# Windows PowerShell 5.1, STA. All test conversations and pictures are synthetic.
param([switch]$Live)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$null=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot -Parent) 'build/WhaleChat.PowerShell.dll'))
Add-Type -ReferencedAssemblies ([Net.Http.HttpClient].Assembly.Location) -TypeDefinition @'
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
public sealed class ChunkPipe : Stream {
    readonly byte[] head, tail;
    int phase;
    public TaskCompletionSource<bool> Gate = new TaskCompletionSource<bool>();
    public ChunkPipe(string head, string tail) { this.head=Encoding.UTF8.GetBytes(head); this.tail=Encoding.UTF8.GetBytes(tail); }
    public override async Task<int> ReadAsync(byte[] dst,int off,int len,CancellationToken token) {
        int n=phase++;
        if(n==1) await Gate.Task.ConfigureAwait(false);
        byte[] buffer=n==0?head:n==1?tail:new byte[0];
        Array.Copy(buffer,0,dst,off,buffer.Length);return buffer.Length;
    }
    protected override void Dispose(bool disposing) {if(disposing) Gate.TrySetResult(true);base.Dispose(disposing);}
    public override int Read(byte[] b,int o,int c){return ReadAsync(b,o,c,CancellationToken.None).GetAwaiter().GetResult();}
    public override bool CanRead {get{return true;}} public override bool CanSeek {get{return false;}} public override bool CanWrite {get{return false;}}
    public override long Length {get{throw new NotSupportedException();}} public override long Position {get{throw new NotSupportedException();}set{throw new NotSupportedException();}}
    public override void Flush(){} public override long Seek(long n,SeekOrigin o){throw new NotSupportedException();}
    public override void SetLength(long l){throw new NotSupportedException();} public override void Write(byte[] b,int o,int c){throw new NotSupportedException();}
}
public sealed class ThinkingFixture : HttpMessageHandler {
    public string Body, Marker="isolated-A"; public bool Cut, Empty;
    public ChunkPipe Pipe;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken token) {
        Body=await req.Content.ReadAsStringAsync().ConfigureAwait(false);
        if (!Body.Contains("\"stream\":true")) return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"choices\":[{\"message\":{\"content\":\"ordinary reply\"}}]}")};
        string head=Empty?": heartbeat\n\n":"data: {\"choices\":[{\"delta\":{\"reasoning_content\":\""+Marker+"\"}}]}\n\n";
        string tail="data: {\"choices\":[{\"delta\":{\"content\":\"visible\"}}]}\n\n";
        if (!Cut) tail+="data: {\"choices\":[{\"delta\":{\"content\":\" answer\"},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n\n";
        Pipe=new ChunkPipe(head,tail);
        return new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(Pipe)};
    }
}
'@
[Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new([Windows.Threading.Dispatcher]::CurrentDispatcher))
$dir=Join-Path ([IO.Path]::GetTempPath()) ('WhaleChat-thinking-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($dir)
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'chat.json'))
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
function Check($ok,$name){if(!$ok){throw "FAIL: $name"}; Write-Host "PASS: $name"}
function Click($win,$name){$win.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
function Pump {$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)}
function Await([scriptblock]$ready){
    $seconds=if($Live){190}else{18};$deadline=[datetime]::UtcNow.AddSeconds($seconds)
    while(!(& $ready)){if([datetime]::UtcNow -gt $deadline){throw 'Desktop test timed out.'};Pump;Start-Sleep -Milliseconds 10}
}
function OpenChat($api,$settings){
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api)
    $script:w=$chat.View;$w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false;$w.Show()
    $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
    ShowRole
}
function ShowRole {
    if(!$w.FindName('ConsolePage').IsVisible){Click $w ConsoleOpen}
    if(!$w.FindName('RolePage').IsVisible){Click $w NearToggle}
    $editor=$chat.GetType().GetField('near',$flags).GetValue($chat)
    $script:n=$editor.GetType().GetProperty('View',$flags).GetValue($editor,$null)
}
function BackToChat {if($w.FindName('ConsolePage').IsVisible){Click $w ChatNav}}
function Say($text){BackToChat;$w.FindName('Draft').Text=$text;Click $w Send}
function Idle {return $w.FindName('CancelRequest').Visibility -ne 'Visible'}
function Output {ShowRole;return $n.FindName('ThinkingOutput').Text}
function SwitchMode($on){ShowRole;$n.FindName('ThinkingSwitch').IsChecked=$on;Click $n ThinkingSwitch}
function FixtureTurn($text,$marker){
    $fixture.Pipe=$null;$fixture.Marker=$marker;Say $text
    Await {$null -ne $fixture.Pipe}
}
function Paint($name,$brush){
    $file=Join-Path $dir $name;$drawing=[Windows.Media.DrawingVisual]::new();$dc=$drawing.RenderOpen()
    $dc.DrawRectangle($brush,$null,[Windows.Rect]::new(0,0,160,160));$dc.Close()
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new(160,160,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($drawing)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $f=[IO.File]::Create($file);try{$encoder.Save($f)}finally{$f.Dispose()};return $file
}
try{
    $fixture=[ThinkingFixture]::new();$http=[Net.Http.HttpClient]::new($fixture);$api=[WhaleChat.ChatApi]::new($http)
    $settings=([WhaleChat.ModelSettings]::new()).Change([WhaleChat.ModelSettings]::OfficialBase,[WhaleChat.ModelSettings]::Flash,'fixture-only',$true)
    OpenChat $api $settings
    Check (!$n.FindName('ThinkingSwitch').IsChecked) 'ordinary mode remains the default'
    SwitchMode $true
    Check ([WhaleChat.ModelSettings]::Load($store.ModelSettingsPath).ThinkingEnabled) 'switch persisted'
    FixtureTurn '我们随便聊聊吧' 'isolated-A'
    Await {(Output) -eq 'isolated-A'}
    Check (!(Idle) -and $store.Load().Count -eq 0) 'first thought visible before final reply and before conversation commit'
    BackToChat;ShowRole
    Check ((Output) -eq 'isolated-A') 'reopening configuration restores the current stream'
    $fixture.Pipe.Gate.TrySetResult($true) | Out-Null;Await {Idle}
    Check ($store.Load()[-1].Text -eq 'visible answer' -and !([IO.File]::ReadAllText((Join-Path $dir 'chat.json')).Contains('isolated-A'))) 'only final content written to conversation'
    FixtureTurn '再问你一句' 'isolated-B';Await {(Output) -eq 'isolated-B'}
    Check (!$fixture.Body.Contains('isolated-A')) 'subsequent request excludes prior reasoning'
    BackToChat;Click $w CancelRequest;Await {Idle}
    Check ($w.FindName('Draft').Text -eq '再问你一句' -and $store.Load().Count -eq 2) 'cancel keeps draft and commits no partial reply'
    $fixture.Cut=$true;FixtureTurn '再问你一句' 'isolated-C';Await {(Output) -eq 'isolated-C'}
    $fixture.Pipe.Gate.TrySetResult($true)|Out-Null;Await {Idle}
    Check ($store.Load().Count -eq 2 -and $w.FindName('Issue').Text.Contains('中断')) 'truncated stream is rejected'
    $fixture.Cut=$false;$fixture.Empty=$true;FixtureTurn '再问你一句' 'none'
    $fixture.Pipe.Gate.TrySetResult($true)|Out-Null;Await {Idle}
    Check ((Output).Length -eq 0 -and $n.FindName('ThinkingStatus').Text.Contains('未返回') -and $store.Load().Count -eq 4) 'successful retry with no reasoning has explicit empty state'
    SwitchMode $false;Say '换回普通聊聊';Await {Idle}
    Check ($store.Load()[-1].Text -eq 'ordinary reply' -and ($fixture.Body|ConvertFrom-Json).stream -eq $false) 'switch off restores existing request path'
    $w.Close();$http.Dispose()
    if($Live){
        $liveFolder=Join-Path $dir 'live';$null=[IO.Directory]::CreateDirectory($liveFolder)
        $main=[WhaleChat.ChatStore]::new((Join-Path $env:LOCALAPPDATA 'WhaleChat\conversation.json'))
        $real=[WhaleChat.ModelSettings]::Load($main.ModelSettingsPath)
        if(!$real.Enabled -or !$real.HasKey -or $real.BaseUrl.TrimEnd('/') -notin @('https://api.deepseek.com','https://api.deepseek.com/v1')){throw 'Official Flash configuration required.'}
        $question='选一个适合雨天听的声音，用一句话告诉我。'
        foreach($mode in @($false,$true)){
            $real.ThinkingEnabled=$mode
            $store=[WhaleChat.ChatStore]::new((Join-Path $liveFolder ("text-"+$mode+".json")))
            OpenChat ([WhaleChat.ChatApi]::new()) $real
            $watch=[Diagnostics.Stopwatch]::StartNew();Say $question
            $first=$null
            while(!(Idle) -and $watch.Elapsed.TotalSeconds -lt 190){Pump;if($null -eq $first -and (Output).Length){$first=$watch.ElapsedMilliseconds};Start-Sleep -Milliseconds 12}
            Check ((Idle) -and $store.Load().Count -eq 2) "live text reply, thinking=$mode"
            if($mode){Check ((Output).Length -gt 0 -and $null -ne $first) 'real text stream supplied reasoning'}
            Write-Host "LIVE mode=$mode first_thought_ms=$first total_ms=$($watch.ElapsedMilliseconds)"
            if(!$mode){$w.Close()}
        }
        $files=[string[]]@((Paint 'a.png' ([Windows.Media.Brushes]::Orange)),(Paint 'b.png' ([Windows.Media.Brushes]::Blue)))
        $arguments=[object[]]::new(1);$arguments[0]=$files
        $chat.GetType().GetMethod('LoadPhotos',$flags).Invoke($chat,$arguments)
        Say '两张色卡各是什么颜色？你自己更喜欢哪张？如果我喜欢冷色，替我选哪张？';Await {Idle}
        $reply=$store.Load()[-1].Text
        Check ($store.Load().Count -eq 4 -and $reply.Contains('蓝') -and $reply -match '橙|橘' -and (Output).Length -gt 0) 'real two-image thinking turn recognized both colors and produced a visible reply'
        Write-Host "LIVE visible reply: $reply"
    }
}finally{
    if($w -and $w.IsVisible){$w.Close()}
    if($liveFolder -and [IO.Directory]::Exists($liveFolder)){foreach($f in [IO.Directory]::GetFiles($liveFolder)){[IO.File]::Delete($f)};[IO.Directory]::Delete($liveFolder,$false)}
    foreach($f in [IO.Directory]::GetFiles($dir)){[IO.File]::Delete($f)}
    if(![IO.Directory]::GetFileSystemEntries($dir).Length){[IO.Directory]::Delete($dir,$false)}
}
