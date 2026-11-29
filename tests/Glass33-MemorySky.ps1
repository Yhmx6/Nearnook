param([string]$EvidenceDirectory='D:\WhaleChat\build\v33')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'TestMonitor.ps1')
$root=Split-Path $PSScriptRoot -Parent
$ev=$EvidenceDirectory
$env:TEMP=Join-Path $ev 't';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=$ev;$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'q';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
[void][IO.Directory]::CreateDirectory($env:TEMP);[void][IO.Directory]::CreateDirectory((Join-Path $ev 'screens'))
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,UIAutomationClient,UIAutomationTypes,System.Drawing
$assembly=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.Fixture.dll'))
$flags=[Reflection.BindingFlags]'Instance,NonPublic';$static=[Reflection.BindingFlags]'Static,NonPublic'
$checks=[Collections.Generic.List[string]]::new()
function Check($ok,$name){if(!$ok){throw "FAIL $name"};$checks.Add($name);Write-Output "PASS $name"}
function Find($name){$view.FindName($name)}
function Pump {$view.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$view.UpdateLayout()}
function Click($name){(Find $name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump}
$archive=Join-Path $ev ('s'+[guid]::NewGuid().ToString('N').Substring(0,8))
$store=[WhaleChat.ChatStore]::new((Join-Path $archive 'conversation.json'))
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
for($i=0;$i -lt 24;$i++){
 $m=[WhaleChat.Message]::new($true,"海岸记忆 $i：今天沿着海堤散步，看见灯塔与潮水。")
 $m.MemoryTier=@('recent','long','permanent')[$i%3];$m.MemoryName=@('海堤散步','灯塔来信','潮汐书页')[$i%3]+" $i";$m.MemoryNote='海风吹动书页，远处的灯塔慢慢亮起来。';$m.MemoryDate=[datetime]::Today.ToString('yyyy-MM-dd');$m.Branch='coast'
 if($i%4 -eq 0){$m.PreferenceKey='饮品';$m.PreferenceValue='乌龙茶';$m.Mentions=2}
 $rows.Add($m);$rows.Add([WhaleChat.Message]::new($false,'我们慢慢记住这一刻。'))
}
$store.Save($rows)
$controller=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$view=$controller.View
$view.ShowActivated=$false;$view.Width=1100;$view.Height=800;$view.ShowInTaskbar=$false
$metrics=@{}
try{
 $view.Show();Click ConsoleOpen;Click SkyToggle
 . (Join-Path $PSScriptRoot 'Glass29-NativeInk.ps1');Wait-NativeInk $view
 $sky=(Find SkyHost).Children[0];$type=$sky.GetType();$stars=$type.GetField('Stars',$flags).GetValue($sky)
 function InvokeSky($name,[object[]]$arguments=@()){$type.GetMethod($name,$flags).Invoke($sky,$arguments)}
 function Field($name){$type.GetField($name,$flags).GetValue($sky)}
 function Key($key){$event=[Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,[Windows.PresentationSource]::FromVisual($sky),0,$key);$event.RoutedEvent=[Windows.UIElement]::KeyDownEvent;$sky.RaiseEvent($event);Pump}
 function PointOf($star){$a=[object[]]@($star.GetType().GetField('Place',$flags).GetValue($star),[double]0);$type.GetMethod('Project',$flags).Invoke($sky,$a)}
 function Render {Pump;$sky.InvalidateVisual();Pump;$bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$sky.ActualWidth,[int]$sky.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bmp.Render($sky);return $bmp}
 function Drawings($drawing){if($drawing -is [Windows.Media.DrawingGroup]){foreach($d in $drawing.Children){Drawings $d}}else{$drawing}}
 Check ($stars.Count -ge 24) '真实来源生成星点'
 Check ((Find SkySide).BorderThickness.Left -eq 0 -and (Find SkySide).Parent.CornerRadius.TopLeft -eq 18 -and (Find SkyHost).Parent.CornerRadius.TopLeft -eq 18) '星图与检查器无边框 18px 玻璃面板'
 foreach($tone in 'day','night'){
  $assembly.GetType('WhaleChat.NativeTheme').GetMethod('SetScene',$static).Invoke($null,@($view,$tone));$null=Render
  Check ($type.GetProperty('Night',$flags).GetValue($sky) -eq ($tone -eq 'night')) "$tone 跟随资源明暗"
  $draw=@(Drawings ([Windows.Media.VisualTreeHelper]::GetDrawing($sky)));$halos=@($draw|Where-Object {$_.Brush -is [Windows.Media.RadialGradientBrush]})
  Check ($halos.Count -ge $stars.Count) "$tone 每颗星有径向星云"
  Check (@($halos|Where-Object {!$_.Brush.IsFrozen -or $_.Brush.GradientStops[0].Color.A -ne 95 -or $_.Brush.GradientStops[1].Color.A -ne 28 -or $_.Brush.GradientStops[2].Color.A -ne 0}).Count -eq 0) "$tone 光晕冻结且 95-28-0 连续透明"
  $palette=$type.GetField($(if($tone -eq 'night'){'NightColors'}else{'Colors'}),$static).GetValue($null)
  $expected=if($tone -eq 'night'){@('#FF5CE6DF','#FF6EB8FF','#FFFFD07A','#FFB69CFF')}else{@('#FF167C80','#FF2864AC','#FFA86A1E','#FF6A4EB8')}
  Check ((($palette|ForEach-Object ToString) -join ',') -eq ($expected -join ',')) "$tone 四类 Boreal 色值"
  $film=$view.FindResource('SheetFilm');Check (@($film.GradientStops|Where-Object {$_.Color.A/255 -lt .54 -or $_.Color.A/255 -gt .62}).Count -eq 0) "$tone SheetFilm 54–62%"
 }
 $null=Render;$star=$stars[0];$p=PointOf $star
 InvokeSky Hover @($p);Check ($sky.Cursor -eq [Windows.Input.Cursors]::Hand -and (Field Hovered) -eq $star) '悬停命中显示手形和对应星点'
 $savedStars=$type.GetField('Stars',$flags).GetValue($sky);$single=[Activator]::CreateInstance($savedStars.GetType());$single.Add($star);$type.GetField('Stars',$flags).SetValue($sky,$single);$null=Render;$p=PointOf $star
 Check ((InvokeSky Hit @([Windows.Point]::new($p.X+13,$p.Y))) -eq $star -and !(InvokeSky Hit @([Windows.Point]::new($p.X+13.01,$p.Y)))) '命中保持 <=13px 边界'
 $star.GetType().GetField('Recalled',$flags).SetValue($star,$true);InvokeSky Replay
 Check ((Field pulse).IsEnabled -eq ([Windows.SystemParameters]::ClientAreaAnimation -and ![Windows.SystemParameters]::HighContrast)) '召回动画遵守系统动态与高对比开关'
 $null=Render;$draw=@(Drawings ([Windows.Media.VisualTreeHelper]::GetDrawing($sky)))
 Check (@($draw|Where-Object {$_.Pen -and $_.Pen.Thickness -eq 1.5 -and $_.Pen.Brush.Color.ToString() -eq '#EBFFD07A'}).Count -gt 0) '召回光圈使用夜间潮金色'
 (Field pulse).Stop();$star.GetType().GetField('Recalled',$flags).SetValue($star,$false);$type.GetField('Stars',$flags).SetValue($sky,$savedStars)
 $null=Render;$draw=@(Drawings ([Windows.Media.VisualTreeHelper]::GetDrawing($sky)))
 Check (@($draw|Where-Object {$_.Geometry -is [Windows.Media.RectangleGeometry] -and $_.Geometry.RadiusX -eq 10}).Count -gt 0) '悬停标签有独立圆角衬底'
 InvokeSky Hover @([Windows.Point]::new(-100,-100));Check ($sky.Cursor -eq [Windows.Input.Cursors]::Arrow -and !(Field Hovered)) '空白命中恢复箭头'
 Key Right;Check ((Field Selected) -eq $stars[0]) 'Right 从首颗可见星开始'
 Key Left;Check ((Field Selected) -eq $stars[$stars.Count-1]) 'Left 循环到末颗星'
 Key Down;Key Up;Check ((Field Selected) -eq $stars[$stars.Count-1]) '上下键沿可见列表循环'
 $original=PointOf $star;InvokeSky Rotate @([Windows.Vector]::new(28,17));Key Home;Check ((PointOf $star) -eq $original) 'Home 精确重置相机'
 InvokeSky Rotate @([Windows.Vector]::new(16,-22));Key D0;Check ((PointOf $star) -eq $original) '数字 0 精确重置相机'
 (Find SkySearch).Text='不存在的记忆';Key Right;Check (!(Field Selected)) '空过滤结果安全处理方向键'
 Click SkyReset;Key Right;(Find SkyManage).IsEnabled=$false;Key Enter;Check ((Find SkyPage).IsVisible) 'Enter 不调用禁用的详情入口'
 (Find SkyManage).IsEnabled=$true;Key Enter;Check ((Find MemoryPanel).IsVisible) 'Enter 调用现有记忆详情'
 Click SkyToggle;$null=Render
 # Exercise the real WPF mouse path, including drag and loss of capture.
 Add-Type @'
using System;using System.Runtime.InteropServices;
public static class SkyPointer {[DllImport("user32.dll")]public static extern bool SetCursorPos(int x,int y);[DllImport("user32.dll")]public static extern void mouse_event(uint f,uint x,uint y,uint d,UIntPtr e);[DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr d,uint f);[DllImport("user32.dll")]public static extern bool MoveWindow(IntPtr h,int x,int y,int w,int z,bool r);}
'@
 $view.Activate();$p=$sky.PointToScreen([Windows.Point]::new($sky.ActualWidth/2,$sky.ActualHeight/2));[void][SkyPointer]::SetCursorPos([int]$p.X,[int]$p.Y);Pump
 [SkyPointer]::mouse_event(2,0,0,0,[UIntPtr]::Zero);Pump;[void][SkyPointer]::SetCursorPos([int]$p.X+50,[int]$p.Y+25);Start-Sleep -Milliseconds 60;Pump
 Check ($sky.Cursor -eq [Windows.Input.Cursors]::SizeAll) '真实鼠标拖动显示 SizeAll'
 [SkyPointer]::mouse_event(4,0,0,0,[UIntPtr]::Zero);Pump;Check (!$sky.IsMouseCaptured) '释放拖动清除捕获'
 # Projection and render stress use source-backed star objects, with deterministic 3D positions.
 $originalStars=$type.GetField('Stars',$flags).GetValue($sky);$stress=[Activator]::CreateInstance($originalStars.GetType());$starType=$star.GetType()
 for($i=0;$i -lt 500;$i++){$s=[Activator]::CreateInstance($starType,$true);$starType.GetField('Row',$flags).SetValue($s,$rows[($i%24)*2]);$starType.GetField('Kind',$flags).SetValue($s,$i%4);$starType.GetField('Place',$flags).SetValue($s,$type.GetMethod('Position',$static).Invoke($null,@(($i%4),$i)));$stress.Add($s)}
 $type.GetField('Stars',$flags).SetValue($sky,$stress);$type.GetField('Selected',$flags).SetValue($sky,$null);InvokeSky ResetCamera
 $watch=[Diagnostics.Stopwatch]::StartNew();$finite=$true;foreach($s in $stress){$p=PointOf $s;if([double]::IsNaN($p.X) -or [double]::IsInfinity($p.Y)){$finite=$false}};$watch.Stop()
 Check $finite '500 星点投影无 NaN 或无穷值';$metrics.projection500Ms=$watch.Elapsed.TotalMilliseconds
 $times=@();for($i=0;$i -lt 30;$i++){InvokeSky Rotate @([Windows.Vector]::new(3,1));$watch.Restart();$null=Render;$watch.Stop();$times+=$watch.Elapsed.TotalMilliseconds}
 $sorted=@($times|Sort-Object);$metrics.render500MedianMs=$sorted[15];$metrics.render500P95Ms=$sorted[28];$metrics.samples=$times
 Check ($metrics.render500P95Ms -lt 250) '500 星绘制 p95 <250ms 回归预算'
 $type.GetField('Stars',$flags).SetValue($sky,$originalStars)
}finally{if($view){$view.Close()}}
# Formal EXE captures: same isolated archive, real WebView + WPF compositor.
$old=$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS;$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop()
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1 --mute-audio"
try{
 $app=Start-Process (Join-Path $root 'WhaleChat.exe') -ArgumentList @('--data-dir',$archive) -WindowStyle Hidden -PassThru
 for($i=0;$i -lt 100 -and ($app.MainWindowHandle -eq [IntPtr]::Zero);$i++){$app.Refresh();Start-Sleep -Milliseconds 100}
 Move-TestWindow $app.MainWindowHandle 1440 960
 foreach($tone in 'day','night'){
  & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port "v33-sky-$tone" $archive (Join-Path $ev 'screens');if($LASTEXITCODE){throw '星图实机落位未通过'}
  $window=[Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
  $picker=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,'SkyPicker'))
  $expand=$picker.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern);$expand.Expand();Start-Sleep -Milliseconds 80
  $item=$picker.FindFirst([Windows.Automation.TreeScope]::Descendants,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::ListItem))
  $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select();$expand.Collapse()
  & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port v33-settle $archive (Join-Path $ev 'screens');if($LASTEXITCODE){throw '星点详情未落位'}
  $rect=$window.Current.BoundingRectangle
  $bmp=[Drawing.Bitmap]::new([int]$rect.Width,[int]$rect.Height);$g=[Drawing.Graphics]::FromImage($bmp)
  try{$dc=$g.GetHdc();try{$ok=[SkyPointer]::PrintWindow($app.MainWindowHandle,$dc,2)}finally{$g.ReleaseHdc($dc)};Check $ok "$tone 正式 EXE 星图截图";$name=$(if($tone -eq 'day'){'10'}else{'11'})+"-console-memory-sky-$tone.png";$bmp.Save((Join-Path $ev ("screens/"+$name)),[Drawing.Imaging.ImageFormat]::Png);Measure-NativeLabels $bmp $window $rect $name (Join-Path $ev 'screens')}finally{$g.Dispose();$bmp.Dispose()}
 }
}finally{if($app -and !$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(5000)){$app.Kill()}};$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=$old}
[ordered]@{passed=$true;checks=$checks;performance=$metrics;archive=$archive}|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 (Join-Path $ev 'memory-sky.json')
