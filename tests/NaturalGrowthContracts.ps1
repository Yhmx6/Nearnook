$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Add-Type -AssemblyName PresentationFramework,System.Web.Extensions
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.PowerShell.dll'))
$unpack=$asm.GetType('WhaleChat.DialogueLearning').GetMethod('UnpackWithGrowth',[Reflection.BindingFlags]'NonPublic,Static')
function Verify($ok,$label){if(!$ok){throw "FAIL $label"};Write-Output "PASS: $label"}
function Parse($content){$arguments=@($content.ToString(),$null,$null);$public=$unpack.Invoke($null,$arguments);[pscustomobject]@{public=$public;fields=$arguments[2]}}
$quote='以后选书我希望你直接一点。'
$m=[WhaleChat.Message]::new($true,$quote)
$folder=Join-Path $root ('build/natural-contracts-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $folder 'conversation.json'))
$card=[WhaleChat.CompanionProfiles]::Read($store.CardPath)
$proposal=[WhaleChat.SemanticLearning].GetMethod('Feedback',[Reflection.BindingFlags]'NonPublic,Static')
$good=[ordered]@{field='directness';direction='increase';quote=$quote;sourceId=$m.MessageId;profileId=$card.ProfileRevisionId}
$public='好，选书时我先说看法。'
$body=[ordered]@{whale_reply=$public;memory=$null;growth=$good}|ConvertTo-Json -Depth 4 -Compress
$escaped=(ConvertTo-Json -InputObject $body -Compress);$escaped=$escaped.Substring(1,$escaped.Length-2)
foreach($entry in @($body,($public+[Environment]::NewLine+$body),$escaped)){
 $parsed=Parse $entry
 Verify ($parsed.public -ceq $public -and $parsed.fields['sourceId'] -ceq $m.MessageId) 'public response and source survive a supported envelope'
}
Verify (!$card.Deep.Learning.Enabled -and $card.Deep.Learning.LockedDimensions.Count -eq 4) 'automatic growth remains off and all four dimensions locked by default'
$parsed=Parse $body
Verify (!$proposal.Invoke($null,@($m,$card,'none',$parsed.fields,$true))) 'valid provider envelope cannot override dimension lock'
$card.Deep.Learning.LockedDimensions=@()
foreach($k in 'sourceId','profileId','quote','field','direction'){
 $parsed=Parse $body;$parsed.fields[$k]='wrong'
 Verify (!$proposal.Invoke($null,@($m,$card,'none',$parsed.fields,$true))) ("reject mismatched "+$k)
}
Verify (!(Parse ('引用的例子'+[Environment]::NewLine+$body)).fields) 'unrelated prefix cannot authorize nested metadata'
Verify (!(Parse $public).fields -and !(Parse '{"whale_reply":"好","growth":null}').fields) 'plain or null replies create no model candidate'
foreach($scope in 'roleplay','unknown','legacy-unscoped'){
 $m.Scope=$scope;Verify (![WhaleChat.SemanticLearning]::FeedbackField($m)) ("ineligible scope "+$scope)
}
foreach($s in '平常我自己先开口就好。','如果以后你可以先开口会怎样？','以后我希望你直接一点并改年龄。','同事希望你以后聊照片时开门见山。'){
 $x=[WhaleChat.Message]::new($true,$s);Verify (![WhaleChat.SemanticLearning]::FeedbackField($x)) 'non-companion intent and protected identity excluded'
}

