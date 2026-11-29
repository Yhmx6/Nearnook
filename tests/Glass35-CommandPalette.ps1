param([string]$EvidenceDirectory="D:\WhaleChat\build\v35")
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'TestMonitor.ps1')
$root=Split-Path $PSScriptRoot -Parent
$SeaGlass=$true;$BorealTide=$true;$LiquidMagnifier=$false
if(!$EvidenceDirectory){$EvidenceDirectory=Join-Path $root 'build/v31-glass-workbench'}
$isolatedTemp=Join-Path $EvidenceDirectory 'temp'
[void][IO.Directory]::CreateDirectory($isolatedTemp)
$env:TEMP=$isolatedTemp;$env:TMP=$isolatedTemp
$env:WHALECHAT_TEST_ROOT=$EvidenceDirectory
$env:WHALECHAT_QWEN_ROOT=Join-Path $isolatedTemp 'qwen'
$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
if($LiquidMagnifier){$BorealTide=$true}
if($BorealTide){$SeaGlass=$true}
$edition=if($LiquidMagnifier){'v30'}elseif($BorealTide){'v29'}elseif($SeaGlass){'v28'}else{'v26'}
$evidence=if($LiquidMagnifier){Join-Path $root 'build/v30-liquid-magnifier'}elseif($BorealTide){Join-Path $root 'build/v29-boreal-tide'}elseif($SeaGlass){Join-Path $root 'build/v28-super-assembly'}else{Join-Path $root 'build/v26-polish'}
if($EvidenceDirectory){$evidence=$EvidenceDirectory}
$dataRoot=if($BorealTide){$evidence}else{[IO.Path]::GetTempPath()}
$archive=Join-Path $dataRoot ('c'+[guid]::NewGuid().ToString('N').Substring(0,8))
[void][IO.Directory]::CreateDirectory($archive)
[void][IO.Directory]::CreateDirectory($evidence)
[void][IO.Directory]::CreateDirectory((Join-Path $evidence 'screens'))
Add-Type -AssemblyName PresentationFramework,UIAutomationClient,UIAutomationTypes,System.Drawing
if(!(Test-Path (Join-Path $root 'build/WhaleChat.Fixture.dll'))){& (Join-Path $root 'Build.cmd') --fixture-keys;if($LASTEXITCODE){throw '夹具构建失败'}}
. (Join-Path $PSScriptRoot 'G4Cases.ps1') -HelpersOnly
$dir=$archive
Setup 'session'
$base=[datetime]::UtcNow.Date.AddDays(-4).AddHours(7)
Seed 0 'directness' 1
$null=Use 3 '摄影怎么入手，给我一个建议'
Evidence 3 'exploration' '音乐' 91
$archive=Split-Path $path -Parent
$rows=$store.Load()
$clock=[datetime]::UtcNow.AddMinutes(-32)
function Row([bool]$mine,[string]$words){
 $script:clock=$clock.AddSeconds(38)
 $m=[WhaleChat.Message]::new($mine,$words);$m.When=$clock;$rows.Add($m);return $m
}
$pairs=@(@('train','海岸线旁的列车','等到车厢从桥上经过，海面才像有了刻度。'),@('mountain','远山的轮廓','隔着一层雾，还能分清三重山脊。'))
if($SeaGlass){$pairs=@(@('coast-day','晴海礁湾','潮水退下去，礁石露出了湿润的一面。'),@('mountain-dawn','晨雾雪岭','雾在谷里流动，峰顶的一线雪一直很清楚。'))}
foreach($pair in $pairs){
 $source=Row $true $pair[1]
 $folder=if($SeaGlass){'design/glass/wallpapers/'}else{'design/companion-ui/assets/'}
 $base64=[Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $root ($folder+$pair[0]+'.jpg'))))
 $source.PhotoPreviews=[string[]]@($base64)
 $leaf=Row $false ''; $leaf.ConsoleEvent=$true
 $leaf.Journal=[WhaleChat.JournalPage]::new();$page=$leaf.Journal
 $page.Id='journal_'+$source.MessageId;$page.SourceId=$source.MessageId;$page.PhotoId=[WhaleChat.PhotoJournal]::PhotoId($base64)
 $page.Created=$clock;$page.Saved=$clock;$page.State='saved';$page.Title=$pair[1];$page.Caption=$pair[2];$page.Reason='从我们分享的照片中选入相册。'
}
$m=Row $true '记进日记：傍晚我们沿着海堤散步，一起看潮水漫过礁石。'
$m.DiaryDay=$m.When.ToLocalTime().ToString('yyyy-MM-dd')
$m=Row $false '今天读到芭蕉启程。他写时间先上路，我读到这里停了一会儿。'
$m.Reading=[WhaleChat.ReadingPage]::new();$m.Reading.Book='world-basho-departure-v1';$m.Reading.Part=0;$m.Reading.Feeling='还没看见他走一步，我先感觉到时间已经走过去了。'

