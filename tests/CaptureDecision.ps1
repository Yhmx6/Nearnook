param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$dir=Join-Path $PWD ('build\decision-visual-'+[guid]::NewGuid().ToString('N'));$null=New-Item -ItemType Directory $dir
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
$rows=[Collections.Generic.List[WhaleChat.Message]]::new();$source=[WhaleChat.Message]::new($true,'我们一起整理昨天分享的照片');$rows.Add($source);$store.Save($rows)
$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false;$w.Height=800
function Click($name){$w.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
try {
 $w.Show();Click ConsoleOpen;Click NearToggle
 $session=$chat.GetType().GetField('session',$flags).GetValue($chat)
 $session.OfferActivity('visual-local',$source.MessageId,'整理一张已分享照片的手记草稿','雾景',$null,$false)
 $decision=$session.Tick([datetime]::UtcNow,[WhaleChat.AttentionSnapshot]::new())
 $nearObject=$chat.GetType().GetField('near',$flags).GetValue($chat);$near=$nearObject.GetType().GetProperty('View',$flags).GetValue($nearObject)
 $nearObject.GetType().GetMethod('SetDecision',$flags).Invoke($nearObject,@($decision,$session.Trace()))
 $near.FindName('CharacterTabs').SelectedIndex=6
 foreach($width in @(1060,440)) {
  $w.Width=$width;$w.UpdateLayout();$panel=$near.FindName('DecisionSummary');$panel.BringIntoView()
  $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$w.UpdateLayout()
  $visual=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$w.ActualWidth,[int]$w.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32);$visual.Render($w)
  $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($visual))
  $path=Join-Path $PWD ('build\Stage3-decision-'+$width+'.png');$stream=[IO.File]::Create($path);try{$encoder.Save($stream)}finally{$stream.Dispose()};Write-Host $path
 }
}finally{$w.Close()}
