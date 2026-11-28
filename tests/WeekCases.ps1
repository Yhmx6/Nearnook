# Synthetic records and an injectable 'now' check calendar edges independently of today's clock.
$fixed=[datetime]::SpecifyKind([datetime]'2028-03-01 23:50:00','Local').ToUniversalTime()
$testRows=[Collections.Generic.List[WhaleChat.Message]]::new()
function AddMemoryPair($rows,$when,$text,$answer) {
    $u=[WhaleChat.Message]::new($true,$text); $u.When=$when; $rows.Add($u)
    $a=[WhaleChat.Message]::new($false,$answer); $a.When=$when; $rows.Add($a)
}
function AtTime($text,$when,$history) {
    $u=[WhaleChat.Message]::new($true,$text); $u.When=$when
    return [WhaleChat.MemoryCycle]::Respond($u,$history)
}
Check ((AtTime '昨天是几号？' $fixed $testRows).Contains('2028年2月29日')) 'yesterday handles leap-day boundary'
Check ((AtTime '半小时后是几点' $fixed $testRows).Contains('3月2日 00:20')) 'elapsed time crosses midnight with correct date'
Check ((AtTime '半公斤是多少克' $fixed $testRows) -eq '半公斤等于500克。') 'basic metric commonsense works offline'
Check ((AtTime '一周有几天' $fixed $testRows).Contains('7天')) 'calendar week commonsense'
AddMemoryPair $testRows $fixed.ToLocalTime().Date.AddDays(-7).AddHours(23).ToUniversalTime() '已过窗口' '收到'
AddMemoryPair $testRows $fixed.ToLocalTime().Date.AddDays(-6).ToUniversalTime() '青鸟车票' '知道了'
foreach ($k in 1..35) {AddMemoryPair $testRows $fixed.AddMinutes(-$k) "日常 $k" ('海'*480)}
$selected=[WhaleChat.MemoryCycle]::Recent($testRows,$fixed,'青鸟车票')
Check (($selected.Text -contains '青鸟车票') -and !($selected.Text -contains '已过窗口') -and ($selected.Text -join '').Length -le 12000) 'dense week selects relevant first day within budget and excludes day eight'
$prior=[datetime]::SpecifyKind([datetime]'2028-02-23 10:00:00','Local').ToUniversalTime()
AddMemoryPair $testRows $prior '昨天我通过了摄影考试' '恭喜'
AddMemoryPair $testRows $prior '昨天我通过了摄影考试' '真好'
AddMemoryPair $testRows $prior '希望我通过了模拟考试' '陪你等'
Check ([WhaleChat.MemoryCycle]::Advance($testRows,$fixed)) 'older eligible source is consolidated'
$long=@($testRows | Where-Object MemoryTier -eq 'long')
Check ($long.Count -eq 1 -and $long[0].MemoryName -eq '摄影考试' -and $long[0].MemoryDate -eq '2028-02-22') 'same event merges and yesterday is anchored to original date'
Check (![WhaleChat.MemoryCycle]::Advance($testRows,$fixed.AddDays(1))) 'repeated consolidation is idempotent'
$expiryRows=[Collections.Generic.List[WhaleChat.Message]]::new($testRows)
$null=AtTime '回忆往事：摄影考试' $fixed.AddDays(150) $expiryRows
$null=[WhaleChat.MemoryCycle]::Advance($expiryRows,$fixed.AddDays(181))
Check (@($expiryRows | Where-Object MemoryTier -eq 'long').Count -eq 1) 'explicit recall renews a long-term memory'
$null=[WhaleChat.MemoryCycle]::Advance($expiryRows,$fixed.AddDays(331))
Check (@($expiryRows | Where-Object MemoryTier -eq 'long').Count -eq 0 -and ![WhaleChat.MemoryCycle]::Advance($expiryRows,$fixed.AddDays(332))) 'inactive long memory fades without regenerating from the transcript'
Check (!(AtTime '回忆往事：模拟考试' $fixed $testRows).Contains('通过了模拟考试')) 'a wish is not stored as an outcome'

