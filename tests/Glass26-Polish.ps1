param([switch]$SeaGlass,[switch]$BorealTide,[switch]$LiquidMagnifier,[string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if($LiquidMagnifier){$BorealTide=$true}
if($BorealTide){$SeaGlass=$true}
$edition=if($LiquidMagnifier){'v30'}elseif($BorealTide){'v29'}elseif($SeaGlass){'v28'}else{'v26'}
$evidence=if($LiquidMagnifier){Join-Path $root 'build/v30-liquid-magnifier'}elseif($BorealTide){Join-Path $root 'build/v29-boreal-tide'}elseif($SeaGlass){Join-Path $root 'build/v28-super-assembly'}else{Join-Path $root 'build/v26-polish'}
if($EvidenceDirectory){$evidence=$EvidenceDirectory}
$dataRoot=if($BorealTide){$evidence}else{[IO.Path]::GetTempPath()}
$oldCaptureRoot=$env:WHALECHAT_TEST_ROOT;$env:WHALECHAT_TEST_ROOT=$dataRoot
$archive=Join-Path $dataRoot ('whale-glass26-'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($archive)
[void][IO.Directory]::CreateDirectory($evidence)
Add-Type -AssemblyName PresentationFramework,UIAutomationClient,UIAutomationTypes,System.Drawing
if(!(Test-Path (Join-Path $root 'build/WhaleChat.Fixture.dll'))){& (Join-Path $root 'Build.cmd') --fixture-keys;if($LASTEXITCODE){throw '夹具构建失败'}}
. (Join-Path $PSScriptRoot 'G4Cases.ps1') -HelpersOnly
$dir=$archive
Setup 'session'
Seed 0 'directness' 1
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
$store.Save($rows)
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Glass26Window {
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
 [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hwnd,int x,int y,int w,int h,bool repaint);
}
'@
$old=$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop()
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1"
try{
 $app=Start-Process (Join-Path $root 'WhaleChat.exe') -ArgumentList @('--data-dir',('"'+$archive+'"')) -WindowStyle Hidden -PassThru
 for($i=0;$i -lt 60 -and !$app.MainWindowHandle;$i++){$app.Refresh();Start-Sleep -Milliseconds 125}
 if(!$app.MainWindowHandle){throw '隔离窗口未启动'}
 $captureWidth=if($SeaGlass){1440}else{1190};$captureHeight=if($SeaGlass){960}else{818}
 [void][Glass26Window]::MoveWindow($app.MainWindowHandle,20,20,$captureWidth,$captureHeight,$true)
 & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port $edition $archive $evidence
 if($LASTEXITCODE){throw "WebView 场景验收失败，隔离目录 $archive"}
 if($LiquidMagnifier){
   [void][Glass26Window]::MoveWindow($app.MainWindowHandle,20,20,600,850,$true)
   & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port v30-narrow $archive $evidence
   if($LASTEXITCODE){throw '实际窄窗放大镜验收失败'}
   [void][Glass26Window]::MoveWindow($app.MainWindowHandle,20,20,$captureWidth,$captureHeight,$true)
 }
 $uia=[Windows.Automation.AutomationElement];$window=$uia::FromHandle($app.MainWindowHandle)
 $condition=[Windows.Automation.PropertyCondition]::new($uia::AutomationIdProperty,'OverviewMood')
 for($i=0;$i -lt 70;$i++){
   $mood=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
   if($mood -and !$mood.Current.IsOffscreen){break};Start-Sleep -Milliseconds 150
 }
 if(!$mood -or $mood.Current.IsOffscreen){throw '控制台实时总览未显示'}
 foreach($id in 'DeskMemoryList','DeskMemoryMap'){
   $button=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new($uia::AutomationIdProperty,$id))
   if($button -and !$button.Current.IsOffscreen){throw "角色配置页仍显示记忆导航 $id"}
 }
 if($BorealTide){. (Join-Path $PSScriptRoot 'Glass29-NativeInk.ps1')}
 function CaptureDesk([string]$name){
 & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port v33-settle $archive $evidence
 if($LASTEXITCODE){throw '原生动画尚未完全落位'}
 $rect=$window.Current.BoundingRectangle
 $bmp=[Drawing.Bitmap]::new([int]$rect.Width,[int]$rect.Height);$g=[Drawing.Graphics]::FromImage($bmp)
 try{$dc=$g.GetHdc();try{$ok=[Glass26Window]::PrintWindow($app.MainWindowHandle,$dc,2)}finally{$g.ReleaseHdc($dc)}
 if(!$ok){throw '原生控制台截图失败'}
 $bmp.Save((Join-Path $evidence $name),[Drawing.Imaging.ImageFormat]::Png)
 if($BorealTide){Measure-NativeLabels $bmp $window $rect $name $evidence}
 }finally{$g.Dispose();$bmp.Dispose()}
 }
 if($SeaGlass){
   Start-Sleep -Milliseconds 300
   CaptureDesk $(if($LiquidMagnifier){'07-console-role-v30.png'}elseif($BorealTide){'07-console-role-vibrant.png'}else{'07-console-role-unified.png'})
   & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port v28-api $archive $evidence
   if($LASTEXITCODE){throw '模型分区未打开'}
   $cond=[Windows.Automation.PropertyCondition]::new($uia::AutomationIdProperty,'ApiApply')
   for($i=0;$i -lt 60;$i++){$apply=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,$cond);if($apply -and !$apply.Current.IsOffscreen){break};Start-Sleep -Milliseconds 100}
   if(!$apply -or $apply.Current.IsOffscreen){throw '模型设置未就绪'}
   Start-Sleep -Milliseconds 400
   CaptureDesk $(if($LiquidMagnifier){'08-console-model-v30.png'}elseif($BorealTide){'08-console-model-vibrant.png'}else{'08-console-model-and-behavior.png'})
   & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port v28-video $archive $evidence
   if($LASTEXITCODE){throw '视频导入检查失败'}
   [void]$app.CloseMainWindow();if(!$app.WaitForExit(6000)){throw '保存后未退出'}
   $app=Start-Process (Join-Path $root 'bin/Release/net8.0-windows/WhaleChat.exe') -ArgumentList @('--data-dir',('"'+$archive+'"')) -PassThru -WindowStyle Hidden
   & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port v28-restart $archive $evidence
   if($LASTEXITCODE){throw '视频重启恢复检查失败'}
   return
 }
 CaptureDesk '07-console-role-decluttered.png'
 [void]$app.CloseMainWindow();if(!$app.WaitForExit(6000)){throw '正式窗口未退出'}
 $sdk=Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
 if(!(Test-Path $sdk)){$sdk='dotnet'}
 & $sdk build (Join-Path $PSScriptRoot 'StorageChecks/WhaleChat.StorageChecks.csproj') -c Release --nologo
 if($LASTEXITCODE){throw '隔离流式窗口构建失败'}
 $probe=Join-Path $PSScriptRoot 'StorageChecks/bin/Release/net8.0-windows/WhaleChat.StorageChecks.exe'
 $streamDir=Join-Path $archive 'stream'
 [void][IO.Directory]::CreateDirectory($streamDir)
 $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop()
 $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1"
 $app=Start-Process $probe -ArgumentList @('--glass26','--data-dir',('"'+$streamDir+'"')) -PassThru -WindowStyle Hidden
 & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port v26-stream $streamDir $evidence
 if($LASTEXITCODE){throw '正式 WebView2 实时思考链路失败'}
}finally{
 if($app -and !$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(6000)){$app.Kill()}}
 $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=$old
 $env:WHALECHAT_TEST_ROOT=$oldCaptureRoot
}
