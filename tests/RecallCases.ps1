# Use Windows PowerShell 5.1. All data is synthetic.
$ErrorActionPreference='Stop'
$null=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot -Parent) 'build/WhaleChat.PowerShell.dll'))
$rows=New-Object 'System.Collections.Generic.List[WhaleChat.Message]'
function Fact($key,$value,$days) {
    $row=[WhaleChat.Message]::new($true,"记住：$key=$value")
    $row.PreferenceKey=$key; $row.PreferenceValue=$value
    $row.When=[datetime]::UtcNow.AddDays(-$days); $rows.Add($row)
}
Fact '饮品' '无糖乌龙' 35
Fact '食物' '菌菇面' 28
Fact '听的内容' '爵士乐' 24
Fact '拍照器材' '长焦镜头' 20
foreach($i in 1..20) { Fact "书架位置$i" "第$i 格" 2 }
$cases=@(
  @('给朋友推荐一种饮料',''),
  @('我想给我的室友点杯咖啡',''),
  @('帮我给同事放首歌',''),
  @('给朋友推荐我喜欢的饮料','饮品'),
  @('今晚我和室友一起喝点什么','饮品'),
    @('我想喝点什么','饮品'), @('帮我挑个喝的','饮品'), @('推荐一种饮料','饮品'),
    @('今晚点菜怎么选','食物'), @('放首歌吧','听的内容'), @('我的长焦镜头呢','拍照器材'),
    @('书架位置19','书架位置19'), @('这周的天气如何',''), @('晚安',''), @('我的日程呢','')
)
$last16=@($rows|Select-Object -Last 16)
$tasteRows=[Collections.Generic.List[WhaleChat.Message]]::new()
foreach ($pair in @(@('饮品','乌龙茶'),@('饮品','乌龙茶'),@('饮品','麦茶'),@('称呼','乌龙茶'),@('乌龙茶','茶具'),@('店名','乌龙茶'))) {
  $row=[WhaleChat.Message]::new($true,'测试原话')
  $row.PreferenceKey=$pair[0]
  $row.PreferenceValue=$pair[1]
  $tasteRows.Add($row)
}
$forget=[WhaleChat.Message]::new($true,'请忘记我对乌龙茶的偏好。')
$null=[WhaleChat.PreferenceMemory]::Respond($forget,$tasteRows,$null)
if (!$forget.ResetsModelContext -or @($tasteRows | Where-Object { $_.PreferenceKey -eq '饮品' -and $_.PreferenceValue -eq '乌龙茶' }).Count) {
  throw 'Natural forgetting must clear every matching preference and reset the old model context'
}
if (@($tasteRows | Where-Object PreferenceKey -eq '称呼').Count -ne 1 -or
    @($tasteRows | Where-Object PreferenceKey -eq '店名').Count -ne 1 -or
    @($tasteRows | Where-Object PreferenceKey -eq '乌龙茶').Count -ne 1 -or
    @($tasteRows | Where-Object PreferenceValue -eq '麦茶').Count -ne 1) {
  throw 'Forgetting one taste must preserve sibling tastes, a nickname, and a same-named category'
}
$retry=[WhaleChat.Message]::new($true,'请忘记我对乌龙茶的偏好。')
$null=[WhaleChat.PreferenceMemory]::Respond($retry,$tasteRows,$null)
if ($retry.ResetsModelContext) { throw 'Repeating an already-applied removal must be a no-op' }
$pairRows=[Collections.Generic.List[WhaleChat.Message]]::new()
foreach ($tea in @('桂花乌龙','茉莉花茶')) {
    $row=[WhaleChat.Message]::new($true,'测试饮品偏好')
    $row.PreferenceKey='饮品'; $row.PreferenceValue=$tea; $row.Disliked=($tea -eq '桂花乌龙')
    $pairRows.Add($row)
}
$pair=@([WhaleChat.PreferenceRecall]::Find('你还记得我现在爱喝哪种茶、已经不喜欢哪种了吗？',$pairRows))
if ($pair.Count -ne 2 -or @($pair|Where-Object Disliked)[0].PreferenceValue -ne '桂花乌龙') { throw 'Dual preference query lost the disliked tea' }
$hit=0; $oldHit=0; $empty=0; $sent=0
foreach($case in $cases) {
    $query,$want=$case
    $result=@([WhaleChat.PreferenceRecall]::Find($query,$rows))
    $keys=@($result | ForEach-Object { $_.PreferenceKey })
    if ($want -eq '书架位置19' -and $keys.Count -ne 1) { throw 'Nearby identifiers entered the context' }
    if ($result.Count -gt 3) { throw 'Context budget exceeded' }
    $sent+=$result.Count
    if ($want) {
        if (!$keys.Count -or $keys[0] -cne $want) { throw "Unexpected top result for $query" }
        $hit++
        if ($want -cin $last16.PreferenceKey) { $oldHit++ }
    } else {
        if ($keys.Count) { throw "Unexpected recall for $query" }
        $empty++
    }
}
Write-Host "Topic queries: $hit top-1 matches; recent-16 contains $oldHit of these targets."
Write-Host "Unrelated queries: $empty empty results; preference records sent: $sent versus $($last16.Count*$cases.Count)."
