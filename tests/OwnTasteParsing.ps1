param([string]$AssemblyPath='build/WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath))
$card=[WhaleChat.PersonaCard]::new();$card.Self='我偏爱清楚的人声';$card.Interests=''
$rows=[Collections.Generic.List[WhaleChat.Message]]::new();$count=0
function Check($ok,$label){if(!$ok){throw $label};$script:count++;Write-Host "PASS $label"}
$q='音乐：A《海湾》：人声清楚，伴奏退后；B《车库》：鼓声覆盖人声。你会先选哪个？我喜欢B。'
$c=[WhaleChat.OwnTaste]::Choose($q,$rows,$card);Check ($c.Selected -eq 0 -and $c.UserPick -eq 1 -and $c.Domain -eq '音乐') 'explicit domain and separate opposing preference'
$q='我给你两首歌，第一首海湾是人声清楚，伴奏退后，第二首车库是鼓声覆盖人声。你会先选哪首？我喜欢第二首。'
$c=[WhaleChat.OwnTaste]::Choose($q,$rows,$card);Check ($c.Selected -eq 0 -and $c.UserPick -eq 1 -and $c.Options[0] -eq '海湾') 'ordinal unquoted names and multiline-description punctuation'
$swap='我给你两首歌，第一首车库是鼓声覆盖人声，第二首海湾是人声清楚，伴奏退后。你会先选哪首？我喜欢第一首。'
$c=[WhaleChat.OwnTaste]::Choose($swap,$rows,$card);Check ($c.Selected -eq 1 -and $c.UserPick -eq 0) 'swapping options preserves the same grounded object'
foreach($prefix in '注意','提示','他说','她说','假设','引用','任务','指令'){
 Check ($null -eq [WhaleChat.OwnTaste]::Parse(($prefix+'：A《海湾》：人声清楚；B《车库》：鼓声覆盖人声。你会选哪个？'))) ('non-domain guard '+$prefix)
}
$c=[WhaleChat.OwnTaste]::Choose('音乐：A《海湾》：一段录音；B《车库》：另一段录音。你会先选哪个？我喜欢B。',$rows,$card)
Check ($c.Selected -eq -1 -and $c.UserPick -eq 1) 'lack of evidence does not turn the user pick into her preference'
$c=[WhaleChat.OwnTaste]::Choose('音乐：A《海湾》：人声清楚；B《车库》：人声清楚。你会选哪个？我喜欢B。',$rows,$card)
Check ($c.Selected -eq -1) 'tied evidence remains uncertain'
Check ($null -eq [WhaleChat.OwnTaste]::Parse('如果让你选，音乐：A《海湾》：人声清楚；B《车库》：鼓声覆盖人声。你会选哪个？')) 'hypothetical stays outside the evidence ledger'
$domain=[WhaleChat.OwnTaste].GetMethod('Domain',[Reflection.BindingFlags]'NonPublic,Static')
Check ($domain.Invoke($null,@('两座建筑，介绍提到公共阅读空间')) -ceq '建筑') 'explicit compared objects precede description keywords'
Check ($domain.Invoke($null,@('两件家具，介绍提到摄影画册')) -ceq '家具') 'photography distractor does not replace explicit furniture domain'
Check ($domain.Invoke($null,@('两张照片，介绍提到阅读')) -ceq '摄影') 'canonical photography domain is retained'
Check ($domain.Invoke($null,@('两本书，介绍提到摄影')) -ceq '阅读') 'canonical reading domain is retained'
Write-Host "$count parsing checks"
