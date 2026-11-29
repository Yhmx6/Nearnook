param([string]$EvidenceDirectory='D:\WhaleChat\build\v34')
$ErrorActionPreference='Stop';$root=Split-Path $PSScriptRoot -Parent;$env:TEMP=Join-Path $EvidenceDirectory 't';$env:TMP=$env:TEMP;$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'q';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
Add-Type -AssemblyName PresentationFramework
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.Fixture.dll'))
$store=[WhaleChat.ChatStore]::new((Join-Path $EvidenceDirectory ('v'+[guid]::NewGuid().ToString('N').Substring(0,8)+'/conversation.json')))
$rows=[Collections.Generic.List[WhaleChat.Message]]::new();$rows.Add([WhaleChat.Message]::new($true,'今天一起看海。'));$rows.Add([WhaleChat.Message]::new($false,'潮水刚刚漫上礁石。'));$store.Save($rows)
$w=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$view=$w.View;$view.ShowInTaskbar=$false;$checks=[Collections.Generic.List[string]]::new();$flags=[Reflection.BindingFlags]'Instance,NonPublic'
function Check($ok,$name){if(!$ok){throw "FAIL $name"};$checks.Add($name);Write-Host "PASS $name"}
function Pump {$view.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$view.UpdateLayout()}
function Click($name){$view.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump}
try{
 $view.Width=1280;$view.Height=900;$view.Show();Pump;Click ConsoleOpen;Click NearToggle
 $near=$w.GetType().GetField('near',$flags).GetValue($w);$nearView=$near.GetType().GetProperty('View',$flags).GetValue($near,$null);$thought=$nearView.FindName('LeadThought');$graph=$nearView.FindName('GraphDock')
 Check ($thought.Parent -is [Windows.Controls.Border] -and $graph.Parent -is [Windows.Controls.Border]) '嵌入控制台后心声和人格树仍由各自玻璃卡包裹'
 Check ($thought.Parent.CornerRadius.TopLeft -eq 18 -and $graph.Parent.CornerRadius.TopLeft -eq 18) '两张原生卡保留 18px 圆角'
 Check ([Windows.Controls.Grid]::GetColumn($thought.Parent) -eq 2 -and [Windows.Controls.Grid]::GetColumn($graph.Parent) -eq 2) '宽窗玻璃卡位于右列而不覆盖总览'
 $view.Width=520;Pump;$near.GetType().GetMethod('LayoutSections',$flags).Invoke($near,@());Pump
 Check ([Windows.Controls.Grid]::GetRow($thought.Parent) -eq 1 -and [Windows.Controls.Grid]::GetColumn($thought.Parent) -eq 0 -and [Windows.Controls.Grid]::GetRow($graph.Parent) -eq 1) '窄窗布局移动父玻璃卡'
 Check ($view.FindName('DeskWallpaper').Opacity -eq 1) '控制台海景不透出宿主后方窗口'
 Check ($view.FindResource('Ink').Color.ToString() -eq '#FF0C1A2B') '日间主文字使用指定清晰墨色'
 [ordered]@{passed=$true;checks=$checks}|ConvertTo-Json -Depth 4|Set-Content -Encoding UTF8 (Join-Path $EvidenceDirectory 'visual-contracts.json')
}finally{$view.Close()}
