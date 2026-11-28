param([string]$Report='PhotoReference-Replay.json')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root 'build/WhaleChat.PowerShell.dll')
$flags=[Reflection.BindingFlags]'NonPublic,Instance';$static=[Reflection.BindingFlags]'Static,NonPublic'
$ref=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.PhotoReference')
$folder=Join-Path $root ('build/photo-reference-'+[guid]::NewGuid().ToString('N'))
function OpenChat {
 $script:store=[WhaleChat.ChatStore]::new($path)
 $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
}
function Attach([string[]]$images){$chat.GetType().GetMethod('SetPhotos',$flags).Invoke($chat,(,$images))}
function Utter($text){Say $text $false;$data=$store.Load();$r=$data[-1];$trace.Add($text+' → '+$r.Text);if($data[-2].Text -cne $text){throw "Turn not committed: $text"}}
function HeldAt($time){$data=$store.Load();$s=$data|Where-Object MessageId -eq $sourceId;@(0,1|ForEach-Object {$ref.GetMethod('Held',$static).Invoke($null,@($data,$s.PSObject.BaseObject,[int]$_,$time))})}
function Mask{$a=HeldAt ([datetime]::UtcNow);(-join @($a|ForEach-Object {[int]$_}))}
function Picture($color){
 $bmp=[Windows.Media.Imaging.WriteableBitmap]::new(2,2,96,96,[Windows.Media.PixelFormats]::Bgra32,$null)
 $bmp.WritePixels([Windows.Int32Rect]::new(0,0,2,2),[byte[]](@(10,$color,80,255)*4),8,0)
 $enc=[Windows.Media.Imaging.PngBitmapEncoder]::new();$enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp));$ms=[IO.MemoryStream]::new()
 try{$enc.Save($ms);[Convert]::ToBase64String($ms.ToArray())}finally{$ms.Dispose()}
}
$images=@((Picture 20),(Picture 210))
$cases=Import-Csv -Encoding UTF8 -Delimiter ([char]9) (Join-Path $PSScriptRoot 'PhotoReference-pairs.tsv')
$results=@()
foreach($case in $cases){foreach($flip in 0,1){
 $trace=[Collections.Generic.List[string]]::new();$path=Join-Path $folder ($case.id+$flip+'/conversation.json')
 $store=[WhaleChat.ChatStore]::new($path);$card=[WhaleChat.CompanionProfiles]::Read($store.CardPath)
 $card.Deep.Learning.LockedDimensions=@();$card=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'synthetic-replay')
 $cardHash=(Get-FileHash $store.CardPath).Hash;OpenChat
 try{
  Utter '你可以不同意我'
  $labels=@($case.left,$case.right);Attach @($images[$flip],$images[1-$flip])
  Utter ('左边是'+$labels[$flip]+'，右边是'+$labels[1-$flip]+'。')
  $sourceId=$store.Load()[-2].MessageId
  Utter $case.request
  if($case.clarify -ne '-'){
   $state=$store.Load();Check ($state[-2].PhotoChange.Action -eq 'ask-pause' -and $state[-1].Text.Contains('？')) 'asks for a description before recording a single-photo hold'
   $w.Close();OpenChat
   if($case.clarify -eq '@pick'){
    $buttons=@($w.FindName('Rows').Children|ForEach-Object {$_.Children}|Where-Object {$_ -is [Windows.Controls.WrapPanel]}|ForEach-Object {$_.Children}|Where-Object {$_ -is [Windows.Controls.Button]})
    Check ($buttons.Count -eq 2) 'both clickable photo previews survive restart'
    $buttons[$flip].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump
    $trace.Add('点缩略图 → '+$store.Load()[-1].Text)
   }else{Utter $case.clarify}
  }
  $expected=@('10','01')[$flip];$state=$store.Load();Check ($state[-2].PhotoChange.Action -eq 'pause' -and (Mask) -eq $expected) 'only the described image is paused'
  Utter '我去倒杯水。';Utter '今天路上倒是很安静。'
  $w.Close();OpenChat;Check ((Mask) -eq $expected) 'same photo stays paused across unrelated turns and a restart'
  $data=$store.Load();$cand=[WhaleChat.PhotoJournal].GetMethod('Candidate',$static).Invoke($null,@($data,$card,[datetime]::UtcNow))
  Check ($cand.SourceId -eq $sourceId -and $cand.PhotoIndex -eq 1-$flip) 'journal can use the unpaused sibling'
  if($case.request.Contains('今天')){Check ((HeldAt ([datetime]::UtcNow.AddDays(1))) -notcontains $true) 'today-only hold expires next local day'}
  $sibling='那张有'+$labels[1]+'的照片今天先别点评。'
  if($case.id -ne 'unknown'){Utter $sibling;Check ((Mask) -eq '11') 'both independent holds can coexist'}
  Utter $case.reopen
  $expectedAfter=if($case.id -eq 'unknown'){'00'}else{@('01','10')[$flip]}
  $reopened=$store.Load()[-2].PhotoChange;Check ($reopened.Action -eq 'resume' -and (Mask) -eq $expectedAfter) 'release affects only the named photo'
  $w.Close();OpenChat;Check ((Mask) -eq $expectedAfter) 'individual release also survives restart'
  $count=@([WhaleChat.SemanticLearning]::Current($store.Load(),$card)).Count
  Check ($count -eq 1 -and (Get-FileHash $store.CardPath).Hash -eq $cardHash) 'one previous permission and identical growth settings'
  $results+=[ordered]@{pair=$case.id;reversed=[bool]$flip;heldAfterRestart=$expected;afterRelease=$expectedAfter;permissions=$count;trace=$trace.ToArray()}
 }catch{Write-Host ($trace -join [Environment]::NewLine);throw}finally{$w.Close()}
}}
[ordered]@{binary=(Get-FileHash (Join-Path $root 'build/WhaleChat.PowerShell.dll')).Hash;deck=(Get-FileHash (Join-Path $PSScriptRoot 'PhotoReference-pairs.tsv')).Hash;results=$results}|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 (Join-Path $root ('build/'+$Report))
