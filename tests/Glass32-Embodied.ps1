param([switch]$NativeOnly,[string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'TestMonitor.ps1')
$root=Split-Path $PSScriptRoot -Parent
$ev=if($EvidenceDirectory){$EvidenceDirectory}else{Join-Path $root 'build/v32-embodied-presence'}
$env:TEMP=Join-Path $ev 'temp';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=$ev
$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'qwen';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
[void][IO.Directory]::CreateDirectory($env:TEMP)
Add-Type -AssemblyName PresentationFramework,UIAutomationClient,UIAutomationTypes
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.Fixture.dll'))
$archive=Join-Path $ev ('webview-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $archive 'conversation.json'))
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
foreach($pair in @(@('海边的声音是什么样的？','我听见潮水绕过礁石，留下一小片柔软的泡沫。远处的灯塔慢慢亮起来，我们可以在这里坐一会儿。'),@('再说一小句吧。','海风吹过书页，今天的故事慢慢留下。'))){$rows.Add([WhaleChat.Message]::new($true,$pair[0]));$rows.Add([WhaleChat.Message]::new($false,$pair[1]))}
$photo=[WhaleChat.Message]::new($true,'晨雾雪岭');$photo.PhotoPreviews=[string[]]@([Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $root 'design/glass/wallpapers/mountain-dawn.jpg'))));$rows.Add($photo)
$leaf=[WhaleChat.Message]::new($false,'');$leaf.ConsoleEvent=$true;$leaf.Journal=[WhaleChat.JournalPage]::new();$page=$leaf.Journal
$page.Id='page_'+$photo.MessageId;$page.SourceId=$photo.MessageId;$page.PhotoId=[WhaleChat.PhotoJournal]::PhotoId($photo.PhotoPreviews[0]);$page.Created=$page.Saved=[datetime]::UtcNow;$page.State='saved';$page.Title='晨雾雪岭';$page.Caption='雾在山谷中流动，雪线保持安静。';$page.CaptionVersion=1;$page.Reason='想留住这一刻的宁静。';$rows.Add($leaf)
$rows.Add([WhaleChat.Message]::new($true,'再听一段潮音样本。'))
$rows.Add([WhaleChat.Message]::new($false,'潮音样本：海风轻轻穿过山谷，潮水绕过湿润的礁石。我们沿着海堤走一会儿，等远处灯塔亮起，再慢慢讲述今天的故事。'))
$store.Save($rows)
Add-Type @'
using System;using System.Runtime.InteropServices;
public static class EmbodiedWindow {[DllImport("user32.dll")]public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int z,bool p);}
'@
$old=$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS;$oldDriver=$env:WHALECHAT_SPEECH_DRIVER
$l=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$l.Start();$port=$l.LocalEndpoint.Port;$l.Stop()
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1 --mute-audio"
$env:WHALECHAT_SPEECH_DRIVER='deterministic'
function Launch {
 $script:app=Start-Process (Join-Path $root 'WhaleChat.exe') -ArgumentList @('--data-dir',('"'+$archive+'"')) -WindowStyle Hidden -PassThru
 for($i=0;$i -lt 100 -and ($app.MainWindowHandle -eq [IntPtr]::Zero);$i++){$app.Refresh();Start-Sleep -Milliseconds 100}
 if(($app.MainWindowHandle -eq [IntPtr]::Zero)){throw '隔离窗口未启动'}
 Move-TestWindow $app.MainWindowHandle 1440 960
}
function StopApp {if($app -and !$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(6000)){$app.Kill();$app.WaitForExit()}}}
function Probe($phase){& node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port $phase $archive $ev;if($LASTEXITCODE){throw "Embodied failed $phase"}}
try{if(!$NativeOnly){Launch;Probe 'v32';StopApp;Launch;Probe 'v32-restart';StopApp};$env:WHALECHAT_SPEECH_DRIVER=$null;Launch;Probe 'v32-native'}finally{StopApp;$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=$old;$env:WHALECHAT_SPEECH_DRIVER=$oldDriver}
