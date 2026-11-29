param([string]$EvidenceDirectory="D:\WhaleChat\build\v38\t\h")
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'TestMonitor.ps1')
$root=Split-Path $PSScriptRoot -Parent
$SeaGlass=$true;$BorealTide=$true;$LiquidMagnifier=$false
if(!$EvidenceDirectory){$EvidenceDirectory=Join-Path $root 'build/v31-glass-workbench'}
$isolatedTemp=Join-Path $EvidenceDirectory 'temp'
[void][IO.Directory]::CreateDirectory($isolatedTemp)
$env:TEMP=$isolatedTemp;$env:TMP=$isolatedTemp
$env:WHALECHAT_TEST_ROOT=$EvidenceDirectory
$env:WHALECHAT_QWEN_ROOT=Join-Path $root 'build/v36/qwen'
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
$m=Row $false ''; $m.ConsoleEvent=$true;$m.Reading=[WhaleChat.ReadingPage]::new();$m.Reading.Book='key-v1';$m.Reading.Part=0;$m.Reading.Feeling='我想在这一页多停一会儿。 Dear sea, 2026/11/29.'
$found=Row $false ''; $found.ConsoleEvent=$true;$found.Discovery=[WhaleChat.ReadingDiscovery]::new();$found.Discovery.Anchor=$m.MessageId;$found.Discovery.Question='我想再读一页海边的故事。 Dear sea.';$found.Discovery.Volume=[WhaleChat.DownloadedText]::new();$volume=$found.Discovery.Volume;$volume.Id='fixture-v38';$volume.Title='海雾书页';$volume.Author='测试夹具';$volume.Region='中国';$volume.Genre='散文';$volume.Url='https://example.invalid/v38';$volume.Sections=[string[]]@('隔离验收的海边书页。');
$store.Save($rows)
$savedTestRoot=$env:WHALECHAT_TEST_ROOT
try{$env:WHALECHAT_TEST_ROOT=$null;$normal=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());if($normal.View.Width -ne 1050 -or $normal.View.Height -ne 720 -or $normal.View.WindowStartupLocation -ne 'CenterScreen'){throw 'Normal startup geometry changed'};$normal.View.Close()}finally{$env:WHALECHAT_TEST_ROOT=$savedTestRoot}
Write-Host 'PASS Normal startup remains 1050 x 720 CenterScreen'
$owner=[Windows.Window]::new()
$nearType=[WhaleChat.ChatWindow].Assembly.GetType('WhaleChat.NearWindow')
$ctor=$nearType.GetConstructors([Reflection.BindingFlags]'Instance,NonPublic')|Where-Object {$_.GetParameters().Count -eq 3}
$session=[WhaleChat.CompanionSession]::new($store,[WhaleChat.LocalQwen]::new())
$embedded=$ctor.Invoke(@($owner,$session,$true));$nearView=$nearType.GetProperty('View',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($embedded,$null)
if($owner.OwnedWindows.Count -ne 0 -or $nearView.Owner){throw 'Embedded role created an owned Window'}
foreach($name in 'OverviewThought','Thought'){$label=$nearView.FindName($name);if($label.FontSize -ne 18 -or $label.FontFamily.Source -notmatch 'Charm.*JasonHandwriting2.*Klee'){throw 'Native handwriting resource mismatch'}}
$handFamily=[Windows.Media.FontFamily]::new([Uri]('file:///'+$root.Replace('\','/')+'/'),'./design/glass/fonts/#JasonHandwriting2')
$handFace=[Windows.Media.Typeface]::new($handFamily,[Windows.FontStyles]::Normal,[Windows.FontWeights]::Normal,[Windows.FontStretches]::Normal)
$glyph=$null
if(!$handFace.TryGetGlyphTypeface([ref]$glyph)){throw 'WPF primary handwriting family did not resolve'}
foreach($letter in '她还没有读到这里等下一次翻开独立反馈达到跨日跨情境门槛现在挺安静的我想听听你今天遇见了什么'.ToCharArray()){if(!$glyph.CharacterToGlyphMap.ContainsKey([int]$letter)){throw "WPF primary handwriting missing $letter"}}
if($glyph.FontUri.LocalPath -notmatch '[\\/]JasonHandwriting2\.ttf$'){throw 'WPF resolved a fallback instead of primary handwriting'}
@{passed=$true;family=($glyph.FamilyNames.Values -join ';');font=$glyph.FontUri.LocalPath;sha256=(Get-FileHash -LiteralPath $glyph.FontUri.LocalPath -Algorithm SHA256).Hash}|ConvertTo-Json|Set-Content -Encoding UTF8 (Join-Path $evidence 'native-font.json')
Write-Host 'PASS WPF primary handwriting resolves actual JasonHandwriting2 and all probe glyphs'
$nearView.Close();$owner.Close();Write-Host 'PASS Native HandFont 18 and embedded OwnedWindows.Count == 0'


Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @'
using System;using System.Runtime.InteropServices;
public static class WorkbenchWindow {[DllImport("dwmapi.dll")]public static extern int DwmGetWindowAttribute(IntPtr h,int a,out int value,int n);[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int z,uint flags);[DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr dc,uint flags);[DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr hwnd,int x,int y,int w,int h,bool repaint);[DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);[DllImport("user32.dll")]public static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);}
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
 Launch;Probe 'v38-ready';[int]$corner=0;$cornerResult=[WorkbenchWindow]::DwmGetWindowAttribute($app.MainWindowHandle,33,[ref]$corner,4);$osBuild=[int](Get-CimInstance Win32_OperatingSystem).BuildNumber;if($osBuild -ge 22000){if($cornerResult -ne 0 -or $corner -ne 2){throw 'Windows 11 DWM round preference failed'}}elseif($cornerResult -ne -2147024809){throw 'Unexpected Windows 10 DWM result'};@{osBuild=$osBuild;dwmSupported=($osBuild -ge 22000);dwmResult=$cornerResult;preference=$corner}|ConvertTo-Json|Set-Content -Encoding UTF8 (Join-Path $evidence 'native-corners.json');Write-Host 'PASS Native corner platform contract (Windows 10 uses WindowChrome/CSS fallback)';$app.Refresh();Move-TestWindow $app.MainWindowHandle 1440 960;Start-Sleep -Milliseconds 500;Write-Host ([Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle).Current.BoundingRectangle);Probe 'v38'
 $app.Refresh()
 $window=[Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
 $bounds=$window.Current.BoundingRectangle
 $physical=Get-TestWindowPhysicalBounds $app.MainWindowHandle
 if($physical.Left -lt $testScreenX -or $physical.Top -lt $testScreenY -or $physical.Right -gt $testMonitor.Right -or $physical.Bottom -gt $testMonitor.Bottom){throw "Physical test window escaped secondary monitor: $physical"}
 Write-Host "PASS Secondary monitor bounds: $bounds"
 # Native buttons are invoked through UIA without stealing foreground keyboard focus.
 function Invoke-Ui($id,$name) {
  $property=if($id){[Windows.Automation.AutomationElement]::AutomationIdProperty}else{[Windows.Automation.AutomationElement]::NameProperty}
  $value=if($id){$id}else{$name}
  for($i=0;$i -lt 50;$i++){
   $node=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new($property,$value))
   if($node -and !$node.Current.IsOffscreen){$node.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke();return}
   Start-Sleep -Milliseconds 100
  }
  throw "Missing native action $value"
 }
 function Status-Tab {
  $tab=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'StatusTab'))
  $tab.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select();Start-Sleep -Milliseconds 400
 }
 Status-Tab
 Invoke-Ui 'OpenAlbum' '';Probe 'v38-album'
 Probe 'v38-role';Status-Tab;Invoke-Ui 'OpenDiary' '';Probe 'v38-diary'
 Probe 'v38-devices'
 $check=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,'开启双端接续'))
 $check.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle();Start-Sleep -Milliseconds 450
 Invoke-Ui '' '页内预览双端接续';Start-Sleep -Milliseconds 900
 $close=$null
 for($attempt=0;$attempt -lt 100;$attempt++){
  $close=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,'‹ 返回工作台'))
  if($close -and !$close.Current.IsOffscreen){break}
  Start-Sleep -Milliseconds 100
 }
 if(!$close -or $close.Current.IsOffscreen){throw 'In-window preview missing after navigation readiness timeout'}
 Probe 'v38-preview'
 $rect=$window.Current.BoundingRectangle;$bmp=[Drawing.Bitmap]::new([int]$rect.Width,[int]$rect.Height);$g=[Drawing.Graphics]::FromImage($bmp)
 try{$dc=$g.GetHdc();try{if(![WorkbenchWindow]::PrintWindow($app.MainWindowHandle,$dc,2)){throw 'Preview capture failed'}}finally{$g.ReleaseHdc($dc)};$bmp.Save((Join-Path $evidence 'screens/18-in-window-mobile-preview.png'),[Drawing.Imaging.ImageFormat]::Png)}finally{$g.Dispose();$bmp.Dispose()}
 Write-Host 'PASS In-window mobile companion preview'
 Invoke-Ui '' '‹ 返回工作台'
 $physical=Get-TestWindowPhysicalBounds $app.MainWindowHandle
 [WhaleChat.TestWindowPlacement]::Verify($app.MainWindowHandle)
 @{passed=$true;bounds=$bounds.ToString();physicalBounds=@{left=$physical.Left;top=$physical.Top;right=$physical.Right;bottom=$physical.Bottom};physicalWorkArea=@{left=$testMonitor.Left;top=$testMonitor.Top;right=$testMonitor.Right;bottom=$testMonitor.Bottom};coordinateSpace='PerMonitorV2 physical pixels';secondaryX=$testScreenX;normalWidth=1050;normalHeight=720}|ConvertTo-Json|Set-Content -Encoding UTF8 (Join-Path $evidence 'native-placement.json')
}finally{StopApp;$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=$old}
