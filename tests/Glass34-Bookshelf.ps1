param([string]$EvidenceDirectory='D:\WhaleChat\build\v34')
$ErrorActionPreference='Stop';$root=Split-Path $PSScriptRoot -Parent;$ev=$EvidenceDirectory
. (Join-Path $PSScriptRoot 'TestMonitor.ps1')
$env:TEMP=Join-Path $ev 't';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=$ev;$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'q';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
[void][IO.Directory]::CreateDirectory($env:TEMP);[void][IO.Directory]::CreateDirectory("$ev/screens")
Add-Type -AssemblyName PresentationFramework,UIAutomationClient,UIAutomationTypes
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.Fixture.dll'))
$archive=Join-Path $ev ('b'+[guid]::NewGuid().ToString('N').Substring(0,8));$store=[WhaleChat.ChatStore]::new((Join-Path $archive 'conversation.json'));$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
$source=[WhaleChat.Message]::new($true,'我们一起慢慢读这本书。');$rows.Add($source);$rows.Add([WhaleChat.Message]::new($false,'今天在窗台上，看到一把旧钥匙。'))
$page=[WhaleChat.Message]::new($false,'');$page.ConsoleEvent=$true;$page.Reading=[WhaleChat.ReadingPage]::new();$page.Reading.Book='key-v1';$page.Reading.Part=0;$page.Reading.Quote='钥匙的齿朝着屋里。';$page.Reading.Feeling='屋子都空了，他还在钥匙下面垫了张纸。我想多停一会儿。';$rows.Add($page)
for($i=0;$i -lt 7;$i++){$m=[WhaleChat.Message]::new($false,'');$m.ConsoleEvent=$true;$m.Reading=[WhaleChat.ReadingPage]::new();$m.Reading.Book='stall-v1';$m.Reading.Part=$i;$m.Reading.Feeling='一只旧碗，也能留住街坊的心意。';$rows.Add($m)}
$m=[WhaleChat.Message]::new($false,'');$m.ConsoleEvent=$true;$m.Discovery=[WhaleChat.ReadingDiscovery]::new();$m.Discovery.Anchor=$page.MessageId;$m.Discovery.Question='旧物为什么能把几个人的日常连起来？';$m.Discovery.State='idea';$rows.Add($m)
$found=[WhaleChat.Message]::new($false,'');$found.ConsoleEvent=$true;$found.Discovery=[WhaleChat.ReadingDiscovery]::new();$found.Discovery.Anchor=$page.MessageId;$found.Discovery.Question='我想再读一页海边的故事。';$found.Discovery.Volume=[WhaleChat.DownloadedText]::new();$volume=$found.Discovery.Volume;$volume.Id='fixture-v34';$volume.Title='海边书页 · 离线馆藏夹具';$volume.Author='测试夹具';$volume.Region='中国';$volume.Genre='散文';$volume.Url='https://example.invalid/offline-fixture';$volume.Sections=[string[]]@('这是供隔离验收使用的馆藏选段。海风吹过书页。');$rows.Add($found);$store.Save($rows)
Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;public static class ShelfWindow{[DllImport("user32.dll")]public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int z,bool r);}
'@
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop();$old=$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS;$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1"
function Launch {$script:app=Start-Process (Join-Path $root 'WhaleChat.exe') -ArgumentList @('--data-dir',('"'+$archive+'"')) -WindowStyle Hidden -PassThru;for($i=0;$i -lt 100 -and ($app.MainWindowHandle -eq [IntPtr]::Zero);$i++){$app.Refresh();Start-Sleep -Milliseconds 100};if(($app.MainWindowHandle -eq [IntPtr]::Zero)){throw '隔离桌面未启动'};Move-TestWindow $app.MainWindowHandle 1440 960}
function StopApp {if($app -and !$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(6000)){$app.Kill();$app.WaitForExit()}}}
function Probe($phase){& node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port $phase $archive $ev;if($LASTEXITCODE){throw "Bookshelf failed $phase"}}
try{
 Launch;Probe 'v34';Probe 'v34-sync-open'
 $window=[Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
 function ByName($name){$window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$name))}
 $exp=ByName '本机检索与设备';$exp.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand();Start-Sleep -Milliseconds 400
 (ByName '开启双端接续').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle();Start-Sleep -Milliseconds 400
 (ByName '复制配对链接').GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke();Start-Sleep -Milliseconds 250
 $env:WHALECHAT_PAIR_TEST=[Windows.Clipboard]::GetText()
 if(!$env:WHALECHAT_PAIR_TEST.StartsWith('http://127.0.0.1:')){throw '缺少本次测试配对链接'}
 & node (Join-Path $PSScriptRoot 'Glass34-Mobile.cjs');if($LASTEXITCODE){throw 'Mobile companion failed'}
 [Windows.Clipboard]::Clear();$env:WHALECHAT_PAIR_TEST=$null
 StopApp;Launch;Probe 'v34-restart'
}finally{StopApp;$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=$old;$env:WHALECHAT_PAIR_TEST=$null}
