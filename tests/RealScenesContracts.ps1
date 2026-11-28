$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'G4Cases.ps1') -HelpersOnly
$static=[Reflection.BindingFlags]'Static,NonPublic'
$unpack=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.DialogueLearning').GetMethod('UnpackPhotoReply',$static)
$broken='{"whale_reply":"收到两张照片。","memory":{"name":"不要采纳"},"photo_descriptions":["路旁的大树","水边的小船"],"photo_cues":[["树"],[["船"]]}'
$inputs=[object[]]@($broken,$null,$null,$null,$null,$true)
$public=$unpack.Invoke($null,$inputs)
Check ($public -ceq '收到两张照片。' -and $inputs[3].Count -eq 2 -and !$inputs[1] -and !$inputs[2] -and !$inputs[4]) 'invalid optional visual tail preserves only the completed public reply and indexed captions'
foreach($bad in @('{"whale_reply":1,"photo_cues":[[[}', '{"whale_reply":"p","photo_descriptions":["broken,"photo_cues":[[[}')){
 $threw=$false;try{$null=$unpack.Invoke($null,@($bad,$null,$null,$null,$null,$true))}catch{$threw=$true}
 Check $threw 'malformed public content cannot be recovered as evidence'
}
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
function Photo($a,$b){$m=[WhaleChat.Message]::new($true,'两幅照片');$m.PhotoPreviews=@(('img'+$m.MessageId),('other'+$m.MessageId));$m.PhotoDescriptions=@($a,$b);$rows.Add($m);return $m}
$ref=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.PhotoReference')
$mix=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.MixedIntent')
function Chat($text){$m=[WhaleChat.Message]::new($true,$text);$b=$mix.GetMethod('Read',$static).Invoke($null,@($text));$null=$ref.GetMethod('Resolve',$static).Invoke($null,@($rows,$m,$b,$null,$null));$rows.Add($m);return $m.PhotoChange}
$first=Photo '木船旁一盏灯笼' '沙滩上的球'
$second=Photo '黑船边也有灯笼' '车站上有三把伞'
$third=Photo '黄伞下有人排队' '白墙和一扇蓝色的门'
$e=Chat '有灯笼的那张先别点评。'
Check ($e.Action -eq 'ask-pause' -and $e.Keys.Count -eq 2 -and $e.Keys[0] -notlike ($third.MessageId+'*')) 'two older batches both qualify while the newest does not'
$e=Chat '我指的是木船那张。'
Check ($e.Action -eq 'pause' -and $e.Keys[0].StartsWith($first.MessageId+':0:')) 'confirmation keeps the older sharing identity'
$e=Chat '上一批里有灯笼的那张先别评。'
Check ($e.Action -eq 'pause' -and $e.Keys[0].StartsWith($second.MessageId+':0:')) 'explicit preceding batch narrows the search'
$e=Chat '这组里有黄伞的那张先别评。'
Check ($e.Action -eq 'pause' -and $e.Keys.Count -eq 1 -and $e.Keys[0].StartsWith($third.MessageId+':0:')) 'a singular reference inside this batch cannot pause the whole group'
$e=Chat '最早那批灯笼那张可以聊了。'
Check ($e.Action -eq 'resume' -and $e.Keys.Count -eq 1 -and $e.Keys[0].StartsWith($first.MessageId+':0:')) 'explicit earliest batch reopens only that image'
$rail=Photo '铁路旁是橙红车头，后方连着多节车厢' '弯曲铁轨经过一座空桥'
$namedTrain=Photo '一列旅客列车经过厂房' '码头停着小船'
$e=Chat '拍到列车的那张先别点评。'
Check ($e.Action -eq 'ask-pause' -and $e.Keys.Count -eq 2 -and ($e.Keys -like ($rail.MessageId+':0:*')) -and !($e.Keys -like ($rail.MessageId+':1:*'))) 'railway plus carriages competes with a named train; bare tracks do not'
$fourth=Photo '' '山谷'
$e=Chat '有灯笼的那张可以聊了。'
Check ($e.Action -eq 'ask-resume' -and $e.Keys.Count -eq 3) 'unlabeled legacy image remains a possible candidate beside both known matches'
$fourth.PhotoAllowed=$false;$second.PhotoAllowed=$false
$e=Chat '有灯笼的那张先不聊。'
Check ($e.Action -eq 'pause' -and $e.Keys.Count -eq 1 -and $e.Keys[0].StartsWith($first.MessageId+':0:')) 'withdrawn batches cannot be rebound'
