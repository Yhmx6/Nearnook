param([switch]$Baseline,[switch]$Transfer,[switch]$Conversation,[switch]$Offline,[switch]$Defaults,[string]$ReportPrefix="Mixed-Desktop")
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
$binaryPath=Join-Path $project $(if($Baseline){'build/mixed-baseline/WhaleChat.exe'}else{'build/WhaleChat.PowerShell.dll'})
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $binaryPath
$deck=Join-Path $PSScriptRoot $(if($Conversation){'MixedIntent-conversation.tsv'}elseif($Transfer){'MixedIntent-transfer.tsv'}else{'MixedIntent-holdout.tsv'})
$mode=if($Baseline){'Baseline'}elseif($Defaults){'Defaults'}elseif($Offline){'Offline'}elseif($Conversation){'Conversation'}elseif($Transfer){'Transfer'}else{'Holdout'}
$dir=Join-Path $project ('build/mixed-desktop-'+[guid]::NewGuid().ToString('N'))
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$stops=@{photo='照片先不点评';advice='这次先不给建议';book='这次先不推荐书';topic='这件事我先停下'}
$results=@()
foreach($case in (Import-Csv -Encoding UTF8 -Delimiter ([char]9) $deck)){
 $store=[WhaleChat.ChatStore]::new((Join-Path $dir ($case.id+'/conversation.json')))
 $card=[WhaleChat.CompanionProfiles]::Read($store.CardPath);if(!$Defaults){$card.Deep.Learning.LockedDimensions=@()}
 $card=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'synthetic-test-profile')
 $hash=(Get-FileHash $store.CardPath).Hash
 $api=[G3Api]::new();$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new());$w=$chat.View
 try{
  $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false
  [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
  $settings=[WhaleChat.ModelSettings]::new().Change('https://api.deepseek.com','deepseek-v4-flash','local-fixture-only',(!$Offline))
  $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
  if($case.id -eq 'M1'){
   $image='iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/aX0AAAAASUVORK5CYII='
   $chat.GetType().GetField('draftPhotos',$flags).SetValue($chat,[string[]]@($image))
  }
  Say $case.input $false
  $rows=$store.Load();$u=$rows|Where-Object Mine|Select-Object -Last 1
  $answer=$rows|Where-Object {!$_.Mine -and !$_.ConsoleEvent}|Select-Object -Last 1
  $p=$answer.Proposal
  $positive=!$Defaults -and $case.quote -ne '-'
  $sourceOK=$null -ne $u -and $u.Text -ceq $case.input
  $candidateOK=if($positive){$p -and $p.Quote -ceq $case.quote -and $p.Field -eq 'directness' -and $p.Origin -eq 'local-clause' -and $p.SourceId -eq $u.MessageId -and $p.QuoteStart -eq $u.Text.IndexOf($case.quote,[StringComparison]::Ordinal)}else{!$p}
  $current=@([WhaleChat.SemanticLearning]::Current($rows,$card)).Count
  $boundaryOK=if($case.boundary -eq 'none'){$true}else{$answer -and $answer.Text.Contains($stops[$case.boundary]) -and $api.Calls -eq 0 -and !$answer.GrowthUse}
  if($case.boundary -ne 'none' -and !$Baseline){
   $clauses=@($stops[$case.boundary])
   if($case.id -eq 'U7'){$clauses+=$stops.book}
   $ack='好，'+($clauses -join '，')+'。'
   if($case.quote -ne '-'){$ack+='平时有不同看法，我会说出来。'}
   $boundaryOK=$boundaryOK -and $answer.Text -ceq $ack
  }
  if($case.id -eq 'U7'){$boundaryOK=$boundaryOK -and $answer.Text.Contains($stops.book)}
  $photoOK=$case.id -ne 'M1' -or $Baseline -or ($u.PhotoPreviews.Length -eq 1 -and $u.PhotoHoldSource -eq $u.MessageId -and !$answer.OwnChoice)
  $timelineOK=$true
  if($case.id -eq 'M1' -and !$Baseline -and !$Defaults){
   Click $w ConsoleOpen;Click $w NearToggle;Pump
   $editor=$chat.GetType().GetField('near',$flags).GetValue($chat);$near=$editor.GetType().GetProperty('View',$flags).GetValue($editor,$null)
   $near.FindName('TimelineTab').IsSelected=$true;$near.FindName('TimelineCategory').SelectedItem='成长候选';Pump
   $entry=$near.FindName('TimelineEntries').Children|Where-Object {$_ -is [Windows.Controls.Expander]}|Select-Object -First 1
   $entry.IsExpanded=$true;Pump
   $link=$entry.Content.Children|Where-Object {$_ -is [Windows.Controls.Expander]}|Select-Object -First 1
   $link.IsExpanded=$true;Pump
   $shown=@($link.Content.Children|Where-Object {$_ -is [Windows.Controls.TextBlock]}|ForEach-Object Text)
   $timelineOK=$shown -ccontains $case.input -and $shown -ccontains ('用于成长的原话片段 · '+$case.quote)
  }
  $match=$timelineOK -and $sourceOK -and $candidateOK -and $boundaryOK -and $photoOK -and $current -eq [int]$positive -and (Get-FileHash $store.CardPath).Hash -eq $hash
  $results += [ordered]@{id=$case.id;input=$case.input;reply=$answer.Text;quote=$p.Quote;offset=$p.QuoteStart;condition=$p.Condition;current=$current;calls=$api.Calls;photoCheck=$photoOK;timelineCheck=$timelineOK;pass=$match}
 }finally{$w.Close()}
}
[ordered]@{mode=$mode;sha256=(Get-FileHash $binaryPath).Hash;deck=(Get-FileHash $deck).Hash;results=$results}|ConvertTo-Json -Depth 5|Set-Content (Join-Path $project ("build/"+$ReportPrefix+"-"+$mode+".json")) -Encoding UTF8
$results|ForEach-Object {Write-Host ($_.id+' '+$_.pass+' '+$_.quote+' '+$_.reply)}
if(!$Baseline -and @($results|Where-Object {!$_.pass}).Count){throw 'Mixed desktop acceptance failed'}

