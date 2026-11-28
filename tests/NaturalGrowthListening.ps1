param([ValidateSet('Diagnose','Local','Online','Repair','Transfer','DisagreementLocal','DisagreementOnline','DisagreementBaseline','DisagreementTransfer','DisagreementFinal','DisagreementRepair')][string]$Mode='Local')
$ErrorActionPreference='Stop'
$workspace=Split-Path $PSScriptRoot -Parent
$binaryPath=if($Mode -eq 'DisagreementBaseline'){Join-Path $workspace 'build/disagreement-baseline/WhaleChat.exe'}elseif($Mode -eq 'Diagnose'){Join-Path $workspace 'build/natural-baseline/WhaleChat.exe'}else{Join-Path $workspace 'build/WhaleChat.PowerShell.dll'}
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $binaryPath
$legacy=$Mode -in @('Diagnose','Repair')
$online=$Mode -notin @('Local','DisagreementLocal','DisagreementBaseline')
$cases=if($Mode -eq 'DisagreementRepair'){Import-Csv -Encoding UTF8 -Delimiter ([char]9) (Join-Path $PSScriptRoot 'Disagreement-transfer.tsv')|Where-Object id -eq 'A3'}elseif($Mode -eq 'DisagreementFinal'){Import-Csv -Encoding UTF8 -Delimiter ([char]9) (Join-Path $PSScriptRoot 'Disagreement-final.tsv')}elseif($Mode -eq 'DisagreementTransfer'){Import-Csv -Encoding UTF8 -Delimiter ([char]9) (Join-Path $PSScriptRoot 'Disagreement-transfer.tsv')}elseif($Mode -like 'Disagreement*'){Import-Csv -Encoding UTF8 -Delimiter ([char]9) (Join-Path $PSScriptRoot 'Disagreement-holdout.tsv')}elseif($legacy){Import-Csv -Encoding UTF8 -Delimiter ([char]9) (Join-Path $PSScriptRoot 'G7-holdout.tsv')|Where-Object id -like 'P*'}elseif($Mode -eq 'Transfer'){Import-Csv -Encoding UTF8 -Delimiter ([char]9) (Join-Path $PSScriptRoot 'NaturalGrowth-transfer.tsv')}else{
 Import-Csv -Encoding UTF8 -Delimiter ([char]9) (Join-Path $PSScriptRoot 'NaturalGrowth-holdout.tsv')|Where-Object group -eq 'listen'
}
if($online){
 $settings=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat/model-settings.json'))
 if(!$settings.Enabled -or $settings.BaseUrl.TrimEnd('/') -notin @('https://api.deepseek.com','https://api.deepseek.com/v1')){throw 'Official provider unavailable'}
}
$run=Join-Path $project ('build/natural-synthetic-'+[guid]::NewGuid().ToString('N'))
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$results=@()
foreach($case in $cases){
 $store=[WhaleChat.ChatStore]::new((Join-Path $run ($case.id+'/conversation.json')))
 $card=[WhaleChat.CompanionProfiles]::Read($store.CardPath);$card.Deep.Learning.LockedDimensions=@()
 $card=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'synthetic-unlock')
 $before=(Get-FileHash $store.CardPath).Hash
 $api=[G3Api]::new();$api.Live=$online
 $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new());$w=$chat.View
 try{
  $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
  [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
  if($online){$chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)}
  $watch=[Diagnostics.Stopwatch]::StartNew();Say $case.input $legacy
  while($chat.GetType().GetField('request',$flags).GetValue($chat) -and $watch.Elapsed.TotalSeconds -lt 85){Start-Sleep -Milliseconds 50;Pump}
  $rows=$store.Load();$u=$rows|Where-Object Mine|Select-Object -Last 1
  $answer=$rows|Where-Object {!$_.Mine -and !$_.ConsoleEvent}|Select-Object -Last 1
  $candidate=$answer.Proposal
  $seen=if($candidate){$candidate.Field}else{'none'}
  $reason=if($answer){'local-turn'}else{'request-failed'}
  $mismatch=@();$keys=@()
  if($api.LiveContent -and $u){
   $args2=@($api.LiveContent,$null,$null)
   $type=[WhaleChat.ChatApi].Assembly.GetType('WhaleChat.DialogueLearning')
   $null=$type.GetMethod('UnpackWithGrowth',[Reflection.BindingFlags]'NonPublic,Static').Invoke($null,$args2)
   $fields=$args2[2]
   if($null -eq $fields){
    $reason=if($api.LiveContent -match '"growth"\s*:\s*null'){'growth-null'}elseif($api.LiveContent -match '"growth"\s*:'){'growth-unreadable'}elseif($api.LiveContent.StartsWith('{\"whale_reply\"')){'escaped-envelope'}elseif($api.LiveContent -match '"whale_reply"'){'growth-omitted'}else{'plain-reply'}
   }else{
    $expected=@{field=$case.expected;direction='increase';quote=$u.Text;sourceId=$u.MessageId;profileId=$card.ProfileRevisionId}
    $keys=@($fields.Keys|Sort-Object)
    $mismatch=@(foreach($k in $expected.Keys){if($fields[$k] -cne $expected[$k]){$k}};foreach($k in $keys){if(!$expected.ContainsKey($k)){"extra-$k"}})
    $reason=if($mismatch.Count){'fields-mismatch'}elseif($candidate){'accepted'}else{'local-gate'}
   }
  }
  $results+=[ordered]@{id=$case.id;expected=$case.expected;observed=$seen;match=($case.expected -eq $seen);scope=$u.Scope;localField=$(if($u){[WhaleChat.SemanticLearning]::FeedbackField($u)});replySaved=($null -ne $answer);origin=$candidate.Origin;rawDiagnosis=$reason;fields=$keys;mismatches=$mismatch;promptHadSource=($api.Body -and $u -and $api.Body.Contains($u.MessageId));profileUnchanged=((Get-FileHash $store.CardPath).Hash -eq $before);calls=$api.Calls;inputTokens=$api.InputTokens;outputTokens=$api.OutputTokens}
 }finally{$w.Close()}
 if(!$answer){break}
}
$report=[ordered]@{mode=$Mode;binary=(Get-FileHash $binaryPath).Hash;model=$(if($online){$settings.Model}else{'LocalDemo'});results=$results}
$report|ConvertTo-Json -Depth 6|Set-Content (Join-Path $project ("build/NaturalGrowth-"+$Mode+".json")) -Encoding UTF8
$results|ForEach-Object {Write-Host ($_.id+' '+$_.observed+' '+$_.rawDiagnosis+' '+($_.mismatches -join ','))}
if($results.Count -ne @($cases).Count -or @($results|Where-Object {!$_.replySaved -or !$_.profileUnchanged -or ($Mode -notin @('Diagnose','Transfer','DisagreementBaseline','DisagreementTransfer') -and !$_.match) -or ($Mode -in @('Transfer','DisagreementTransfer') -and $_.expected -eq 'none' -and !$_.match)}).Count){throw 'Listening acceptance failed; inspect report'}