$null=Row $true '我还是喜欢海面亮一点的时候。'
$null=Row $false '我倒想再等一会儿。快入夜的时候，海岬上刚亮起来的灯特别清楚。'
$null=Row $false '这样的光，我想在手记里留一页。'
$m=Row $true ''; $m.ConsoleEvent=$true;$m.FollowUpDue=[datetime]::UtcNow.AddHours(3);$m.FollowUpState='pending';$m.FollowUpTopic='海岬灯塔'
$m=Row $true '我们一起聊海岸摄影';$m.Branch='海岸摄影';$support=$m
$m=Row $false '我喜欢留一点安静的空间。';$m.Branch='海岸摄影'
$m=Row $false ''; $m.ConsoleEvent=$true;$m.Reflection=[WhaleChat.ReflectionNote]::new();$m.Reflection.Key='v35-reflection';$m.Reflection.Statement='留一点安静，让海风进来。';$m.Reflection.Supports=[string[]]@($support.MessageId);$m.Reflection.Counters=[string[]]@();$m.Reflection.LatestEvidence=$clock
$m=Row $false ''; $m.ConsoleEvent=$true;$m.Reading=[WhaleChat.ReadingPage]::new();$m.Reading.Book='key-v1';$m.Reading.Part=0;$m.Reading.Feeling='我想在这一页多停一会儿。'
$store.Save($rows)

Add-Type -TypeDefinition @'
using System;using System.Runtime.InteropServices;
public static class WorkbenchWindow {[DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hwnd,int x,int y,int w,int h,bool repaint);[DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);[DllImport("user32.dll")]public static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);}
'@
$old=$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop()
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1"
function Launch {
 $script:app=Start-Process (Join-Path $root 'WhaleChat.exe') -ArgumentList @('--data-dir',('"'+$archive+'"')) -WindowStyle Hidden -PassThru
 for($i=0;$i -lt 100 -and ($app.MainWindowHandle -eq [IntPtr]::Zero);$i++){$app.Refresh();Start-Sleep -Milliseconds 100}
 if(($app.MainWindowHandle -eq [IntPtr]::Zero)){throw '隔离窗口未启动'}
 Move-TestWindow $app.MainWindowHandle 1440 960
}
function Probe($phase) {
 & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port $phase $archive $evidence
 if($LASTEXITCODE){throw "Workbench failed $phase ($archive)"}
}
function StopApp {
 if($app -and !$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(7000)){$app.Kill();$app.WaitForExit()}}
}
try {
 Launch;Probe 'v35'
 Probe 'v35-native'
 $window=[Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
 $field=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'ApiUrl'))
 $field.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('https://v35-unsaved.invalid')
 [void][WorkbenchWindow]::SetForegroundWindow($app.MainWindowHandle);$field.SetFocus();Start-Sleep -Milliseconds 150
 [WorkbenchWindow]::keybd_event(17,0,0,[UIntPtr]::Zero);[WorkbenchWindow]::keybd_event(75,0,0,[UIntPtr]::Zero);[WorkbenchWindow]::keybd_event(75,0,2,[UIntPtr]::Zero);[WorkbenchWindow]::keybd_event(17,0,2,[UIntPtr]::Zero)
 Probe 'v35-native-check';Start-Sleep -Milliseconds 400
 if($field.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value -ne 'https://v35-unsaved.invalid' -or !$field.Current.HasKeyboardFocus){throw '原生速览取消未保留未保存输入和焦点'}
 @{passed=$true;checks=@('WPF focused Ctrl+K opens palette','Cancel preserves unsaved native input and keyboard focus')}|ConvertTo-Json|Set-Content -Encoding UTF8 (Join-Path $evidence 'command-native.json')
 StopApp;Launch;Probe 'v35-restart'
}finally{StopApp;$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=$old}
