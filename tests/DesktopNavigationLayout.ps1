param([string]$Binary='build/WhaleChat.PowerShell.dll',[string]$Tag='Release',[switch]$Baseline)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$bin=(Resolve-Path (Join-Path $root $Binary)).Path
$null=[Reflection.Assembly]::LoadFrom($bin)
$layoutRoot=if($env:WHALECHAT_TEST_ROOT){$env:WHALECHAT_TEST_ROOT}else{Join-Path $root 'build'}
$dir=Join-Path $layoutRoot ('navigation-layout-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'));$rows=$store.Load()
foreach($i in 1..36){
 $m=[WhaleChat.Message]::new($true,("上周一起整理的观察笔记，第 {0:D2} 页。" -f $i));$m.Branch=("观察笔记 {0:D2}" -f $i)
 $rows.Add($m);$rows.Add([WhaleChat.Message]::new($false,'我想把当天看到的颜色也记下来。'))
};
$hidden=[WhaleChat.Message]::new($true,'已撤回的依据');$hidden.Branch='只在旧记录里';$hidden.ContextBlocked=$true;$rows.Add($hidden)
$rows[1].Text='已撤回的转述';$rows[1].ContextBlocked=$true
$store.Save($rows)
$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-10000;$w.Top=-10000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false
$checks=[Collections.Generic.List[object]]::new()
function Check($v,$name){$checks.Add(@{name=$name;pass=[bool]$v});if(!$v){Write-Host "FAIL $name"}}
function Pump{$w.UpdateLayout();$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$w.UpdateLayout()}
function Click($window,$name){$window.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump}
function Shot($name,$scale){
 $v=$w.Content;$bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new([math]::Ceiling($v.ActualWidth*$scale),[math]::Ceiling($v.ActualHeight*$scale),96*$scale,96*$scale,[Windows.Media.PixelFormats]::Pbgra32)
 $bmp.Render($v);$enc=[Windows.Media.Imaging.PngBitmapEncoder]::new();$enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp));$stream=[IO.File]::Create((Join-Path $dir ($name+'.png')));try{$enc.Save($stream)}finally{$stream.Dispose()}
}
function OnScreen($element){
 if(!$element.IsVisible){return $false}
 $pt=$element.TranslatePoint([Windows.Point]::new(0,0),$w.Content)
 return $pt.X -ge -1 -and $pt.Y -ge -1 -and $pt.X+$element.ActualWidth -le $w.Content.ActualWidth+1 -and $pt.Y+$element.ActualHeight -le $w.Content.ActualHeight+1
}
try{
 $w.Width=440;$w.Height=650;$w.Show();Pump
 $device=[Windows.PresentationSource]::FromVisual($w).CompositionTarget.TransformToDevice.M11
 $w.FindName('Draft').Text='未发送的观察笔记'
 Check (((@('ChatNav','BooksNav','GrowthNav','ConsoleOpen') | Where-Object {OnScreen ($w.FindName($_))}).Count) -eq 4) '主导航包含聊天、手记、成长与控制台'
 Click $w IndexToggle;Check ($w.FindName('RecordIndex').IsVisible -and !$w.FindName('MainContent').IsVisible) '窄窗单独浏览记录'
 $w.FindName('IndexQuery').Text='观察笔记，第 01 页';Pump
 $hits=$w.FindName('IndexRows');Check ($hits.Children.Count -eq 1 -and $hits.Children[0] -is [Windows.Controls.Button]) '中栏按原话找到对应记录'
 $hits.Children[0].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump
 Check ($w.FindName('MainContent').IsVisible -and !$w.FindName('RecordIndex').IsVisible -and $w.FindName('Draft').Text -eq '未发送的观察笔记') '从结果回到原话且保留草稿'
 $w.Width=1060;Pump;Check ($w.FindName('RecordIndex').IsVisible -and $w.FindName('MainContent').IsVisible) '宽窗默认显示三栏'
 $w.FindName('IndexQuery').Text='已撤回';Pump;Check ($w.FindName('IndexRows').Children[0].Text -eq '没有找到相关记录') '撤回来源不进入索引'
 $w.FindName('IndexQuery').Clear();Pump;Shot 'wechat-wide' 1
 Click $w GrowthNav;Check ($w.FindName('RolePage').IsVisible) '成长入口打开角色配置区'
 Click $w ChatNav;$w.Width=440;Pump
 Check (OnScreen $w.FindName('PersonalBooksOpen')) '聊天可打开相册日记'
 Pump;Shot 'chat-compact' 1
 if(!$Baseline){
  Click $w PersonalBooksOpen;$book=$w.OwnedWindows|Where-Object Title -eq '鲸鱼娘的相册与日记'|Select-Object -First 1
  Check ($book.IsVisible -and $book.ActualWidth -le $w.ActualWidth+1 -and $book.ActualHeight -le $w.ActualHeight+1) '从窄窗聊天打开相册日记适配当前窗口'
  $book.Close();Click $w CharacterName
  $status=$w.OwnedWindows|Where-Object Title -eq '鲸鱼娘 · 近况'|Select-Object -First 1
  Check ($status.IsVisible -and $status.ActualWidth -le $w.ActualWidth+1 -and !$status.FindName('SectionPicker').IsVisible -and !$status.FindName('SaveCard').IsVisible) '只读近况在窄窗隐藏管理入口'
  $status.Close()
 }
 Click $w ConsoleOpen;Click $w NearToggle
 $near=$chat.GetType().GetField('near','NonPublic,Instance').GetValue($chat)
 $view=$near.GetType().GetProperty('View',[Reflection.BindingFlags]'NonPublic,Instance').GetValue($near,$null)
 foreach($size in @(@(440,620,1.5),@(1060,735,1),@(440,470,2))){
  $width,$height,$scale=$size;$w.Width=$width;$w.Height=$height;Pump
  $graph=$view.FindName('Graph');$summary=$view.FindName('OverviewMood');$picker=$view.FindName('SectionPicker')
  $textWidth=$summary.ActualWidth;$count=$near.GetType().GetField('graphNodes','NonPublic,Instance').GetValue($near).Count
  Check ($count -ge 37) "全量人格分支 $width/$height"
  if($width -eq 440){
   Check ($textWidth -ge 250) "单列内容宽度 $width/$height 实测 $textWidth"
   Check ($picker -and (OnScreen $picker)) "窄窗分区切换器可达 $width/$height"
  }else{Check ($summary.TranslatePoint([Windows.Point]::new(0,0),$w.Content).X -lt $graph.TranslatePoint([Windows.Point]::new(0,0),$w.Content).X) '宽窗总览与人格树并列'}
  Shot ("role-"+$width+'x'+$height) $scale
  if(!$Baseline -and $width -eq 440){
   $tabs=$view.FindName('CharacterTabs')
   foreach($index in 0..($tabs.Items.Count-1)){$picker.SelectedIndex=$index;Pump;Check ($tabs.SelectedIndex -eq $index -and $tabs.SelectedContent.IsVisible) ("可切换到"+$tabs.SelectedItem.Header+" "+$height)}
   $picker.SelectedIndex=0;Pump
   $outer=$view.FindName('OverviewScroll');Click $view ExpandGraph
   $last=$near.GetType().GetField('graphNodes','NonPublic,Instance').GetValue($near)|Select-Object -Last 1
   $last.BringIntoView();Pump
   $evidence=($last.Content.Children|ForEach-Object Text) -join ' '
   Check ($evidence.Contains('第 01 页') -and !$evidence.Contains('已撤回的转述') -and $count -eq 37) "完整人格树可读来源并排除已撤回的依据 $height"
   $near.GetType().GetMethod('SetThinking',[Reflection.BindingFlags]'NonPublic,Instance').Invoke($near,@('合成显示回放','正在核对这次的观察笔记。'))
   $view.FindName('ThinkingOutput').BringIntoView();Pump
   Check ($view.FindName('ThinkingOutput').Text.Contains('观察笔记') -and (OnScreen $view.FindName('ThinkingOutput'))) "滚动到本轮输出 $height"
   $last.BringIntoView();Pump
   Check ($outer.ScrollableHeight -gt 0 -and $outer.VerticalOffset -gt 0 -and $last.IsExpanded) "展开后可滚到末枝 $height"
   Click $view CollapseGraph;$outer.ScrollToTop();Pump
  }
 }
 if(!$Baseline){
  foreach($scale in @(1.5,2.0)){
   # Match the client area in physical pixels while increasing the WPF layout scale.
   $w.Width=850/$device;$w.Height=900/$device
   $w.Content.LayoutTransform=[Windows.Media.ScaleTransform]::new($scale/$device,$scale/$device);Pump
   $shell=$w.Content
   $dock=[Windows.Controls.DockPanel]::GetDock($w.FindName('NavRail'))
   Check ($dock -eq 'Top' -and $shell.ActualWidth -lt 640 -and (OnScreen $view.FindName('SectionPicker'))) "等效显示缩放 $scale 的布局与入口"
  }
  $w.Content.ClearValue([Windows.FrameworkElement]::LayoutTransformProperty);Pump
 }
 Click $w ChatNav;Check ($w.FindName('Draft').Text -eq '未发送的观察笔记') '反复调整宽度并返回聊天仍保留草稿'
}finally{$w.Close()}
[ordered]@{binary=(Get-FileHash $bin).Hash;displayScale=$device;renderScales=@(1,1.5,2);images=$dir;checks=$checks.ToArray()}|ConvertTo-Json -Depth 6|Set-Content -Encoding UTF8 (Join-Path $layoutRoot ("DesktopNavigation-"+$Tag+".json"))
Write-Host $dir;Write-Host ($checks.Count.ToString()+' checks')
if(@($checks|Where-Object {!$_.pass}).Count){exit 1}
