param([string]$Label='baseline',[string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$dir=Join-Path $PWD ('build\own-visual-'+[guid]::NewGuid().ToString('N'));$null=New-Item -ItemType Directory $dir
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
$rows=[Collections.Generic.List[WhaleChat.Message]]::new();$card=[WhaleChat.PersonaCard]::new()
foreach($i in 1..2) {
 $u=[WhaleChat.Message]::new($true,"阅读：A《窗边随笔》：生活细节与层次$i；B《荒岛追踪》：快速冲突。你会选哪本？我喜欢B。")
 $u.When=[datetime]::UtcNow.AddDays(-3+$i);$decision=[WhaleChat.OwnTaste]::Choose($u.Text,$rows,$card)
 $a=[WhaleChat.Message]::new($false,'我自己想先选《窗边随笔》。');$a.When=$u.When
 [WhaleChat.OwnTaste]::Record($u,$a,$decision,$rows);$rows.Add($u);$rows.Add($a)
}
$store.Save($rows)
$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false;$w.Height=800
function Click($name){$w.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
try {
 $w.Show();Click ConsoleOpen;Click NearToggle
 $nearObject=$chat.GetType().GetField('near','Instance,NonPublic').GetValue($chat);$near=$nearObject.GetType().GetProperty('View',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($nearObject)
 $tabs=$near.FindName('CharacterTabs');$tabs.SelectedIndex=3
 $portrait=$near.FindName('SelfPortrait');if($portrait.Children.Count -gt 0){$expand=@($portrait.Children[0].Content.Children|Where-Object {$_ -is [Windows.Controls.Expander]});if($expand.Count){$expand[0].IsExpanded=$true}}
 foreach($width in @(1060,440)) {
  $w.Width=$width;$w.UpdateLayout();$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$w.UpdateLayout()
  $visual=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$w.ActualWidth,[int]$w.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32);$visual.Render($w)
  $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($visual))
  $path=Join-Path $PWD ("build\Stage2-"+$Label+"-"+$width+'.png');$stream=[IO.File]::Create($path);try{$encoder.Save($stream)}finally{$stream.Dispose()}
  Write-Host $path
 }
} finally {$w.Close()}
