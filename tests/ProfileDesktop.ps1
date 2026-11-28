param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$assembly=(Resolve-Path $AssemblyPath).Path
$null=[Reflection.Assembly]::LoadFrom($assembly)
Add-Type -ReferencedAssemblies $assembly,System.Core -TypeDefinition @'
using System;using System.Collections.Generic;using System.Reflection;using System.Threading;using System.Threading.Tasks;using WhaleChat;
public class ProfilePayloadApi:IChatApi {
 public string Body;
 public Task<string> CompleteAsync(ModelSettings s,string text,List<Message> rows,CancellationToken token){
  Body=(string)typeof(ChatApi).GetMethod("Payload",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{s,text,rows,false});
  return Task.FromResult("我们慢慢聊今天的安排。");
 }
}
public class ProfileOffline:ILocalVectors {public bool Installed{get{return false;}}public Task<float[][]> Encode(string[] x,CancellationToken t){throw new Exception("network forbidden");}public void Dispose(){}}
'@
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$dir=Join-Path $PWD ('build\g1-desktop-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
$api=[ProfilePayloadApi]::new()
$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[ProfileOffline]::new())
$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false;$w.Height=800
function Check($ok,$label){if(!$ok){throw ('FAIL: '+$label)};Write-Host ('PASS: '+$label)}
function Click($window,$name){$window.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
function Say($text){$w.FindName('Draft').Text=$text;Click $w Send;$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)}
function Pump{$w.UpdateLayout();$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$w.UpdateLayout()}
function Capture($name){
 Pump
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$w.ActualWidth,[int]$w.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($w)
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
 $stream=[IO.File]::Create((Join-Path $PWD ('build\G1-'+$name+'.png')));try{$encoder.Save($stream)}finally{$stream.Dispose()}
}
try{
 $w.Show();Click $w ConsoleOpen;Click $w NearToggle
 $editor=$chat.GetType().GetField('near',$flags).GetValue($chat)
 $near=$editor.GetType().GetProperty('View',$flags).GetValue($editor,$null)
 $tabs=$near.FindName('CharacterTabs');$tabs.SelectedIndex=5
 Check ($near.FindName('ProfileAge').Text -eq '' -and $near.FindName('ProfileAppearance').Text -eq '' -and ![IO.File]::Exists($store.CardPath)) 'opening editor invents no age or appearance and creates no profile file'
 $near.FindName('ProfileName').Text='鲸鱼娘';$near.FindName('ProfileAge').Text='24';$near.FindName('ProfileAppearance').Text='银灰色长发';$near.FindName('ProfileValues').Text='坦率与尊重';$near.FindName('LockExploration').IsChecked=$false
 Click $near SaveCard
 $saved=[WhaleChat.CompanionProfiles]::Read($store.CardPath)
 Check ($saved.Deep.Age -eq 24 -and $saved.Deep.Name -eq '鲸鱼娘' -and $saved.ProfileVersion -eq 1) 'desktop save persists identity and revision together'
 Check (!$saved.Deep.Learning.Enabled -and $saved.Deep.Learning.LockedDimensions -notcontains 'exploration') 'unlocking a future dimension does not activate automatic growth'
 $session=$chat.GetType().GetField('session',$flags).GetValue($chat)
 $detached=$session.ReadProfile();$detached.Deep.Name='改变副本'
 Check ($session.ReadProfile().Deep.Name -eq '鲸鱼娘') 'session profile readers receive an independent copy'
 $external=[WhaleChat.CompanionProfiles]::Copy($saved);$external.Deep.Name='远灯'
 $null=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$external,$saved.ProfileRevisionId,'external-save')
 $near.FindName('ProfileName').Text='旧窗口输入';Click $near SaveCard
 Check ($near.FindName('CardStatus').Text.Contains('其他位置更新') -and $near.FindName('ProfileName').Text -eq '旧窗口输入' -and [WhaleChat.CompanionProfiles]::Read($store.CardPath).Deep.Name -eq '远灯') 'stale editor reports conflict and keeps unsaved input'
 Click $near ReloadCard
 Check ($near.FindName('ProfileName').Text -eq '远灯' -and $session.ReadProfile().ProfileVersion -eq 2) 'explicit reload updates form and active session together'
 $near.FindName('ProfileAge').Text='27'
 $locked=[IO.File]::Open($store.CardPath,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
 try{Click $near SaveCard}finally{$locked.Dispose()}
 Check ($near.FindName('CardStatus').Text.StartsWith('人格卡未保存：') -and $near.FindName('ProfileAge').Text -eq '27' -and $session.ReadProfile().Deep.Age -eq 24) 'write failure retains draft and active old age without reporting success'
 Click $near SaveCard
 Check ($session.ReadProfile().Deep.Age -eq 27 -and $session.ReadProfile().ProfileVersion -eq 3) 'desktop retry publishes the new age after durable success'
 $near.FindName('ProfileAge').Text='bad';Click $near SaveCard
 Check ($session.ReadProfile().ProfileVersion -eq 3 -and $near.FindName('CardStatus').Text.Contains('整数')) 'invalid desktop age cannot create a revision'
 Click $near ReloadCard
 foreach($width in @(1060,440)){
  $w.Width=$width;Pump
  $scroll=$tabs.Items[5].Content;$scroll.ScrollToTop();Capture ('profile-top-'+$width)
  Check ($near.FindName('ProfileName').ActualWidth -gt 150 -and $near.FindName('ProfileAge').IsTabStop) ('profile input is laid out and keyboard reachable at '+$width)
  $near.FindName('ProfileHistory').Parent.IsExpanded=$true;$scroll.ScrollToBottom();Capture ('profile-history-'+$width)
  Check ($near.FindName('SaveCard').IsVisible -and $near.FindName('ProfileHistory').Children.Count -eq 5) ('save controls and distinct manual history are available at '+$width)
 }
 Click $w ChatNav
 Say '你是谁'
 Check ($store.Load()[-1].Text.Contains('我是 AI') -and $store.Load()[-1].Text.Contains('远灯')) 'actual local identity answer preserves AI fact and current configured name'
 Say '你几岁'
 Check ($store.Load()[-1].Text.Contains('27') -and $store.Load()[-1].Text.Contains('角色年龄')) 'actual age answer is explicitly a fixed role setting'
 Say '你长什么样'
 Check ($store.Load()[-1].Text.Contains('银灰色长发')) 'actual local appearance answer uses current setting'
 $settings=[WhaleChat.ModelSettings]::new().Change('https://fixture.invalid','fixture','local-fixture-only',$true)
 $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
 Say '聊一聊今天的安排'
 $payload=$api.Body|ConvertFrom-Json
 $system=$payload.messages[0].content
 Check ($system.Contains([WhaleChat.CompanionProfiles]::IdentityContract) -and $system.Contains('银灰色长发') -and $system.Contains('远灯') -and $system.Contains('27')) 'production request contains protected AI instruction and current deep settings'
 Check ($system.Contains('未设定') -and $system.Contains('自动成长尚未开启')) 'production request does not claim unimplemented growth or invent unset fields'
 Check (@($store.Load()|Where-Object {[WhaleChat.MessageScope]::Effective($_) -ne 'companion'}).Count -eq 0) 'new ordinary desktop turns have explicit companion scope'
}finally{$w.Close()}
Write-Host ('FIXTURE_DIR='+$dir)
