param([string]$Binary='build/WhaleChat.PowerShell.dll',[switch]$Baseline,[switch]$Fresh)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$binaryPath=(Resolve-Path -LiteralPath (Join-Path $root $Binary)).Path
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $binaryPath
$testedHash=(Get-FileHash ([WhaleChat.ChatStore].Assembly.Location)).Hash
if($testedHash -cne (Get-FileHash $binaryPath).Hash){throw 'Loaded assembly differs from replay target'}
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$static=[Reflection.BindingFlags]'NonPublic,Static'
$ref=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.PhotoReference')
$dir=Join-Path $root ('build/cross-pair-'+[guid]::NewGuid().ToString('N'))
$capture=Get-Content (Join-Path $root 'build/RealScenes-Capture-Release.json') -Encoding utf8 -Raw|ConvertFrom-Json
$trace=[Collections.Generic.List[object]]::new()
$checks=[Collections.Generic.List[object]]::new()
function Expect($ok,$why){
 $checks.Add([ordered]@{order=$order;profile=$profile;check=$why;passed=[bool]$ok})
 if(!$ok -and !$Baseline){throw ("$why : "+$trace[$trace.Count-1].reply)}
}
function OpenChat {
 $script:store=[WhaleChat.ChatStore]::new($path)
 if(!(Test-Path $store.CardPath)){
  $card=[WhaleChat.WhalePersona]::Apply([WhaleChat.CompanionProfiles]::Read($store.CardPath))
  # Counterfactual profiles distinguish real use of taste from a fixed favourite.
  if($profile -ne 2){
   $card.Interests=$card.Self=if($profile -eq 1){'我偏爱校车和街头的公交车，也喜欢蛋糕和自行车。'}else{'我偏爱猫头鹰、复古座钟和飞盘，也爱看拉花拿铁。'}
  }
  $null=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'isolated-test')
 }
 $script:api=[G3Api]::new()
 $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
}
function Talk($line){
 $before=$store.Load().Count;$calls=$api.Calls;Say $line $false
 $watch=[Diagnostics.Stopwatch]::StartNew()
 while($chat.GetType().GetField('request',$flags).GetValue($chat) -and $watch.Elapsed.TotalSeconds -lt 105){Start-Sleep -Milliseconds 60;Pump}
 $rows=$store.Load();if($rows.Count -lt $before+2 -or $rows[-2].Text -cne $line){throw ('turn did not commit '+$w.FindName('Issue').Text)}
 $u=$rows[-2];$answer=$rows[-1]
 $trace.Add([ordered]@{order=$order;profile=$profile;input=$line;reply=$answer.Text;action=$u.PhotoChange.Action;keys=$u.PhotoChange.Keys;other=$u.PhotoChange.OtherKeys;modelCalls=$api.Calls-$calls})
 if($answer.Proposal){throw 'unexpected learning proposal'}
 return $u.PhotoChange
}
function Same($event,$action,$ids){
 $expected=@($ids|ForEach-Object {$keys[[int]$_]}|Sort-Object)
 return $event.Action -ceq $action -and (($expected -join '|') -ceq (@($event.Keys|Sort-Object) -join '|'))
}
function Held($id){
 $rows=$store.Load();$bits=$keys[[int]$id].Split(':');$m=$rows|Where-Object MessageId -ceq $bits[0]
 return $ref.GetMethod('Held',$static).Invoke($null,@($rows,$m.PSObject.BaseObject,[int]$bits[1],[datetime]::UtcNow))
}
function Noise {
 $null=Talk '我先去把水烧上。';$null=Talk '回来了，外面好像起风了。';$null=Talk '明天的闹钟也定好了。'
}
function Choice($line,$ids,$likes){
 if($Fresh){$chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)}
 try{$ev=Talk $line}finally{if($Fresh){$chat.GetType().GetField('settings',$flags).SetValue($chat,[WhaleChat.ModelSettings]::new())}}
 if($Fresh){Expect ($trace[$trace.Count-1].modelCalls -eq 0) 'resolved in the enabled desktop session from stored photo evidence'}
 Expect (Same $ev 'compare' $ids) ('exact photos: '+$line)
 $text=$trace[$trace.Count-1].reply
 Expect ($text -match ('我更喜欢「[^」]*('+$likes+')[^」]*」') -and $text -match ('留意('+$likes+')')) ('own visible reason: '+$line)
}
foreach($order in 0,1){
 $profiles=if($Fresh){@($order)}else{@(0,1,2)}
 foreach($profile in $profiles){
 $path=Join-Path $dir ("$order-$profile/conversation.json");$null=New-Item -ItemType Directory (Split-Path $path)
 $keys=@{}
 if(!$Fresh){
  $snapshot=$capture.captures|Where-Object order -eq $order
  Copy-Item -LiteralPath $snapshot.path -Destination $path
  foreach($p in $snapshot.photos){$keys[[int]$p.id]=$p.key}
 }
 OpenChat
 try{
  $before=(Get-FileHash $store.CardPath).Hash
  if($Fresh){
   $settings=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat/model-settings.json'))
   if(!$settings.Enabled -or $settings.BaseUrl.TrimEnd('/') -notin @('https://api.deepseek.com','https://api.deepseek.com/v1')){throw 'Official provider unavailable'}
   $ids=if($order){471,78}else{78,471}
   foreach($id in $ids){
    $file=Join-Path $root ('build/real-scenes-data/coco128/images/train2017/'+('{0:D12}.jpg' -f $id))
    $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings);$api.Live=$true
    $chat.GetType().GetMethod('LoadPhotos',$flags).Invoke($chat,(,[string[]]@($file)))
    $null=Talk '这张也给你看看，你留意到了什么？'
    $source=$store.Load()[-2]
    if($source.PhotoDescriptions.Count -ne 1){$api.LiveContent|Set-Content -Encoding utf8 (Join-Path (Split-Path $path) ('provider-'+$id+'.txt'))}
    Expect ($source.PhotoPreviews.Count -eq 1 -and $source.PhotoDescriptions.Count -eq 1 -and $source.PhotoDescriptions[0]) 'single image received its own description'
    $keys[$id]=$source.MessageId+':0:'+ [WhaleChat.PhotoJournal]::SourceId($source,0)
    $chat.GetType().GetField('settings',$flags).SetValue($chat,[WhaleChat.ModelSettings]::new());$null=Talk '我先把手机充上电。'
   }
  }
  Noise
  if($profile -eq 2){
   $event=Talk '猫头鹰那张跟校车那张放一起看，哪张更对你胃口？'
   Expect (Same $event 'compare' @(78,471)) 'unmodified preset identifies the pair'
   $reply=$trace[$trace.Count-1].reply
   if($order -eq 0){Expect ($reply -match '我更喜欢「[^」]*猫头鹰' -and $reply.Contains('暖光')) 'original preset chooses the warm-lit still life for its light'}
   else{Expect ($reply -match '拿不准|留意') 'original preset grounds preference or admits a tie'}
   continue
  }
  $like=if($profile){'校车'}else{'猫头|头鹰|座钟|复古|烛台'}
  $opinion=if($profile){'我自己投摆在桌上的猫头鹰一票。'}else{'我倒更喜欢校车的颜色。'};$null=Talk $opinion
  if($Fresh){
   Choice '之前分开发给你看的那两张，真要留一张，你会留哪张？' @(78,471) $like
   Choice '先发的和后发的放一块看，哪张你觉得更好看？' @(78,471) $like
  }
  Choice '猫头鹰那张跟校车那张放一起看，哪张更对你胃口？' @(78,471) $like
  if(!$Fresh){
   $cake=if($profile){'蛋糕'}else{'飞盘'}
   $question='嘴里叼着飞盘的和桌上有蛋糕的，你想留哪一张？'
   if($order -eq 1 -and $profile -eq 0){
    $event=Talk $question;$reply=$trace[$trace.Count-1].reply
    Expect (Same $event 'compare' @(394,127)) 'tie uses intended pair'
    Expect ($reply.Contains('拿不准') -and $reply.Contains('飞盘') -and $reply.Contains('拉花')) 'both liked details explain the tie'
   }else{Choice $question @(394,127) $cake}
   $third=if($profile){'自行车|单车'}else{'拉花|拿铁'}
   Choice '要给相册留个封面，拿铁那张还是有自行车的，哪一张你更中意？' @(605,74) $third
   Choice '你自己更喜欢猫头鹰那张还是校车那张？' @(78,471) $like
   Choice '猫头鹰那张，跟校车那张比呢？你会挑哪个？' @(78,471) $like
   $ev=Talk '拍到钟的跟校车那张，你会挑哪张？'
   Expect (Same $ev 'ask-pair' @(78,64)) 'clarify only the overlapping clock detail'
   Expect (($ev.OtherKeys -join '') -ceq $keys[471]) 'unambiguous partner stays bound'
   $null=Talk '我去倒杯茶。';$w.Close();OpenChat
   Choice '我指的是有猫头鹰的。' @(78,471) $like
   $ev=Talk '拍到钟的和有巴士的，哪张比较耐看？'
   Expect (Same $ev 'ask-pair' @(78,64)) 'first of two vague descriptions stays unselected'
   $ev=Talk '猫头鹰那张。'
   Expect (Same $ev 'ask-pair' @(471,641)) 'second vague detail gets its own clarification'
   Choice '校车那张。' @(78,471) $like
   $ev=Talk '朋友问我“猫头鹰那张跟校车那张，你选哪张？”'
   Expect (!$ev) 'reported question is not an invitation'
   $ev=Talk '折扣券和赠品券，你喜欢哪张券？'
   Expect (!$ev) 'non-photo question stays outside photo comparison'
   $ev=Talk '挂着风铃那张跟有校车的，哪张更顺眼？'
   Expect ($ev.Action -eq 'ask-pair' -and ($ev.OtherKeys -join '') -ceq $keys[471] -and $trace[$trace.Count-1].reply -notmatch '我更喜欢') 'missing visual detail never wins by guessing'
   $ev=Talk '算了，先不比了。';Expect ($ev.Action -eq 'cancel') 'cancel clears pending comparison'
   $ev=Talk '回头看之前那些，你自己喜欢哪一张？'
   Expect ($ev.Action -eq 'ask-pair' -and $ev.Keys.Count -eq $keys.Count) 'unspecified pair among several asks instead of using newest'
   $null=Talk '猫头鹰那张。'; Choice '黄色校车那张。' @(78,471) $like
  }
  $ev=Talk '猫头鹰那张先别点评。';Expect ((Same $ev 'pause' @(78)) -and (Held 78)) 'specific hold'
  Noise;$w.Close();OpenChat
  $ev=Talk '校车那张和猫头鹰那张，你更中意哪幅？'
  Expect ((Same $ev 'compare-held' @(471,78)) -and (Held 78) -and $trace[$trace.Count-1].reply -notmatch '我更喜欢|留意') 'restart and invitation preserve hold; no review'
  $ev=Talk '猫头鹰那张现在可以聊了。';Expect ((Same $ev 'resume' @(78)) -and !(Held 78)) 'only explicit release restores review'
  Choice '猫头鹰那张、校车那张，哪张你更愿意多看一眼？' @(78,471) $like
  $card=[WhaleChat.CompanionProfiles]::Read($store.CardPath)
  Expect (!$card.Deep.Learning.Enabled -and $card.Deep.Learning.LockedDimensions.Count -eq 4 -and $before -ceq (Get-FileHash $store.CardPath).Hash) 'growth configuration unchanged'
 }finally{if($w.IsVisible){$w.Close()}}
}
}
$tag=if($Baseline){'Baseline'}elseif($Fresh){'Fresh'}else{'Cached'}
[ordered]@{version=$tag;binary=$testedHash;checks=$checks.ToArray();trace=$trace.ToArray()}|ConvertTo-Json -Depth 7|Set-Content -Encoding UTF8 (Join-Path $root ('build/CrossPhotoPair-'+$tag+'.json'))
Write-Host ($tag+': '+@($checks|Where-Object passed).Count+'/'+$checks.Count+' checks')
