param([string]$AssemblyPath='build/WhaleChat.PowerShell.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,WindowsBase,PresentationCore,System.Net.Http
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$dir=Join-Path $env:TEMP ('whale-sky-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'history.json'))
function Check($ok,$msg){if(!$ok){throw $msg};Write-Host "PASS: $msg"}
function Find($name){$view.FindName($name)}
function Click($name){(Find $name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));$view.UpdateLayout()}
function Pick($text){$item=@((Find SkyPicker).Items|Where-Object {$_.ToString().Contains($text)})[0]; if(!$item){throw $text};(Find SkyPicker).SelectedItem=$item}
function Row($text,$tier,$name,$value){$m=[WhaleChat.Message]::new($true,$text);$m.MemoryTier=$tier;$m.MemoryName=$name;$m.MemoryNote=$value;$m.MemoryDate='2026-11-23';return $m}
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
$drink=Row '我喜欢乌龙茶' 'recent' '茶会' '我们一起去了茶会';$drink.PreferenceKey='饮品';$drink.PreferenceValue='乌龙茶';$drink.Mentions=2
$rows.Add($drink);$rows.Add([WhaleChat.Message]::new($false,'好呀'))
$rows.Add((Row '我的琴课结束了' 'long' '古琴课' '上周学了七弦古琴'))
$rows.Add((Row '我毕业啦' 'permanent' '毕业' '大学毕业'))
$rows.Add((Row '旧记录' 'removed' '旧记录' '不应显示'))
$store.Save($rows)
try{
 $controller=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new())
 $view=$controller.View;$view.ShowActivated=$false;$view.ShowInTaskbar=$false;$view.WindowStartupLocation='Manual';$view.Left=-15000;$view.Show()
 Check (!(Find SkyToggle).IsVisible) 'map only accessible through console'
 Click ConsoleOpen; Click SkyToggle
 Check ((Find SkyPicker).Items.Count -eq 4 -and (Find SkyPage).IsVisible) 'four source-backed records, forgotten row excluded'
 Check (!(Find SkyManage).IsVisible -and !(Find SkyReplay).IsEnabled) 'overview with no synthetic recall'
 $view.Width=440;$view.UpdateLayout();Check ([Windows.Controls.Grid]::GetRow((Find SkySide)) -eq 1 -and (Find SkyHost).ActualHeight -gt 55) 'small width retains visible map and stacked details'
 $view.Width=1040;$view.UpdateLayout();Check ([Windows.Controls.Grid]::GetColumn((Find SkySide)) -eq 1) 'wide layout shows side inspector'
 Pick '偏好';Check ((Find SkyEvidence).Text.Contains('我喜欢乌龙茶') -and (Find SkyManage).IsVisible) 'picked star shows source'
 $flags=[Reflection.BindingFlags]'Instance,NonPublic'
 $canvas=(Find SkyHost).Children[0]
 $star=(Find SkyPicker).SelectedItem
 $place=$star.GetType().GetField('Place',$flags).GetValue($star)
 function ProjectStar { $v=[object[]]::new(2);$v[0]=$place;$v[1]=[double]0;return $canvas.GetType().GetMethod('Project',$flags).Invoke($canvas,$v) }
 $origin=ProjectStar
 $canvas.GetType().GetMethod('Rotate',$flags).Invoke($canvas,@([Windows.Vector]::new(28,17)))
 Check ((ProjectStar) -ne $origin) 'orbit changes three-dimensional projection'
 $wheel=[Windows.Input.MouseWheelEventArgs]::new([Windows.Input.Mouse]::PrimaryDevice,0,120)
 $wheel.RoutedEvent=[Windows.UIElement]::MouseWheelEvent
 $before=ProjectStar;$canvas.RaiseEvent($wheel);Check ((ProjectStar) -ne $before) 'mouse wheel zooms the projected point'
 $canvas.GetType().GetMethod('ResetCamera',$flags).Invoke($canvas,@())
 Check ((ProjectStar) -eq $origin) 'reset restores exact camera projection'
 $pref=(Find SkyPicker).SelectedItem;$recent=@((Find SkyPicker).Items|Where-Object {$_.ToString().StartsWith('近期')})[0]
 Check ($pref.GetType().GetMethod('Link',$flags).Invoke($pref,@($recent.psobject.BaseObject)) -eq 2) 'two records from one utterance have evidence edge'
 (Find SkySearch).Text='七弦';Check ((Find SkyPicker).Items.Count -eq 1) 'search matches summary'
 (Find SkyFilter).SelectedIndex=4;Check ((Find SkyPicker).Items.Count -eq 0) 'filter and search intersect'
 Click SkyReset;Check ((Find SkyPicker).Items.Count -eq 4) 'overview resets filters'
 $historyField=$controller.GetType().GetProperty('history',$flags);$live=$historyField.GetValue($controller)
 $settings=[WhaleChat.ModelSettings]::new()
 $hits=[Collections.Generic.List[WhaleChat.Message]]::new();$hits.Add($live[2]);$hits.Add($live[4])
 $settings.GetType().GetProperty('SemanticHits',$flags).SetValue($settings,$hits)
 $argsForBody=[object[]]::new(4);$argsForBody[0]=$settings;$argsForBody[1]='我上次学的是哪种七弦乐器';$argsForBody[2]=$live;$argsForBody[3]=$false
 $body=[WhaleChat.ChatApi].GetMethod('Payload',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,$argsForBody)
 $archive=$settings.GetType().GetProperty('SentArchive',$flags).GetValue($settings)
 Check ($archive.Count -eq 1 -and $archive[0] -eq $live[2] -and $body.Contains('相关往事')) 'trace follows the payload after exclusion'
 $trace=[object[]]::new(2);$trace[0]=$archive;$trace[1]=$settings.GetType().GetProperty('SentPreferences',$flags).GetValue($settings)
 $controller.GetType().GetMethod('CaptureSkyRecall',$flags).Invoke($controller,$trace)
 Pick '古琴'; Check ((Find SkyEvidence).Text.Contains('上次在线回复附带') -and (Find SkyReplay).IsEnabled) 'payload inclusion enables pulse'
 Click SkyReplay;Check ($canvas.GetType().GetField('pulse',$flags).GetValue($canvas).IsEnabled) 'replay starts animation for included records'
 Click SkyManage;Check ((Find RecordValue).Text.Contains('七弦') -and (Find RecordSource).Text.Contains('琴课结束')) 'opens correct edit target and source'
 (Find RecordValue).Text='学了新曲子';Click RecordSave;Click SkyToggle;Pick '古琴'
 Check ((Find SkyDescription).Text -eq '学了新曲子' -and !(Find SkyEvidence).Text.Contains('上次在线回复附带')) 'corrected value replaces star and old trace'
 Click SkyManage;Click RecordForget;Click RecordForget;Click SkyToggle
 Check ((Find SkyPicker).Items.Count -eq 3) 'forget removes star and edges'
 Click ChatNav;Check (!(Find SkyPage).IsVisible -and (Find Draft).IsVisible) 'return to chat'
}finally{if($view){$view.Close()};if([IO.Directory]::Exists($dir)){[IO.Directory]::Delete($dir,$true)}}
