param([Alias('Report')][string]$BehaviorReport='NaturalGrowth-Use.json')
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'G7Replay.ps1') -LoadReplayHelpers
$dir=Join-Path $root ('build/natural-use-'+[guid]::NewGuid().ToString('N'))
$base=[datetime]::UtcNow.Date.AddDays(-10).AddMinutes(1)
$cases=@(Import-Csv -Delimiter ([char]9) -Encoding UTF8 (Join-Path $PSScriptRoot 'NaturalGrowth-holdout.tsv')|Where-Object group -eq 'use')
# Additional checks exercise actual caption provenance and lack of material.
$cases+=@([pscustomobject]@{id='D1';expected='draft-sharing';input='我可以看看你那页照片手记的半成品吗？'},[pscustomobject]@{id='D2';expected='none';input='我可以看看你那页照片手记的半成品吗？'})
$cases+=@([pscustomobject]@{id='R1';expected='directness';input='今晚读哪本？'},[pscustomobject]@{id='R2';expected='none';input='今晚读哪本？'})
$all=@();$result=Join-Path (Join-Path $root 'build') $BehaviorReport
foreach($case in $cases){
 $field=if($case.id -eq 'D2'){'draft-sharing'}elseif($case.expected -eq 'none'){'directness'}else{$case.expected}
 Setup ($case.id+'-start');Seed 0 $field 1
 if($field -eq 'draft-sharing'){
  $rows=$store.Load();$photo=User 2 '测试照片';$photo.PhotoPreviews=@('synthetic-preview');$rows.Add($photo)
  $page=[WhaleChat.JournalPage]::new();$page.Id='natural-draft';$page.SourceId=$photo.MessageId;$page.PhotoId=[WhaleChat.PhotoJournal]::PhotoId($photo.PhotoPreviews[0]);$page.Caption='旧窗上映着两层树影。';$page.State='draft';$page.Created=$base.AddDays(2)
  $source=User 2 '';$source.ConsoleEvent=$true;$source.Journal=$page;$rows.Add($source);Save $rows $base.AddDays(2)
 }
 if($case.id -eq 'R1'){
  $rows=$store.Load();$m=User 2 '阅读：A《窗台》：生活细节；B《追车》：快速冲突。你会选哪本？'
  $choice=[WhaleChat.OwnTaste]::Choose($m.Text,$rows,$card);$r=[WhaleChat.Message]::new($false,'我先看《窗台》。');$r.When=$m.When
  [WhaleChat.OwnTaste]::Record($m,$r,$choice,$rows);$r.ContextSources=@($m.MessageId+'@input')
  $rows.Add($m);$rows.Add($r);Save $rows $base.AddDays(2)
 }
 $trial=@(Active)[0]
 $query=@{initiative='聊聊阅读';directness='摄影怎么入手，给我一个建议';exploration='摄影换个角度';'draft-sharing'='可以看看你的照片草稿吗'}[$field]
 $effect=Use 3 $query;Command 3 approve $effect.MessageId
 if(@(Active)[0].Stage -ne 'adopted'){throw 'invalid baseline'}
 $original=$path;$originalCard=$store.CardPath;$hash=(Get-FileHash $original).Hash
 $branches=@{}
 foreach($name in 'retained','excluded'){
  SnapshotFile ($case.id+'-'+$name) $original $originalCard
  if($name -eq 'excluded'){Command 4 exclude $trial.Supports[0]}
  if($case.id -eq 'D2'){
   $session=[WhaleChat.CompanionSession]::new($store);try{$session.Reload();$session.WithdrawPhoto($photo.MessageId)}finally{$session.Dispose()}
  }
  $before=@($store.Load()|Where-Object {!$_.Mine -and !$_.ConsoleEvent}).Count
  DesktopTurns @($case.input)
  $answers=@($store.Load()|Where-Object {!$_.Mine -and !$_.ConsoleEvent})
  if($answers.Count -ne $before+1){throw 'desktop send failed'}
  $answer=$answers[-1];$branches[$name]=[ordered]@{reply=$answer.Text;message=$answer.MessageId;growthUse=$answer.GrowthUse}
 }
 $used=$branches.retained.growthUse -eq $trial.Series
 $ok=$used -eq ($case.expected -ne 'none') -and !$branches.excluded.growthUse
 if($case.expected -ne 'none'){$ok=$ok -and $branches.retained.reply -ne $branches.excluded.reply}
 if($case.id -eq 'B2'){$ok=$ok -and $branches.retained.reply.Contains('《街角》')}
 if($case.id -eq 'D1'){$ok=$ok -and $branches.retained.reply.Contains($page.Caption)}
 if($case.id -eq 'R1'){$ok=$ok -and $branches.retained.reply.Contains('《窗台》')}
 $all+=[ordered]@{id=$case.id;field=$field;question=$case.input;forkHash=$hash;trial=$trial.Series;retained=$branches.retained;excluded=$branches.excluded;match=$ok}
}
$all|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 $result
$all|ForEach-Object {Write-Host ($_.id+' '+$_.match+' '+$_.retained.reply)}
if(@($all|Where-Object {!$_.match}).Count){throw 'Behavior replay differs from expected outcome'}
