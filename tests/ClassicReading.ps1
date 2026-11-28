param([string]$Binary='build/WhaleChat.PowerShell.dll',[string]$Report='ClassicReading-Acceptance.json')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$release=(Resolve-Path (Join-Path $root $Binary)).Path
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $release
$asm=[WhaleChat.ChatStore].Assembly
$dir=Join-Path $root ('build/classic-reading-'+[guid]::NewGuid().ToString('N'))
$static=[Reflection.BindingFlags]'Static,NonPublic'
$members=[Reflection.BindingFlags]'Instance,NonPublic'
$catalog=$asm.GetType('WhaleChat.ClassicShelf').GetMethod('Create',$static).Invoke($null,$null)
$taste=$asm.GetType('WhaleChat.ReadingTaste')
$slow=$asm.GetType('WhaleChat.SlowReading')
$checks=[Collections.Generic.List[string]]::new()
function Check($ok,$msg){if(!$ok){throw $msg};$checks.Add($msg)}
function F($o,$k){return $o.GetType().GetField($k,$members).GetValue($o)}
$hashes=@('4a321ce470c1fd4f5f213d811f2ca586e95edc5b1a303aa0ef64bf6915a63369','948ce33a3cf5404f8eec8fcdd59b674e5424e5996157d30153f3efc645e31e45','d2184965f6d7ec33a31fc3d9ee6cbc0757fe9f90e00e7286b857919caf489202','a4d67102688197ea57fd6d5b25553eeaab41cbc60b6b832f01cfbdac66bc4aca','33fd94d50ea9fe0301e44bb5c47a6d7ba7e64b43515ebd47693461a47bb7d0ed','5c928639c05c58e92b39a2591b7415f4de99fceac2ae0e085aaac5ed460f4ec4')
$sha=[Security.Cryptography.SHA256]::Create()
try{for($i=0;$i -lt $catalog.Count;$i++){
 $b=$catalog[$i];$parts=F $b Parts;$title=F $b Title
 $texts=foreach($p in $parts){$txt=F $p Text;Check ($txt.Contains((F $p Quote))) "$title 引句属于本节";$txt}
 $digest=[BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($texts -join '')))).Replace('-','')
 Check ($parts.Count -eq 7 -and $digest -eq $hashes[$i] -and (F $b Edition) -match 'oldid=\d+') "$title 七节可以还原到核对过的全文"
}}finally{$sha.Dispose()}
function NewCase($name,$interest,$enable){
 $s=[WhaleChat.ChatStore]::new((Join-Path $dir ($name+'/conversation.json')))
 $c=[WhaleChat.WhalePersona]::Apply([WhaleChat.CompanionProfiles]::Read($s.CardPath));$c.Self=$c.Interests=$interest
 if($enable){$c.Deep.Learning.Enabled=$true;$c.Deep.Learning.LockedDimensions=@('initiative','directness','draft-sharing')}
 $null=[WhaleChat.CompanionProfiles]::SaveUser($s.CardPath,$c,$c.ProfileRevisionId,'isolated')
 return $s
}
$a=[WhaleChat.AttentionSnapshot]::new();$a.Foreground=$false
$start=[datetime]::UtcNow.Date.AddDays(-65).AddHours(8)
function Day($s,$i){
 $t=$start.AddDays($i);$ss=[WhaleChat.CompanionSession]::new($s,[G3Vectors]::new())
 try{$ss.Reload();$ss.Touch($t.AddMinutes(-5));$result=$ss.Tick($t,$a);if($result.Error){throw $result.Error}}
 finally{$ss.Dispose()}
}
function PickId($rows,$card,$now){
 $pages=$slow.GetMethod('Pages',$static).Invoke($null,(,$rows))
 $pick=$taste.GetMethod('Choose',$static).Invoke($null,@($rows,$card,$pages,$now))
 return (F (F $pick Book) Id)
}
$s=NewCase 'growth' '我爱读书，也爱反思。' $true
$card=[WhaleChat.CompanionProfiles]::Read($s.CardPath);$cardHash=(Get-FileHash $s.CardPath).Hash
foreach($i in 0..6){Day $s $i}
$rows=$s.Load();$notes=@($rows|Where-Object Reading);$first=$notes[0]
Check ($notes.Count -eq 7 -and $first.Reading.Candidates.Count -eq $asm.GetType('WhaleChat.ReadingBook').GetField('Shelf',$static).GetValue($null).Length -and $notes[-1].Reading.RevisitedId -ceq $first.MessageId) '首篇独立选择、逐日阅读、回看同篇开头'
$learned=PickId $rows $card $start.AddDays(9)
$control=$s.Load();($control|Where-Object Reading|Select-Object -First 1).Reading.Candidates=$null
$without=PickId $control $card $start.AddDays(9)
Check ($learned -eq 'peach-classic-v1' -and $without -eq 'cliff-classic-v1') '同一剩余书架、同一人格，仅移除自主选择证据会改变下次选书'
$control=$s.Load();($control|Where-Object Reading|Select-Object -First 1).Reading.Candidates=@($first.Reading.Book)
Check ((PickId $control $card $start.AddDays(9)) -ceq $without) '没有其他书可挑时不能推断她偏爱此类'
$m=[WhaleChat.Message]::new($true,'我最喜欢写景，我不喜欢追问缘由。');$m.When=$start.AddDays(7);$rows.Add($m);$s.Save($rows)
Check ((PickId $s.Load() $card $start.AddDays(9)) -ceq $learned) '用户的读书口味不会替她投票'
foreach($i in 7..24){Day $s $i}
$rows=$s.Load();$active=[WhaleChat.GrowthEngine]::Active($rows,$card)
$notes=@($rows|Where-Object Reading);$opens=@($notes|Where-Object {$_.Reading.Part -eq 0})
Check ($opens[1].Reading.Book -ceq $learned -and $opens[1].Reading.PickReason -match '石钟山记') '重启后沿着第一篇的兴趣选下一篇并保存依据'
Check ($active.Count -eq 1 -and $active[0].Origin -eq 'classic-rereading' -and $active[0].Field -eq 'exploration' -and $active[0].After -le 0.02 -and $active[0].Supports.Count -eq 3 -and $active[0].Contexts.Count -ge 2) '三篇跨日重读才产生一个受限的探索倾向试行'
$trial=$active[0]
Check (@($rows|Where-Object {$_.Growth -and $_.When -lt $notes[-1].When}).Count -eq 0) '前两篇与未读完的第三篇没有提早触发试行'
$alt=NewCase 'everyday' '我喜欢阅读和生活细节，也关注日常与人情。' $false
foreach($i in 0..6){Day $alt $i}
$altRows=$alt.Load();$altNotes=@($altRows|Where-Object Reading)
Check ($altNotes[0].Reading.Book -eq 'pavilion-classic-v1' -and !$altNotes[-1].Reading.InfluenceProfile) '不同性格从另一篇开始，默认开关下只积累阅读记录'
$locked=[WhaleChat.CompanionProfiles]::Read($s.CardPath);$locked.Deep.Learning.LockedDimensions=@('exploration')
Check ([WhaleChat.GrowthEngine]::Active($rows,$locked).Count -eq 0) '锁定该维度立即阻止表现迁移'
$chat=[WhaleChat.ChatWindow]::new($s,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new());$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
try{
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
 Say '你的阅读口味是什么？' $false;$spoken=$s.Load()[-1].Text
 Check ($spoken -match '为什么会这样' -and $spoken -match '石钟山记' -and $spoken -match '桃花源记') '聊天能按作品解释形成的阅读倾向'
 Say '为什么先挑这篇？' $false
 Check ($s.Load()[-1].ReadingLink -ceq $opens[-1].MessageId) '聊天能回溯选书时的记录'
 Say '同事一直没回消息，你觉得他是不是生气了？' $false;$effect=$s.Load()[-1]
 Check ($effect.GrowthUse -ceq $trial.Series -and $effect.Text -match '回复节奏') '普通聊天实际用出阅读试行，能追溯到三次重读'
 Click $w ConsoleOpen;Click $w NearToggle;Pump
 $near=$chat.GetType().GetField('near',$members).GetValue($chat)
 $view=$near.GetType().GetProperty('View',$members).GetValue($near,$null)
 $view.FindName('StatusTab').IsSelected=$true;$view.FindName('ReadingNotebook').IsExpanded=$true;Pump
 $notebook=$view.FindName('ReadingNotes').Text
 Check ($notebook.Contains('苏轼') -and $notebook.Contains('oldid=10667391') -and $notebook.Contains($first.Reading.PickReason) -and $view.FindName('ReadingStatus').Text.Contains('追问缘由')) '近况显示全文来源、选读缘由和可回顾的倾向'
 $view.FindName('TimelineTab').IsSelected=$true;Pump
 $view.FindName('TimelineCategory').SelectedItem='成长候选';Pump
 $moments=@($view.FindName('TimelineEntries').Children|Where-Object {$_ -is [Windows.Controls.Expander] -and $_.Header.Children[1].Text -match '重读《'})
 Check ($moments.Count -eq 3) '成长历程逐篇列出三次可追溯的阅读观察'
}finally{$w.Close()}
$ss=[WhaleChat.CompanionSession]::new($s,[G3Vectors]::new())
try{$ss.Reload();$ss.CorrectGrowth('exclude',$trial.Supports[0],$card.ProfileRevisionId)}finally{$ss.Dispose()}
$rows=$s.Load();Check ([WhaleChat.GrowthEngine]::Active($rows,$card).Count -eq 0 -and @($rows|Where-Object {$_.Growth.Stage -eq 'withdrawn'}).Count -eq 1) '排除一个依据后，重启撤回整次人格试行'
Check (($taste.GetMethod('Tell',$static).Invoke($null,@($rows,[datetime]::UtcNow))) -ceq $spoken) '排除人格影响依据仍保留她自己的阅读喜好'
$legacy=NewCase 'legacy' '我喜欢文学' $false
$old=$legacy.Load();$bookmark=[WhaleChat.Message]::new($true,'');$bookmark.ConsoleEvent=$true;$bookmark.Owner='character';$bookmark.When=$start
$bookmark.DecisionKind='ReadingPage';$bookmark.DecisionOutcome='committed';$bookmark.DecisionId='read:key-v1:0'
$bookmark.Reading=[WhaleChat.ReadingPage]::new();$bookmark.Reading.Book='key-v1';$bookmark.Reading.Part=0;$bookmark.Reading.Quote='钥匙的齿朝着屋里。';$bookmark.Reading.Feeling='他还会回来吗？'
$old.Add($bookmark);$legacy.Save($old);Day $legacy 1
$continued=@($legacy.Load()|Where-Object Reading)
Check ($continued.Count -eq 2 -and $continued[1].Reading.Book -eq 'key-v1' -and $continued[1].Reading.Part -eq 1 -and !$continued[0].Reading.Candidates) '旧版只有书签的存档会从同一原作下一节续读'
$default=NewCase 'defaults' '我爱读书，也爱反思。' $false
foreach($i in 0..24){Day $default $i}
$dr=$default.Load();$dc=[WhaleChat.CompanionProfiles]::Read($default.CardPath)
Check (!$dc.Deep.Learning.Enabled -and $dc.Deep.Learning.LockedDimensions.Count -eq 4 -and @($dr|Where-Object {$_.Reading.RevisitedId}).Count -ge 3 -and @($dr|Where-Object {$_.Growth -or $_.Reading.InfluenceProfile}).Count -eq 0) '三篇重读在默认设定下也不会触发成长或累计待解锁的人格依据'
Check ((Get-FileHash $s.CardPath).Hash -ceq $cardHash) '深层基础卡未被改写'
[ordered]@{binary=(Get-FileHash $release).Hash;clock='simulated local active days with process-level session reloads';checks=$checks;chosen=@($opens|% {$_.Reading.Book});counterfactual=$without;trial=$trial;answer=$effect.Text;taste=$spoken}|ConvertTo-Json -Depth 6|Set-Content -Encoding utf8 (Join-Path (Join-Path $root 'build') $Report)
Write-Host ($checks.Count.ToString()+' classic reading checks passed')
