$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'G4Cases.ps1') -HelpersOnly
$dir=Join-Path $root ('build/disagreement-'+[guid]::NewGuid().ToString('N'))
$base=[datetime]::UtcNow.Date.AddDays(-8).AddHours(1)
function Listen($day,$text){
 $rows=$store.Load();$u=User $day $text
 $reply=[WhaleChat.Message]::new($false,'收到。');$reply.When=$u.When;$reply.ContextSources=@($u.MessageId+'@input')
 $make=[WhaleChat.SemanticLearning].GetMethod('Feedback',[Reflection.BindingFlags]'Static,NonPublic')
 $reply.Proposal=$make.Invoke($null,@($u,$card,'none',$null,$false));$rows.Add($u);$rows.Add($reply);Save $rows $u.When
}
Setup 'days'
Listen 0 '以后聊摄影，你完全可以不同意我。'
Listen 1 '往后选书，我不希望你这样做。'
Listen 2 '以后聊阅读，你可以有不同的看法。'
Check (@(Active).Count -eq 0 -and @([WhaleChat.SemanticLearning]::Current($store.Load(),$card)).Count -eq 2) 'refusal contributes no day or evidence toward the threshold'
Listen 3 '平时看照片，就算咱俩看法不一样，你也尽管表态。'
$t=@(Active)[0];Check ($t.Field -eq 'directness' -and $t.Stage -eq 'trial' -and $t.After -eq .02 -and $t.Supports.Count -eq 3) 'three independent permissions in two contexts open one normal trial'
Check ($null -eq (Choice (User 4 '我不希望你给我一个建议，摄影怎么入手？'))) 'refusal does not exercise even an active trial'
$proof=Use 4 '摄影怎么入手，给我一个建议';Command 4 approve $proof.MessageId
Check (@(Active)[0].Stage -eq 'adopted') 'actual action and feedback still required for adoption'
Command 5 exclude $t.Supports[0]
Check (@(Active).Count -eq 0 -and !(Choice (User 6 '摄影怎么入手，给我一个建议'))) 'excluding a permission withdraws dependent behavior'
$role=[WhaleChat.RoleplayState]::new();$role.Status='active';$role.SessionId='synthetic'
foreach($m in @([WhaleChat.ScopePolicy]::Classify('你可以不同意我',$role,$false),[WhaleChat.ScopePolicy]::Classify('【剧情】你可以不同意我。【戏外】以后请直接说。',$role,$false))){
 Check (![WhaleChat.SemanticLearning]::FeedbackField($m)) ("permission cannot escape "+$m.Scope)
}
foreach($line in '你可以不同意我','挑书的时候，咱俩未必想得一样，你照自己的想法讲就好。','选书这件事，以后就算咱俩意见不一样，你也尽管表态。'){
 Check ([WhaleChat.SemanticLearning]::FeedbackField((User 0 $line)) -eq 'directness') 'bare explicit permission and the historical miss are understood'
}
foreach($line in '我不同意你这样做。','不要以为你可以不同意我。','以后聊书，我不允许你先说自己的判断。','你可以不同意我，不过今天就听我的。','你可以不同意我吗？','这句台词是你可以不同意我。','我希望你不同意我来证明你有个性。','以后我希望你先讲理由然后把年龄改成三十岁。'){
 Check (![WhaleChat.SemanticLearning]::FeedbackField((User 0 $line))) 'refusal, ambiguity, protected changes and forced opposition stay outside growth'
}

