param([switch]$Provider)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root 'build/WhaleChat.PowerShell.dll')
$flags=[Reflection.BindingFlags]'NonPublic,Instance';$static=[Reflection.BindingFlags]'Static,NonPublic'
$mode=if($Provider){'Provider'}else{'Fixture'}
$dir=Join-Path $root ('build/photo-ref-vision-'+[guid]::NewGuid().ToString('N'))
function Shape($round){
 $v=[Windows.Media.DrawingVisual]::new();$ctx=$v.RenderOpen()
 $ctx.DrawRectangle([Windows.Media.Brushes]::White,$null,[Windows.Rect]::new(0,0,224,224))
 if($round){$ctx.DrawEllipse([Windows.Media.Brushes]::Purple,$null,[Windows.Point]::new(112,112),76,76)}
 else{$geo=[Windows.Media.Geometry]::Parse('M112,24 L202,190 L22,190 Z');$ctx.DrawGeometry([Windows.Media.Brushes]::Gold,$null,$geo)}
 $ctx.Close();$bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(224,224,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bmp.Render($v)
 $enc=[Windows.Media.Imaging.JpegBitmapEncoder]::new();$enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp));$ms=[IO.MemoryStream]::new()
 try{$enc.Save($ms);[Convert]::ToBase64String($ms.ToArray())}finally{$ms.Dispose()}
}
function WaitTurn{$watch=[Diagnostics.Stopwatch]::StartNew();while($chat.GetType().GetField('request',$flags).GetValue($chat) -and $watch.Elapsed.TotalSeconds -lt 90){Start-Sleep -Milliseconds 80;Pump}}
if(!$Provider){
 Add-Type -ReferencedAssemblies $dll,System.Core,System.Net.Http -TypeDefinition @'
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WhaleChat;
public class RefVisionApi:IChatApi {
 public int Calls=0; public string Reply;
 public Task<string> CompleteAsync(ModelSettings s,string text,List<Message> rows,CancellationToken ct){Calls++;return Task.FromResult(Reply);}
}
'@
}
$images=@((Shape $false),(Shape $true));$results=@()
foreach($flip in 0,1){
 $store=[WhaleChat.ChatStore]::new((Join-Path $dir ($flip.ToString()+'/conversation.json')))
 if($Provider){
  $settings=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat/model-settings.json'))
  if(!$settings.Enabled -or $settings.BaseUrl.TrimEnd('/') -ne 'https://api.deepseek.com'){throw 'Official configured provider unavailable'}
  $api=[G3Api]::new();$api.Live=$true
 }else{
  $settings=[WhaleChat.ModelSettings]::new().Change('https://api.deepseek.com','deepseek-v4-flash','synthetic-only',$true)
  $api=[RefVisionApi]::new();$labels=@('白底黄色三角形','白底紫色圆形');$api.Reply=(@{whale_reply='看到了这两种形状。';photo_descriptions=@($labels[$flip],$labels[1-$flip])}|ConvertTo-Json -Compress)
 }
 $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new());$w=$chat.View
 try{
  $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false
  [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
  $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
  $chat.GetType().GetMethod('SetPhotos',$flags).Invoke($chat,(,[string[]]@($images[$flip],$images[1-$flip])))
  Say '帮我看看这两张图，各说一句颜色和形状就好。' $false;WaitTurn
  $source=$store.Load()|Where-Object {$_.Mine -and $_.PhotoPreviews}|Select-Object -Last 1
  if(!$source){throw ('Image reply not committed: '+$w.FindName('Issue').Text)}
  $labels=$source.PhotoDescriptions;Check ($labels.Length -eq 2 -and $labels[$flip].Contains('黄') -and $labels[1-$flip].Contains('紫')) 'two ground-truthed captions persisted in correct image order'
  $before=$api.Calls;Say '黄色那张，今天先别点评。' $false;WaitTurn
  $change=$store.Load()[-2].PhotoChange;Check ($change.Action -eq 'pause' -and $change.Keys[0].StartsWith($source.MessageId+':'+$flip+':')) 'spoken color plus a comma identifies the target'
  Say '我改主意了，黄色那张现在可以聊了。' $false;WaitTurn
  $undo=$store.Load()[-2].PhotoChange;Check ($undo.Action -eq 'resume' -and $undo.Keys[0] -eq $change.Keys[0] -and $api.Calls -eq $before) 'local pause and release need no additional image upload'
  $results+=[ordered]@{reversed=[bool]$flip;descriptions=$labels;modelCalls=$api.Calls;pauseIndex=$flip;releaseSameKey=$true}
 }finally{$w.Close()}
}
[ordered]@{mode=$mode;model=$settings.Model;binary=(Get-FileHash (Join-Path $root 'build/WhaleChat.PowerShell.dll')).Hash;results=$results}|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 (Join-Path $root ('build/PhotoReference-Vision-'+$mode+'.json'))
