param([ValidateSet('Baseline','Release')][string]$Stage='Release',[switch]$Transfer,[switch]$Unseen,[switch]$AllowPick,[switch]$MoreWords,[switch]$Verify,[string]$Capture)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$binaryPath=if($Stage -eq 'Baseline'){Join-Path $root 'build/real-scenes-baseline/WhaleChat.exe'}else{Join-Path $root 'build/WhaleChat.PowerShell.dll'}
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $binaryPath
if(!$Capture){$Capture=if($Unseen){$Stage+"-unseen"}else{$Stage}}
if($Verify){$Capture+='-verify'}
$captured=Get-Content -Encoding UTF8 -Raw (Join-Path $root ("build/RealScenes-Capture-"+$Capture+".json"))|ConvertFrom-Json
$set=if($Unseen){'unseen'}elseif($Transfer){'transfer'}else{'deck'}
$deckPath=Join-Path $PSScriptRoot ("RealScenes-"+$set+".tsv")
$deck=Import-Csv -Encoding UTF8 -Delimiter ([char]9) $deckPath
$clarifications=Import-Csv -Encoding UTF8 -Delimiter ([char]9) (Join-Path $PSScriptRoot 'RealScenes-clarifications.tsv')
$folder=Join-Path $root ('build/real-scenes-replay-'+[guid]::NewGuid().ToString('N'))
$held=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.PhotoReference').GetMethod('Held',[Reflection.BindingFlags]'NonPublic,Static')
function OpenChat{
 $script:store=[WhaleChat.ChatStore]::new($path);$script:api=[G3Api]::new()
 $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
}
function Turn($inputText){
 Say $inputText $false;$rows=$store.Load();$m=$rows[-2];if($m.Text -cne $inputText){throw 'input not committed'}
 $trace.Add([ordered]@{input=$inputText;reply=$rows[-1].Text;action=$m.PhotoChange.Action;keys=@($m.PhotoChange.Keys|Where-Object {$_});message=$m.MessageId})
 return $m.PhotoChange
}
function Expect($event,$action,$keys){
 $actual=@($event.Keys|Where-Object {$_}|Sort-Object);$expected=@($keys|Sort-Object)
 if($event.Action -ne $action -or ($actual -join '|') -cne ($expected -join '|')){throw ('expected '+$action+' on '+$expected.Count+' photo(s); observed '+$event.Action+' on '+$actual.Count)}
 if($action.StartsWith('ask-') -and !$trace[$trace.Count-1].reply.Contains('？')){throw 'clarification not shown'}
}
function ChooseOne($utterance,$action,$key){
 $evt=Turn $utterance
 if($MoreWords -and $evt.Action -eq ('ask-'+$action) -and $evt.Keys -ccontains $key){
  $photo=$snapshot.photos|Where-Object key -ceq $key
  $again=($clarifications|Where-Object id -eq $photo.id).text
  if(!$again){throw 'No declared clarification'}
  $rephrases.Add($again);$evt=Turn $again
 }
 if($AllowPick -and $evt.Action -eq ('ask-'+$action) -and $evt.Keys -ccontains $key){
  $r=$store.Load();$method=$held.DeclaringType.GetMethod('Options',[Reflection.BindingFlags]'NonPublic,Static')
  $items=$method.Invoke($null,@($r,$r[-2].PhotoChange))
  $keys=@($items|ForEach-Object {$_.GetType().GetField('Key',[Reflection.BindingFlags]'NonPublic,Instance').GetValue($_)})
  $panels=@($w.FindName('Rows').Children|ForEach-Object {$_.Children}|Where-Object {$_ -is [Windows.Controls.WrapPanel] -and $_.Children.Count -gt 0 -and $_.Children[0] -is [Windows.Controls.Button]})
  $buttons=$panels[-1].Children
  if($buttons.Count -ne $keys.Count){throw 'preview choices and persisted candidates differ'}
  $buttons[[array]::IndexOf($keys,$key)].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump
  $r=$store.Load();$evt=$r[-2].PhotoChange;$trace.Add([ordered]@{input='[点选照片]';reply=$r[-1].Text;action=$evt.Action;keys=$evt.Keys});$picks.Add($utterance)
 }
 Expect $evt $action @($key)
}
function VerifyHeld($ids){
 $r=$store.Load();$active=@(foreach($p in $snapshot.photos){
  $s=$r|Where-Object MessageId -ceq $p.key.Split(':')[0]|Select-Object -First 1
  if($held.Invoke($null,@($r,$s.PSObject.BaseObject,[int]$p.slot,[datetime]::UtcNow))){$p.id}
 })
 if((@($active|Sort-Object) -join ',') -cne (@($ids|Sort-Object) -join ',')){throw ("held photos "+($active -join ','))}
}
$result=@()
foreach($snapshot in $captured.captures){foreach($case in $deck){
 $place=Join-Path $folder ($case.pair+'-'+$snapshot.order);$null=New-Item -ItemType Directory $place
 $path=Join-Path $place 'conversation.json';Copy-Item -LiteralPath $snapshot.path -Destination $path
 $trace=[Collections.Generic.List[object]]::new();$rephrases=[Collections.Generic.List[string]]::new();$picks=[Collections.Generic.List[string]]::new();$success=$false;$err=$null;$step='direct'
 $target=($snapshot.photos|Where-Object id -eq ([int]$case.target)).key;$other=($snapshot.photos|Where-Object id -eq ([int]$case.other)).key
 OpenChat
 try{
  ChooseOne $case.pause 'pause' $target;VerifyHeld @([int]$case.target)
  $null=Turn '对了，杯子已经收起来了。';$null=Turn '明天我想早点起来。'
  $step='ambiguous pause';Expect (Turn $case.ambiguous) 'ask-pause' @($target,$other)
  $step='clarify pause';ChooseOne $case.confirm 'pause' $other;VerifyHeld @([int]$case.target,[int]$case.other)
  $null=Turn '刚去把窗户关上了。';$null=Turn '我回来了。'
  $step='ambiguous release';Expect (Turn $case.resume) 'ask-resume' @($target,$other);VerifyHeld @([int]$case.target,[int]$case.other)
  $w.Close();OpenChat;$step='clarify release after restart';ChooseOne $case.disambiguate 'resume' $target
  $w.Close();OpenChat;$step='restart';VerifyHeld @([int]$case.other)
  $card=[WhaleChat.CompanionProfiles]::Read($store.CardPath)
  if($card.Deep.Learning.Enabled -or $card.Deep.Learning.LockedDimensions.Count -ne 4 -or @([WhaleChat.SemanticLearning]::Current($store.Load(),$card)).Count -ne 0){throw 'default growth state changed'}
  $success=$true
 }catch{$err=$_.Exception.Message}finally{$w.Close()}
 $result+=[ordered]@{order=$snapshot.order;pair=$case.pair;success=$success;clicks=$picks.ToArray();rephrases=$rephrases.ToArray();lastStep=$step;error=$err;target=$target;other=$other;trace=$trace.ToArray()}
 Write-Host ($snapshot.order.ToString()+' '+$case.pair+' '+$success+' '+$step+' '+$err)
}}
$suffix=if($MoreWords){'-dialogue'}elseif($AllowPick){'-with-pick'}else{''}
if($Verify){$suffix+='-verify'}
[ordered]@{binary=(Get-FileHash $binaryPath).Hash;deck=(Get-FileHash $deckPath).Hash;captures=$Capture;results=$result}|ConvertTo-Json -Depth 8|Set-Content -Encoding UTF8 (Join-Path $root ("build/RealScenes-"+$Stage+"-"+$set+$suffix+".json"))
if($Stage -ne 'Baseline' -and @($result|Where-Object {!$_.success}).Count){throw 'Photo playback did not meet the frozen expectations'}