# Natural event dates and stale retrieval results.
$dated=[Collections.Generic.List[WhaleChat.Message]]::new()
foreach ($line in @('上周五我顺利考过了潜水考试','我上星期五下午通过了潜水考试',
    '上周五我考过了两次摄影考试','上周五我朋友通过了滑翔考试','如果我昨天通过了攀岩考试',
    '上周五我考过了帆船考试吗？','昨天下午我拿到了桨板证书')) {
  AddMemoryPair $dated $fixed $line '收到'
}
$null=[WhaleChat.MemoryCycle]::Advance($dated,$fixed.AddDays(10))
$datedFacts=@($dated | Where-Object MemoryTier -eq 'long')
Check ($datedFacts.Count -eq 2) 'retellings consolidate and attempts, quotes and questions are excluded'
$exam=@($datedFacts | Where-Object MemoryName -eq '潜水考试')
Check ($exam.Count -eq 1 -and $exam[0].MemoryDate -eq '2028-02-25' -and $exam[0].MemoryNote -eq '通过了潜水考试') 'last Friday is anchored to the original message across a month boundary'
Check (@($datedFacts | Where-Object { $_.MemoryName -eq '桨板证书' -and $_.MemoryDate -eq '2028-02-29' }).Count -eq 1) 'yesterday afternoon keeps the original leap-day date'
$priorHits=[Collections.Generic.List[WhaleChat.Message]]::new()
$priorHits.Add($exam[0])
$priorHits.Add(($datedFacts | Where-Object MemoryName -eq '桨板证书'))
$null=AtTime '忘记记忆：潜水考试' $fixed.AddDays(10) $dated
# Reproduce a late retrieval result without launching Qwen or using real conversation data.
$remember=[WhaleChat.MemoryCycle].GetMethod('Remember',[Reflection.BindingFlags]'NonPublic, Static')
$afterDelete=@($remember.Invoke($null,@($dated,'证书',$fixed.AddDays(10),$priorHits)))
Check ($afterDelete.Count -eq 1 -and $afterDelete[0].Contains('桨板证书') -and !$afterDelete[0].Contains('潜水考试')) 'a late result cannot reveal a forgotten event or hide another valid result'
# Normal desktop and HTTP entry points. Re-open after seeding older pre-upgrade data.
$w.Close(); $rows=$store.Load()
$old=[datetime]::UtcNow.ToLocalTime().Date.AddDays(-9).AddHours(14).ToUniversalTime()
AddMemoryPair $rows $old '昨天我拿到了帆船证书' '太好了'
AddMemoryPair $rows $old '昨天下午的临时暗号紫棕榈' '嗯'
AddMemoryPair $rows ([datetime]::UtcNow.AddDays(-2)) '我明天去看海' '等你有空分享'
$store.Save($rows); $w=Window; Drain
Say '回忆往事：帆船证书'
Check ($store.Load()[-1].Text.Contains('长期') -and $store.Load()[-1].Text.Contains($old.ToLocalTime().AddDays(-1).ToString('yyyy-MM-dd'))) 'startup migration preserves actual event date'
Say '说说帆船证书'; $wire=($fixture.Body | ConvertFrom-Json).messages
Check (($wire.content -join ' ').Contains('相关往事') -and !($wire.content -join ' ').Contains('紫棕榈') -and (($wire | Where-Object {$_.content -match '我明天去看海'}).content -match '\d{4}-\d{2}-\d{2}')) 'wire recalls summary and dates prior-day speech without expired raw chatter'
Check ($wire[0].content.Contains('设备本地时间') -and $wire[0].content.Contains('结果需要用户确认')) 'model receives clock and no-assumed-outcome guidance'
Say '回看：紫棕榈'; Check ($store.Load()[-1].Text.Contains('没有找到')) 'seven-day search excludes older raw messages'
Say '我的生日是2月30日'; Check (!$store.Load()[-2].MemoryTier) 'invalid calendar fact is not stored'
Say '我昨天毕业了，这是我人生的大事。'; Check ($store.Load()[-2].MemoryTier -eq 'permanent' -and $store.Load()[-2].MemoryName -eq '毕业') 'grounded major life milestone with user-stated importance becomes permanent'
Say '我的生日是2月29日'; Check ($store.Load()[-2].MemoryTier -eq 'permanent') 'valid explicitly stated birthday becomes permanent'
Say '这件事对我特别重要，请永远记住，我们的纪念日是6月2日'
Check ($store.Load()[-2].MemoryName -eq '纪念日' -and $store.Load()[-2].MemoryTier -eq 'permanent') 'natural user-declared importance pins a named fact'
DeskCorrect '生日' '2月30日'; Check ( @($store.Load() | Where-Object {$_.MemoryTier -eq 'permanent' -and $_.MemoryName -eq '生日'}).Count -eq 1) 'impossible correction preserves valid birthday'
DeskCorrect '纪念日' '6月3日'; $rows=$store.Load()
Check (@($rows | Where-Object {$_.MemoryTier -eq 'permanent' -and $_.MemoryName -eq '纪念日'}).Count -eq 1 -and ($rows | Where-Object MemoryName -eq '纪念日').MemoryNote -eq '6月3日') 'correction replaces one permanent fact'
$null=[WhaleChat.MemoryCycle]::Advance($rows,[datetime]::UtcNow.AddYears(8))
Check (@($rows | Where-Object MemoryTier -eq 'permanent').Count -ge 2) 'permanent facts survive distant calendar advance'
$w.Close(); $w=Window; Drain; Say '我的生日是哪天？'
Check ($store.Load()[-1].Text.Contains('2月29日')) 'birthday recall survives restart'
$lock=[IO.File]::Open($file,'Open','Read','Read')
try { DeskForget '生日'; Check (@($store.Load() | Where-Object {$_.MemoryTier -eq 'permanent' -and $_.MemoryName -eq '生日'}).Count -eq 1) 'failed forget leaves committed permanent fact intact' }
finally { $lock.Dispose() }
DeskForget '生日'; Say '我的生日是哪天？'
Check ($store.Load()[-1].Text.Contains('还没有记下')) 'retried forget removes permanent fact'
DeskForget '帆船证书'; $w.Close(); $w=Window; Drain; Say '回忆往事：帆船证书'
Check ($store.Load()[-1].Text.Contains('没有找到')) 'removed event is not reconstructed on restart'

