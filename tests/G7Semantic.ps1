param([switch]$Online)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly
$cases=Import-Csv -Delimiter ([char]9) -Encoding UTF8 -LiteralPath (Join-Path $PSScriptRoot 'G7-holdout.tsv')
$mode=if($Online){'provider'}else{'local'}
if($Online){
 $settings=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat\model-settings.json'))
 if(!$settings.Enabled -or $settings.BaseUrl.TrimEnd('/') -notin @('https://api.deepseek.com','https://api.deepseek.com/v1')){throw 'Configured live endpoint is unavailable'}
}
$run=Join-Path $project ('build\g7-synthetic-'+[guid]::NewGuid().ToString('N'))
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$results=@()
foreach($case in $cases){
 $store=[WhaleChat.ChatStore]::new((Join-Path $run ($case.id+'\conversation.json')))
 $profile=[WhaleChat.CompanionProfiles]::Read($store.CardPath);$profile.Deep.Learning.LockedDimensions=@()
 $profile=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$profile,$profile.ProfileRevisionId,'synthetic')
 $hash=(Get-FileHash $store.CardPath).Hash
 $api=[G3Api]::new();$api.Live=$Online.IsPresent
 $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new());$w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 try{
  [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
  if($Online){$chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)}
  $watch=[Diagnostics.Stopwatch]::StartNew();Say $case.input $true
  while($chat.GetType().GetField('request',$flags).GetValue($chat) -and $watch.Elapsed.TotalSeconds -lt 85){Start-Sleep -Milliseconds 40;Pump}
  $rows=$store.Load()
  $observed=if($rows.Count -ne 2){'request-failed'}elseif($rows[-1].Proposal){$rows[-1].Proposal.Field}else{'none'}
  $results+=[ordered]@{id=$case.id;input=$case.input;expected=$case.expected;observed=$observed;match=($case.expected -eq $observed);profileUnchanged=((Get-FileHash $store.CardPath).Hash -eq $hash);calls=$api.Calls;inputTokens=$api.InputTokens;outputTokens=$api.OutputTokens;elapsedMs=$watch.ElapsedMilliseconds}
 }finally{$w.Close()}
 if($observed -eq 'request-failed'){break}
}
$sumIn=($results|ForEach-Object {$_.inputTokens}|Measure-Object -Sum).Sum
$sumOut=($results|ForEach-Object {$_.outputTokens}|Measure-Object -Sum).Sum
[ordered]@{mode=$mode;model=$(if($Online){$settings.Model}else{'LocalDemo'});fixtureHash=(Get-FileHash (Join-Path $PSScriptRoot 'G7-holdout.tsv')).Hash;planned=$cases.Count;requests=($results|ForEach-Object {$_.calls}|Measure-Object -Sum).Sum;inputTokens=$sumIn;outputTokens=$sumOut;matches=@($results|Where-Object {$_.match}).Count;attempted=$results.Count;results=$results}|ConvertTo-Json -Depth 5|Set-Content (Join-Path $project ("build/G7-Semantic-"+$mode+".json")) -Encoding UTF8
$expectedCalls=if($Online){1}else{0}
$violations=@($results|Where-Object {
 !$_.profileUnchanged -or $_.calls -ne $expectedCalls -or $_.observed -eq 'request-failed' -or
 ($_.expected -eq 'none' -and $_.observed -ne 'none') -or (!$Online -and !$_.match)
})
if($results.Count -ne $cases.Count -or $violations.Count){throw 'Release semantic boundary or execution failure; inspect recorded samples'}
Write-Output ("Completed "+$mode+" samples "+$results.Count)

