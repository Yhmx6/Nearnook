param([string]$AssemblyPath='build\WhaleChat.Fixture.dll',[switch]$AgencyChecks)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$dir=Join-Path $PWD ('build\life-visual-'+[guid]::NewGuid().ToString('N'));$null=New-Item -ItemType Directory $dir
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'));$fixture=[WhaleChat.ChatStore]::new((Join-Path $PWD 'build\Stage6-Fixtures\case-10.json'));$store.Save($fixture.Load())
if($AgencyChecks){
 Add-Type -ReferencedAssemblies (Resolve-Path $AssemblyPath).Path,System.Core -TypeDefinition @'
using System;using System.Collections.Generic;using System.Reflection;using System.Threading;using System.Threading.Tasks;using WhaleChat;
public class AgencyPayloadApi:IChatApi {
 public string Body;
 public Task<string> CompleteAsync(ModelSettings s,string text,List<Message> rows,CancellationToken token){
  Body=(string)typeof(ChatApi).GetMethod("Payload",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{s,text,rows,false});
  return Task.FromResult("我保存了那一页，之后可以再看看。");
 }
}
public class AgencyOffline:ILocalVectors {public bool Installed{get{return false;}}public Task<float[][]> Encode(string[] x,CancellationToken t){throw new Exception("network forbidden");}public void Dispose(){}}
'@
 $api=[AgencyPayloadApi]::new();$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[AgencyOffline]::new())
}else{$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new())}
$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false;$w.Height=800
function Click($name){$w.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
function Check($ok,$name){if(!$ok){throw "FAIL: $name"};Write-Host "PASS: $name"}
function Capture($window,$name){
 $window.UpdateLayout();$window.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$window.UpdateLayout()
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$window.ActualWidth,[int]$window.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($window)
 $prefix=if($AgencyChecks){'Agency'}else{'Stage45'}
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap));$file=Join-Path $PWD ('build\'+$prefix+'-'+$name+'.png');$stream=[IO.File]::Create($file);try{$encoder.Save($stream)}finally{$stream.Dispose()}
}
try{
 $w.Show();$session=$chat.GetType().GetField('session',$flags).GetValue($chat);$now=[datetime]::UtcNow.AddMinutes(-2);$session.Touch($now.AddMinutes(-4));$tick=$chat.GetType().GetMethod('CheckFollowUp',$flags)
 foreach($second in 0,3,6,9,12,15,18){$null=$tick.Invoke($chat,@($now.AddSeconds($second),$true))}
 Check (@($store.Load()|Where-Object JournalLink).Count -eq 1) 'desktop timer produces one real journal link'
 if($AgencyChecks){
  $w.FindName('Draft').Text='你现在在乎什么';Click Send
  Check ($store.Load()[-1].Text.Contains('实际结果') -and $store.Load()[-1].Text.Contains('下一步')) 'actual chat explains goal, feeling, result and next step'
  $settings=[WhaleChat.ModelSettings]::new().Change('https://fixture.invalid','fixture','local-fixture-only',$true)
  $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
  $w.FindName('Draft').Text='聊一聊今天的安排';Click Send
  $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
  Check ($api.Body -and $api.Body.Contains('个人目标与行动经历') -and $api.Body.Contains('实际结果')) 'production model payload includes grounded goal and experience context'
  $modelReply=$store.Load()[-1];$goalRow=@($store.Load()|Where-Object Goal)[0]
  Check ($modelReply.ContextSources -contains [WhaleChat.IdentityLedger]::Reference($goalRow)) 'model response records its goal dependency'
 }
 Click ConsoleOpen;Click NearToggle
 $nearObject=$chat.GetType().GetField('near',$flags).GetValue($chat);$near=$nearObject.GetType().GetProperty('View',$flags).GetValue($nearObject);$tabs=$near.FindName('CharacterTabs')
 foreach($width in @(1060,440)){
  $w.Width=$width;$tabs.SelectedIndex=7;Capture $w ('journal-'+$width)
  $tabs.SelectedIndex=8;Capture $w ('reflection-'+$width)
  if($AgencyChecks){
   $goalView=@($near.FindName('ReflectionNotes').Children|Where-Object {$_ -is [Windows.Controls.Expander] -and $_.Header -like '个人目标*'})[0]
   Check ($null -ne $goalView -and $goalView.Content.Text.Contains('留下的认识')) ('reflection panel exposes actual goal learning at '+$width)
   $goalView.IsExpanded=$true;$near.FindName('ReflectionNotes').UpdateLayout();$goalView.BringIntoView();Capture $w ('goal-'+$width)
  }
 }
 Check ($near.FindName('ReflectionNotes').Children.Count -gt 1) 'reflection page displays generated evidence-based notes'
 $tabs.SelectedIndex=7
 $items=@($near.FindName('JournalPages').Children|Where-Object {$_ -is [Windows.Controls.StackPanel]})
 $open=@($items[0].Children|Where-Object {$_ -is [Windows.Controls.Button]})[0]
 Check ($open.Content -eq '打开这一页') 'saved page has an open control'
 $open.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));$page=@($w.OwnedWindows|Where-Object Title -eq '鲸鱼娘 · 照片手记')[0]
 Check ($null -ne $page) 'opening page creates a readable photo-and-caption window'
 $page.Width=440;Capture $page 'page-440'
 if($AgencyChecks){
  $goalView=@($page.Content.Content.Children|Where-Object {$_ -is [Windows.Controls.Expander]})[0];$goalView.IsExpanded=$true
  Check ($goalView.Content.Text.Contains('在意的事') -and $goalView.Content.Text.Contains('现在的做事判断')) 'journal opens the complete causal explanation'
  $goalView.BringIntoView();Capture $page 'goal-page-440'
 }
 $content=$page.Content.Content;$remove=@($content.Children|Where-Object {$_ -is [Windows.Controls.Button]})[0]
 $remove.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Check ($remove.Content -like '确认*') 'photo withdrawal requires a second click'
 $remove.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
 Check ([WhaleChat.PhotoJournal]::Pages($store.Load()).Count -eq 0) 'confirmed withdrawal removes the page from current usable works'
 if($AgencyChecks){
  Check (@([WhaleChat.Agency]::Goals($store.Load())).Count -eq 0) 'desktop withdrawal removes the associated personal goal'
  Check (@($store.Load()|Where-Object MessageId -eq $modelReply.MessageId)[0].ContextBlocked) 'desktop withdrawal invalidates a real model reply based on that goal'
 }
 $page.Close();Click ChatNav;Click CharacterName
 $glance=$chat.GetType().GetField('near',$flags).GetValue($chat);$glanceView=$glance.GetType().GetProperty('View',$flags).GetValue($glance)
 Check ($glanceView.FindName('StatusJournal').Children.Count -gt 0) 'name-click status includes journal availability'
 $glanceView.Close()
}finally{$w.Close()}
