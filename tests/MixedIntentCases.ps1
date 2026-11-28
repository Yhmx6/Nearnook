$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'G4Cases.ps1') -HelpersOnly
$dir=Join-Path $root ('build/mixed-history-'+[guid]::NewGuid().ToString('N'))
$base=[datetime]::UtcNow.Date.AddDays(-9).AddHours(1)
$static=[Reflection.BindingFlags]'NonPublic,Static'
$feedback=[WhaleChat.SemanticLearning].GetMethod('Feedback',$static)
$matchesSource=[WhaleChat.SemanticLearning].GetMethod('MatchesSource',$static)
function Listen($day,$text){
 $u=User $day $text;$r=[WhaleChat.Message]::new($false,'收到');$r.When=$u.When;$r.ContextSources=@($u.MessageId+'@input')
 $r.Proposal=$feedback.Invoke($null,@($u,$card,'none',$null,$false))
 $rows=$store.Load();$rows.Add($u);$rows.Add($r);Save $rows $u.When
}
Setup 'history'
Listen 0 '你可以不同意我，但今天先别点评这张照片。'
Listen 1 '你可以不同意我，不过今天先别推荐书了。'
$store=[WhaleChat.ChatStore]::new($path)
$current=@([WhaleChat.SemanticLearning]::Current($store.Load(),$card))
Check ($current.Count -eq 1 -and $current[0].Condition -eq '日常交流' -and $current[0].QuoteStart -eq 0 -and !(Active)) 'reopen and different limits do not multiply or relabel the same permission'
$p=$current[0];$source=($store.Load()|Where-Object MessageId -eq $p.SourceId).PSObject.BaseObject
$p.QuoteStart=1;Check (!$matchesSource.Invoke($null,@($p.PSObject.BaseObject,$source))) 'reject a shifted evidence offset'
$p.QuoteStart=$null;$p.Quote=$source.Text;$p.Origin='local-feedback';Check (!$matchesSource.Invoke($null,@($p.PSObject.BaseObject,$source))) 'cannot falsely relabel the whole compound as feedback'
$p.QuoteStart=$source.Text.IndexOf('今天');$p.Quote='今天先别点评这张照片';$p.Origin='local-clause';Check (!$matchesSource.Invoke($null,@($p.PSObject.BaseObject,$source))) 'cannot store the refusal as the growth quote'
Listen 2 '今天先别给建议。以后挑书，你不必处处顺着我。'
Check (!(Active) -and @([WhaleChat.SemanticLearning]::Current($store.Load(),$card)|Where-Object Condition -eq '阅读交流').Count -eq 1) 'second independent permission carries only its own reading context'
Listen 3 '平时聊摄影，你不赞同我也没关系；这次先别推荐书。'
$t=@(Active)[0]
Check ($t.Stage -eq 'trial' -and $t.After -eq .02 -and $t.Supports.Count -eq 3) 'three independent permissions across days still open the ordinary bounded trial'
Check (!(Choice (User 4 '你可以不同意我，但这次先别给建议。'))) 'a refusal preempts an active trial'
$proof=Use 4 '摄影怎么入手，给我一个建议';Command 4 approve $proof.MessageId
Check (@(Active)[0].Stage -eq 'adopted') 'later unrestricted conversation uses the trial and allows feedback'
Command 5 exclude $t.Supports[1];Check (!(Active)) 'correcting one source retracts dependent growth'
$role=[WhaleChat.RoleplayState]::new();$role.Status='active';$role.SessionId='synthetic'
$mixed='你可以不同意我，但今天先别点评这张照片。'
foreach($message in @([WhaleChat.ScopePolicy]::Classify($mixed,$role,$false),[WhaleChat.ScopePolicy]::Classify(('【剧情】'+$mixed+'【戏外】以后直接说。'),$role,$false))){
 Check (!$feedback.Invoke($null,@($message,$card,'none',$null,$false))) ('scope isolation '+$message.Scope)
}
$explicit=[WhaleChat.ScopePolicy]::Classify(('戏外：'+$mixed),$role,$false)
Check ($feedback.Invoke($null,@($explicit,$card,'none',$null,$false)).Quote -ceq '你可以不同意我') 'explicit outside-role permission uses canonical source offsets'
$locked=[WhaleChat.CompanionProfiles]::Read((Join-Path $dir 'defaults/persona.json'))
Check (!$locked.Deep.Learning.Enabled -and $locked.Deep.Learning.LockedDimensions.Count -eq 4 -and !$feedback.Invoke($null,@((User 0 $mixed),$locked,'none',$null,$false))) 'fresh default still disables learning and locks all four dimensions'
$plain=User 0 '你完全可以不同意我';$legacy=$feedback.Invoke($null,@($plain,$card,'none',$null,$false))
Check ($null -eq $legacy.QuoteStart -and $matchesSource.Invoke($null,@($legacy,$plain))) 'existing whole-quote format remains valid'
function Picture($color){
 $bmp=[Windows.Media.Imaging.WriteableBitmap]::new(1,1,96,96,[Windows.Media.PixelFormats]::Bgra32,$null)
 $bmp.WritePixels([Windows.Int32Rect]::new(0,0,1,1),[byte[]]@(10,$color,80,255),4,0)
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp));$ms=[IO.MemoryStream]::new()
 try{$encoder.Save($ms);[Convert]::ToBase64String($ms.ToArray())}finally{$ms.Dispose()}
}
Setup 'photos'
$one=User 0 '昨天分享的照片';$one.PhotoPreviews=@((Picture 24));$two=User 1 '这张给你看看';$two.PhotoPreviews=@((Picture 160))
$hold=User 2 $mixed;$hold.PhotoHoldSource=$two.MessageId;$rows=$store.Load();$rows.Add($one);$rows.Add($two);$rows.Add($hold);Save $rows $hold.When
$store=[WhaleChat.ChatStore]::new($path);$rows=$store.Load();$candidate=[WhaleChat.PhotoJournal].GetMethod('Candidate',$static)
Check ($candidate.Invoke($null,@($rows,$card,$hold.When.AddMinutes(2))).SourceId -eq $one.MessageId) 'after restart only the held photo is skipped by the journal'
Check ($candidate.Invoke($null,@($rows,$card,$hold.When.AddDays(1))).SourceId -eq $two.MessageId) 'next local calendar day releases the held photo'

