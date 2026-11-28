param([switch]$Online,[string]$Binary='build/WhaleChat.PowerShell.dll',[string]$Report)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root $Binary)
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$static=[Reflection.BindingFlags]'NonPublic,Static'
$ref=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.PhotoReference')
$dir=Join-Path $root ('build/tone-'+[guid]::NewGuid().ToString('N'))
$traces=[Collections.Generic.List[object]]::new()
function OpenChat {
 $script:store=[WhaleChat.ChatStore]::new($path)
 if(!(Test-Path $store.CardPath)){
  $card=[WhaleChat.WhalePersona]::Apply([WhaleChat.CompanionProfiles]::Read($store.CardPath))
  $null=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'test-preset')
 }
 $script:api=[G3Api]::new()
 $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new())
 $script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
 if($Online){
  $settings=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat/model-settings.json'))
  if(!$settings.Enabled -or $settings.BaseUrl.TrimEnd('/') -notin @('https://api.deepseek.com','https://api.deepseek.com/v1')){throw 'Official provider unavailable'}
  $api.Live=$true;$chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
 }
}
function Talk($line){
 $before=$store.Load().Count;$calls=$api.Calls
 Say $line $false
 $watch=[Diagnostics.Stopwatch]::StartNew()
 while($chat.GetType().GetField('request',$flags).GetValue($chat) -and $watch.Elapsed.TotalSeconds -lt 90){Start-Sleep -Milliseconds 50;Pump}
 $data=$store.Load()
 if($data.Count -lt $before+2 -or $data[-2].Text -cne $line){throw ('Turn not saved: '+$line+' '+$w.FindName('Issue').Text)}
 $reply=$data[-1]
 $traces.Add([ordered]@{group=$group;input=$line;reply=$reply.Text;action=$data[-2].PhotoChange.Action;modelCalls=$api.Calls-$calls})
 if($reply.Proposal){throw 'Unexpected growth proposal'}
 return $reply.Text
}
function Mask{
 $data=$store.Load();$source=$data|Where-Object MessageId -eq $sourceId
 -join @(0,1|ForEach-Object {[int]$ref.GetMethod('Held',$static).Invoke($null,@($data,$source.PSObject.BaseObject,[int]$_,[datetime]::UtcNow))})
}
function Picture($color){
 $bmp=[Windows.Media.Imaging.WriteableBitmap]::new(2,2,96,96,[Windows.Media.PixelFormats]::Bgra32,$null)
 $bmp.WritePixels([Windows.Int32Rect]::new(0,0,2,2),[byte[]](@(10,$color,80,255)*4),8,0)
 $enc=[Windows.Media.Imaging.PngBitmapEncoder]::new();$enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp));$ms=[IO.MemoryStream]::new()
 try{$enc.Save($ms);[Convert]::ToBase64String($ms.ToArray())}finally{$ms.Dispose()}
}
$group='tone';$path=Join-Path $dir 'tone/conversation.json';OpenChat
try{
 $before=(Get-FileHash $store.CardPath).Hash
 $nick=Talk '蓝色大肥鱼';$again=Talk '蓝色大肥鱼'
 Check ($nick -cne $again -and $again -notmatch '流线型|尾巴') 'nickname response varies'
 $tease=Talk '大肥鱼，你又在摸鱼了吧？'
 Check ($tease.Length -gt 0 -and $tease -cne $nick) 'playful sentence gets its own reply'
 $listen=Talk '大肥鱼，我脑子里有点乱，先听我讲完。'
 Check ($listen -notmatch '[？?]|白米饭|流线型|你应该' -and $listen.Length -lt 100) 'explicit listening request gets space'
 $help=Talk '大肥鱼，程序又闪退了，帮我看看。'
 Check ($help -match '报错|错误|日志|提示|系统|软件|程序|闪退' -and $help -notmatch '我去吃饭|流线型|已经修好|关.{0,5}(杀毒|防护)|管理员身份|重装') 'help turn addresses the failure'
 $end=Talk '大肥鱼，我自己修好了，谢谢。'
 Check ($end -notmatch '把原文|发.*日志|[？?]|我帮你修好') 'user-confirmed resolution closes the topic'
 $correction=Talk '你误会我了，我的意思是周六见。'
 Check ($correction -match '周六|星期六' -and $correction -notmatch '哪一点|重新说') 'concrete correction is acknowledged'
 $soft=Talk '小鲸鱼，先让我把话说完，好吗？'
 Check ($soft.Length -lt 100 -and $soft -notmatch '[？?]|你应该') 'second phrasing leaves space'
 $fix=Talk '我说的是周日见。'
 Check ($fix -match '周日|星期日|星期天' -and $fix -notmatch '重新说|哪一点') 'later correction uses the new detail'
 Check ((Get-FileHash $store.CardPath).Hash -eq $before) 'profile unchanged'
}finally{$w.Close()}
if(!$Online){
 $images=@((Picture 23),(Picture 190))
 foreach($flip in 0,1){
  $group='photo-'+$flip;$path=Join-Path $dir ($group+'/conversation.json');OpenChat
  try{
   $labels=@('窗边的雨夜光影','门口的红砖墙');$attachment=[string[]]@($images[$flip],$images[1-$flip])
   $chat.GetType().GetMethod('SetPhotos',$flags).Invoke($chat,(,$attachment))
   $null=Talk ('左边是'+$labels[$flip]+'，右边是'+$labels[1-$flip]+'。');$sourceId=$store.Load()[-2].MessageId
   $null=Talk '我个人更喜欢门口那张，红砖颜色合我胃口。'
   $null=Talk '窗边那张先别点评。';$expected=@('10','01')[$flip];Check ((Mask) -eq $expected) 'only requested side is held'
   $null=Talk '我去烧水了。';$w.Close()
   # Advance this synthetic save to the previous day without changing production clocks.
   $raw=[IO.File]::ReadAllText($path)
   $raw=[regex]::Replace($raw,'Date\((\d+)',{param($m)'Date('+([long]$m.Groups[1].Value-86400000)})
   [IO.File]::WriteAllText($path,$raw,[Text.UTF8Encoding]::new($false))
   OpenChat;Check ($store.Load()[0].When.ToLocalTime().Date -lt [datetime]::Today -and (Mask) -eq $expected) 'reopened previous-day save retains the specific hold'
   $mention=if($flip){'大肥鱼，你又认错了，我说的是窗边那张。'}else{'窗边那张，你还记得吗？'}
   $focused=Talk $mention;Check ($store.Load()[-2].PhotoChange.Action -eq 'focus' -and $focused.Contains('先不点评') -and !$focused.Contains('喜欢')) 'recognition gives no review'
   $ask=if($flip){'这两张，你自己会选哪一张？'}else{'现在呢，你喜欢哪张？'}
   $pick=Talk $ask;Check ($pick.Contains('窗边') -and $pick.Contains('光影') -and $pick.Contains('我更喜欢') -and (Mask) -eq $expected) 'explicit invitation gives grounded one-turn preference'
   $null=Talk '门口那张先别点评。';$null=Talk '我说的是窗边那张。';$blocked=Talk $ask
   Check ((Mask) -eq '11' -and !$blocked.Contains('我更喜欢') -and $blocked.Contains('暂停')) 'a second hold survives the invitation'
   $null=Talk '我说的是柜台那张。';Check ($store.Load()[-2].PhotoChange.Action -eq 'ask-focus') 'unknown reference asks for clarification'
   $null=Talk '就是门口那张。';Check ($store.Load()[-2].PhotoChange.Action -eq 'focus' -and (Mask) -eq '11') 'clarification changes no permissions'
   $chat.GetType().GetMethod('SetPhotos',$flags).Invoke($chat,(,$attachment))
   $null=Talk '左边是窗边的蓝杯，右边是窗边的绿杯。'
   $null=Talk '我说的是窗边那张。'
   Check ($store.Load()[-2].PhotoChange.Action -eq 'ask-focus' -and $store.Load()[-2].PhotoChange.Keys.Count -eq 3) 'shared detail across uploads asks before choosing'
   $null=Talk '就是绿杯那张。';$unsure=Talk '换你来选，你更喜欢哪张？'
   Check ($unsure.Contains('拿不准') -and (Mask) -eq '11') 'tie admits uncertainty and previous batch stays held'
   $card=[WhaleChat.CompanionProfiles]::Read($store.CardPath);Check (!$card.Deep.Learning.Enabled -and $card.Deep.Learning.LockedDimensions.Count -eq 4) 'default growth settings preserved'
  }finally{if($w.IsVisible){$w.Close()}}
 }
}
$mode=if($Online){'Online'}else{'Local'}
if(!$Report){$Report='CompanionTone-'+$mode+'.json'}
[ordered]@{mode=$mode;binary=(Get-FileHash (Join-Path $root $Binary)).Hash;traces=$traces.ToArray()}|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 (Join-Path (Join-Path $root 'build') $Report)
