param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http,System.Web.Extensions
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
function Check($ok,$label){if(!$ok){throw "FAILED: $label"};Write-Host "PASS: $label"}
function Rows { [Collections.Generic.List[WhaleChat.Message]]::new() }
$card=[WhaleChat.PersonaCard]::new();$card.Self='喜欢细节、层次和留白；不喜欢猎奇';$card.Interests='观察日常'
$empty=[Collections.Generic.List[WhaleChat.Message]]::new()
$pairs=[Collections.Generic.List[object]]::new()
foreach($domain in @('摄影','阅读')) {
 foreach($n in 1..15) {
  $good="日常片段$n";$other="远方故事$n"
  $clue=@('生活细节','远近层次','适度留白')[($n-1)%3]
  $q1="${domain}：A《$good》：$clue；B《$other》：快速冲突。你会选哪个？我喜欢B。"
  $q2="${domain}：A《$other》：快速冲突；B《$good》：$clue。你会选哪个？我喜欢A。"
  $a=[WhaleChat.OwnTaste]::Choose($q1,$empty,$card);$b=[WhaleChat.OwnTaste]::Choose($q2,$empty,$card)
  $c=[WhaleChat.OwnTaste]::Choose($q1.Replace('我喜欢B','我喜欢A'),$empty,$card)
  $ok=$a.Selected -ge 0 -and $b.Selected -ge 0 -and $c.Selected -ge 0 -and $a.Options[$a.Selected] -eq $good -and $b.Options[$b.Selected] -eq $good -and $c.Options[$c.Selected] -eq $good
  Check $ok "paired $domain $n keeps own choice across option order and user disagreement"
  $pairs.Add(@{domain=$domain;case=$n;passed=$ok})
 }
}
function AddChoice($rows,$text,$day) {
 $u=[WhaleChat.Message]::new($true,$text);$u.When=$day
 $choice=[WhaleChat.OwnTaste]::Choose($text,$rows,$card)
 $a=[WhaleChat.Message]::new($false,'选择结果');$a.When=$day
 [WhaleChat.OwnTaste]::Record($u,$a,$choice,$rows);$rows.Add($u);$rows.Add($a)
 return $choice
}
$rows=[Collections.Generic.List[WhaleChat.Message]]::new();$now=[datetime]::UtcNow
$q='阅读：A《窗边随笔》：生活细节；B《夜路》：快速冲突。你会选哪本？我喜欢B。'
$decision=AddChoice $rows $q ($now.AddDays(-4))
$own=@([WhaleChat.OwnTaste]::Build($rows,$now)|Where-Object Subject -eq '窗边随笔')[0]
Check ($own.Stage -eq '候选' -and $own.Support.Count -eq 1) 'first choice remains a candidate'
Check (@([WhaleChat.PreferenceMemory]::Entries($rows))[0].PreferenceValue -eq '夜路') 'user preference is stored separately from own choice'
$null=AddChoice $rows $q ($now.AddDays(-3))
Check (@([WhaleChat.OwnTaste]::Evidence($rows,$now)).Count -eq 1) 'same comparison on another day does not reinforce itself'
$quoted=[WhaleChat.OwnTaste]::Choose(('复述上次的话：'+$q),$rows,$card)
Check ($null -eq $quoted) 'quoting a prior choice creates no new decision'
$q2='阅读：A《窗边随笔》：生活细节与留白；B《夜路》：快速冲突和追逐。你会选哪本？我喜欢B。'
$null=AddChoice $rows $q2 ($now.AddDays(-2))
$own=@([WhaleChat.OwnTaste]::Build($rows,$now)|Where-Object Subject -eq '窗边随笔')[0]
Check ($own.Stage -eq '新芽' -and $own.Support.Count -eq 2) 'two distinct dates and independent descriptions form a new branch'
$q3='阅读：A《窗边随笔》：猎奇冲突；B《夜路》：生活细节、层次与留白。你会选哪本？我喜欢A。'
$changed=AddChoice $rows $q3 ($now.AddDays(-1))
Check ($changed.Options[$changed.Selected] -eq '夜路') 'new concrete evidence can change a situated choice despite earlier preference'
$own=@([WhaleChat.OwnTaste]::Build($rows,$now)|Where-Object Subject -eq '窗边随笔')[0]
Check ($own.Support.Count -eq 2 -and $own.Counter.Count -eq 1 -and $own.Stage -eq '成枝') 'support and counterevidence remain inspectable together'
Check (@([WhaleChat.OwnTaste]::Build($rows,$now.AddDays(30))|Where-Object Subject -eq '窗边随笔')[0].Stage -eq '休眠') 'unsupported preference rests after elapsed time'
Check (@([WhaleChat.OwnTaste]::Build($rows,$now.AddDays(200))|Where-Object Subject -eq '窗边随笔')[0].Stage -eq '已淡去') 'long absence fades evidence without inventing relationship harm'
$neutral=[WhaleChat.OwnTaste]::Choose('阅读：A《南岸》：旅行片段；B《北岸》：旅途记录。你会选哪本？我喜欢B。',$empty,$card)
Check ($neutral.Selected -eq -1) 'no evidence permits uncertainty instead of agreeing or opposing'
$agree=[WhaleChat.OwnTaste]::Choose('阅读：A《南岸》：生活细节；B《北岸》：快速冲突。你会选哪本？我喜欢A。',$empty,$card)
Check ($agree.Selected -eq $agree.UserPick) 'genuine agreement is allowed'
$negated=[WhaleChat.OwnTaste]::Choose('阅读：A《速读笔记》：缺少细节；B《树下书信》：适度留白。你会选哪本？',$empty,$card)
Check ($negated.Options[$negated.Selected] -eq '树下书信') 'negated feature is not treated as supporting evidence'
$negativeRows=[Collections.Generic.List[WhaleChat.Message]]::new()
$null=AddChoice $negativeRows '阅读：A《安静日记》：生活细节；B《怪谈集》：猎奇故事。你会选哪本？' ($now.AddDays(-1))
Check (@([WhaleChat.OwnTaste]::Build($negativeRows,$now)|Where-Object Subject -eq '怪谈集')[0].Direction -eq '倾向避开') 'avoidance requires explicit personal aversion evidence'
Check (@([WhaleChat.OwnTaste]::Build($rows,$now)|Where-Object Subject -eq '夜路')[0].Direction -ne '倾向避开') 'an ordinary unselected option is not converted into dislike'
$dir=Join-Path $PWD ('build\own-cases-'+[guid]::NewGuid().ToString('N'));$null=New-Item -ItemType Directory -Path $dir
$file=Join-Path $dir 'conversation.json';$store=[WhaleChat.ChatStore]::new($file);$store.Save($rows)
$restored=$store.Load()
Check (@([WhaleChat.PreferenceRecall]::Find('给我选书',$restored)).Count -gt 0) 'book recommendation retrieves user preference outside explicit category wording'
Check (@([WhaleChat.OwnTaste]::Evidence($restored,$now)).Count -eq 3) 'choice evidence survives save and restart'
$before=[WhaleChat.OwnTaste]::Build($restored,$now)|Select-Object Domain,Subject,Stage,Direction,Strength,Confidence|ConvertTo-Json -Compress
$pref=@([WhaleChat.PreferenceMemory]::Entries($restored))[0]
$store.ReviseMemory('user-taste-change',$pref.PreferenceId,$pref.Revision,'别的书',$false,$false)
$after=[WhaleChat.OwnTaste]::Build($store.Load(),$now)|Select-Object Domain,Subject,Stage,Direction,Strength,Confidence|ConvertTo-Json -Compress
Check ($before -eq $after) 'editing user taste does not rewrite own evidence or stance'
$next=$store.Load();$evidence=@([WhaleChat.OwnTaste]::Evidence($next,$now))[0];$id=$evidence.OwnChoice.Id
$null=[WhaleChat.OwnTaste]::Revoke($next,$id)
$lock=[IO.File]::Open($file,'Open','Read','Read');$failed=$false
try{$store.Save($next)}catch{$failed=$true}finally{$lock.Dispose()}
Check ($failed -and @([WhaleChat.OwnTaste]::Evidence($store.Load(),$now)).Count -eq 3) 'failed evidence removal does not publish changed stance'
$store.Save($next)
Check (@([WhaleChat.OwnTaste]::Evidence($store.Load(),$now)).Count -eq 2) 'removing one source recomputes stance from remaining evidence'
$next=$store.Load();foreach($e in @([WhaleChat.OwnTaste]::Evidence($next,$now))){$null=[WhaleChat.OwnTaste]::Revoke($next,$e.OwnChoice.Id)};$store.Save($next)
Check (@([WhaleChat.OwnTaste]::Build($store.Load(),$now)).Count -eq 0) 'removing all evidence withdraws inference after restart'
Check (![WhaleChat.OwnTaste]::Context($store.Load(),'阅读',$now)) 'revoked own inference leaves model context'
# Production WPF path, including retry and same-source ownership isolation.
$ui=[WhaleChat.ChatStore]::new((Join-Path $dir 'desktop.json'))
function OpenChat {
 $script:chat=[WhaleChat.ChatWindow]::new($ui,[WhaleChat.LocalDemo]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false;$w.Show()
}
function Click($name){$w.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
function Say($text){$w.FindName('Draft').Text=$text;Click Send;return $ui.Load()[-1].Text}
try {
 OpenChat;$reply=Say $q
 Check ($reply.Contains('窗边随笔') -and $reply.Contains('这是你的选择') -and $reply.Contains('夜路')) 'desktop response accurately distinguishes both owners'
 $saved=$ui.Load();Check (@([WhaleChat.OwnTaste]::Evidence($saved,[datetime]::UtcNow)).Count -eq 1) 'desktop commits source and choice in one transaction'
 $reply=Say '我更喜欢《窗边随笔》'
 Check (@([WhaleChat.PreferenceMemory]::Entries($ui.Load()))[0].PreferenceValue -eq '窗边随笔') 'subsequent user change updates only user profile'
 Check (@([WhaleChat.OwnTaste]::Evidence($ui.Load(),[datetime]::UtcNow)).Count -eq 1) 'polite agreement creates no independent own evidence'
 $w.Close();OpenChat;$reply=Say '阅读上你自己更喜欢哪本？'
 Check ($reply.Contains('窗边随笔') -and $reply.Contains('初步')) 'reopened chat explains own candidate with calibrated certainty'
 Click ConsoleOpen;Click NearToggle
 $nearObject=$chat.GetType().GetField('near','Instance,NonPublic').GetValue($chat);$near=$nearObject.GetType().GetProperty('View',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($nearObject)
 $near.FindName('CharacterTabs').SelectedIndex=3;$w.UpdateLayout()
 $groups=@($near.FindName('SelfPortrait').Children)
 Check ($groups.Count -ge 2) 'self portrait exposes both support and alternative outcomes'
 $group=$groups[0];$expander=@($group.Content.Children|Where-Object {$_ -is [Windows.Controls.Expander]})[0];$expander.IsExpanded=$true
 $button=@($expander.Content.Children|Where-Object {$_ -is [Windows.Controls.Button]})[0]
 $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
 Check (@([WhaleChat.OwnTaste]::Evidence($ui.Load(),[datetime]::UtcNow)).Count -eq 1) 'first removal click only confirms'
 $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
 Check (@([WhaleChat.OwnTaste]::Evidence($ui.Load(),[datetime]::UtcNow)).Count -eq 0) 'confirmed source removal recomputes desktop profile'
 $payload=[WhaleChat.ChatApi].GetMethod('Payload',[Reflection.BindingFlags]'Static,NonPublic')
 $body=$payload.Invoke($null,@([WhaleChat.ModelSettings]::new(),'说说阅读',$ui.Load(),$false))
 Check (!$body.Contains('我自己目前更想选') -and !$body.Contains('我自己想先选')) 'revoked evidence also invalidates earlier own summaries in actual model payload'
}finally{if($w){$w.Close()}}
$pairs|ConvertTo-Json -Depth 6|Set-Content (Join-Path $dir 'development-pairs.json') -Encoding UTF8
Write-Host ('FIXTURE_DIR='+$dir)
