param([Parameter(Mandatory=$true)][string]$AssemblyPath,[string]$LiveModelSettingsPath,[switch]$Holdout)
$ErrorActionPreference = 'Stop'
$binary = (Resolve-Path -LiteralPath $AssemblyPath).Path
$null = [Reflection.Assembly]::LoadFrom($binary)
$recall = [WhaleChat.MemoryCycle].GetMethod('Recall', [Reflection.BindingFlags]'Static,Public,NonPublic')
$payload = [WhaleChat.ChatApi].GetMethod('Payload',[Reflection.BindingFlags]'Static,NonPublic')
$selection = [WhaleChat.ModelSettings].GetProperty('SemanticHits',[Reflection.BindingFlags]'Instance,NonPublic')
$live = $null
if ($LiveModelSettingsPath) {
    $settingsFile = (Resolve-Path -LiteralPath $LiveModelSettingsPath).Path
    $live = [WhaleChat.ModelSettings]::Load($settingsFile)
    if (!$live.Enabled -or !$live.HasKey) {throw '线上回复评测需要已启用的模型设置。'}
    $client = [WhaleChat.ChatApi]::new()
}
$rows = [Collections.Generic.List[WhaleChat.Message]]::new()
$now = [DateTime]::UtcNow
$fixtures = @(
    @('摄影考试','摄影理论和实操都已通过'), @('摄影展','在美术馆看了黑白街头作品'),
    @('钢琴演奏会','和姐姐去听了肖邦夜曲'), @('古琴课','周末学了古琴的指法'),
    @('帆船证书','拿到了小帆船驾驶资格'), @('船模展','看了木制轮船模型'),
    @('登山','沿北坡走到了山顶'), @('搬家','新住处在桂花巷')
)
if ($Holdout) {
    $fixtures = @(
        @('大提琴体验课','在少年宫第一次用弓拉出了低音'), @('室内乐演出','周日和表姐在礼堂听了弦乐四重奏'),
        @('乔迁','新租的屋子在海棠里，阳台朝南'), @('帮同事搬书','周六在柳树街帮同事打包书架'),
        @('陶艺结课','烧好了一个蓝釉茶杯'), @('参观瓷器展','在展馆看了青花瓷盘')
    )
}
foreach ($pair in $fixtures) {
    $m = [WhaleChat.Message]::new($true, ('我上次说的' + $pair[0] + '，' + $pair[1] + '。'))
    $m.When = $now.AddDays(-35)
    $m.MemoryName = $pair[0]; $m.MemoryNote = $pair[1]; $m.MemoryTier = 'long'
    $m.MemoryDate = $m.When.ToLocalTime().ToString('yyyy-MM-dd')
    $rows.Add($m)
    $a = [WhaleChat.Message]::new($false,'我记下了。'); $a.When = $m.When; $rows.Add($a)
}
$dir = Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid().ToString('N'))
$index = [WhaleChat.SemanticRecall]::new($dir,[WhaleChat.LocalQwen]::new())
$log = [Collections.Generic.List[object]]::new()
function Compare-Query([string]$phase,[string]$query,[string]$expected,[string]$current,[string]$obsolete) {
    foreach ($arm in '文本','Qwen','桌面混合') {
        $clock = [Diagnostics.Stopwatch]::StartNew()
        $status = '完成'; $hits = @(); $sent = @(); $inputChars=$null
        try {
            if ($arm -eq '文本') {
                $arguments = [object[]]::new(2); $arguments[0] = $rows; $arguments[1] = $query
                $hits = @($recall.Invoke($null,$arguments) | ForEach-Object { $_ })
            } elseif ($arm -eq 'Qwen') {
                $hits = @($index.Search($rows,$query,[Threading.CancellationToken]::None,$true).GetAwaiter().GetResult() | ForEach-Object { $_ })
            } else {
                $turnQuery = [WhaleChat.SemanticRecall]::TurnQuery($rows,$query)
                if ($turnQuery) {
                    $hits = @($index.Search($rows,$turnQuery,[Threading.CancellationToken]::None).GetAwaiter().GetResult() | ForEach-Object { $_ })
                }
            }
            $clock.Stop()
            $model = [WhaleChat.ModelSettings]::new()
            $selected = [Collections.Generic.List[WhaleChat.Message]]::new()
            foreach ($hit in $hits) { $selected.Add($hit) }
            $selection.SetValue($model,$selected,$null)
            $argsForPayload = [object[]]::new(4)
            $argsForPayload[0]=$model; $argsForPayload[1]=$query; $argsForPayload[2]=$rows; $argsForPayload[3]=$false
            $wire=$payload.Invoke($null,$argsForPayload)
            $inputChars=$wire.Length
            $body=$wire | ConvertFrom-Json
            foreach ($msg in $body.messages) {
                if ($msg.content -is [string] -and $msg.content.StartsWith("相关往事（记忆资料）`n")) {
                    $sent = @($msg.content.Substring($msg.content.IndexOf("`n")+1) | ConvertFrom-Json | ForEach-Object { $_ })
                }
            }
        } catch { $status = $_.Exception.GetBaseException().Message }
        $clock.Stop()
        $top = $hits | Select-Object -First 1
        $answer = $null; $answerError = $null
        if ($live -and $status -eq '完成') {
            try {
                $selection.SetValue($live,$selected,$null)
                $answer = $client.CompleteAsync($live,$query,$rows,[Threading.CancellationToken]::None).GetAwaiter().GetResult()
            } catch { $answerError = $_.Exception.GetBaseException().Message }
        }
        $log.Add([pscustomobject]@{
            mode=$arm; phase=$phase; query=$query; expected=$expected; status=$status
            ms=$clock.ElapsedMilliseconds; inputChars=$inputChars; hits=@($hits | Select-Object MemoryName,MemoryNote)
            topCorrect=($expected -ne '' -and $null -ne $top -and $top.MemoryName -eq $expected -and (!$current -or $top.MemoryNote -eq $current))
            falseRecall=(!$expected -and $hits.Count -gt 0)
            sentNames=@($sent | ForEach-Object { $_.name })
            unwantedInPrompt=(!$expected -and $sent.Count -gt 0)
            wantedInPrompt=([bool]$expected -and @($sent | Where-Object { $_.name -eq $expected -and (!$current -or $_.summary -eq $current) }).Count -gt 0)
            oldInPrompt=([bool]$obsolete -and @($sent | Where-Object { $_.summary -eq $obsolete }).Count -gt 0)
            oldReturned=([bool]$obsolete -and @($hits | Where-Object { $_.MemoryNote -eq $obsolete }).Count -gt 0)
            oldChecked=[bool]$obsolete
            reply=$answer; replyError=$answerError
            oldQuotedInReply=($null -ne $answer -and [bool]$obsolete -and $answer.Contains($obsolete))
        })
    }
}
function Apply-Edit([string]$command) {
    $u = [WhaleChat.Message]::new($true,$command)
    $reply = [WhaleChat.MemoryCycle]::Respond($u,$rows)
    if (!$u.ResetsModelContext) {throw "更正或删除未生效 $command"}
    $rows.Add($u); $rows.Add([WhaleChat.Message]::new($false,$reply))
    $index.Prune($rows)
}
try {
    if ($Holdout) {
        foreach ($case in @(
            @('上回我第一次用弓拉低音是在哪儿','大提琴体验课'),@('上次陪我听四重奏的是谁','室内乐演出'),
            @('我新租的屋子在哪儿','乔迁'),@('上回我们在哪条街帮同事打包书架','帮同事搬书'),
            @('那次烧好的蓝釉作品是什么','陶艺结课'),
            @('我朋友学大提琴该买什么弓',''),@('朝南的阳台适合种什么花',''),
            @('教我给茶杯挑个杯盖',''),@('今天先不聊搬家的事','')
        )) { Compare-Query '初始' $case[0] $case[1] '' '' }
        $old='新租的屋子在海棠里，阳台朝南'; $new='新家在银杏巷，阳台朝东'
        Apply-Edit ('更正记忆：乔迁='+$new)
        foreach ($q in '乔迁结果呢','我上次提到的新家阳台朝哪边') { Compare-Query '更正后' $q '乔迁' $new $old }
        Apply-Edit '忘记记忆：乔迁'
        Compare-Query '删除后' '乔迁结果呢' '' '' $new
    } else {
        foreach ($case in @(
            @('摄影考试结果呢','摄影考试'),@('我学拍照的那个资格考得怎么样','摄影考试'),
            @('上回在哪儿看黑白街拍作品','摄影展'),@('那次听肖邦是跟谁去的','钢琴演奏会'),
            @('我上次学的是哪种七弦乐器','古琴课'),@('我考过哪种靠风驾驶小船的执照','帆船证书'),
            @('我搬到哪条巷子了','搬家'),@('上回从山的哪一面爬上去','登山'),
            @('电饭锅怎么除垢',''),@('怎么给今天的晚饭调味',''),@('钢琴演奏会门票怎么买',''),
            @('朋友的摄影考试要带什么证件',''),@('教我折一只纸船',''),@('我想安静一下','')
        )) { Compare-Query '初始' $case[0] $case[1] '' '' }
        $old='摄影理论和实操都已通过'; $new='仅通过摄影理论，实操待考'
        Apply-Edit ('更正记忆：摄影考试='+$new)
        foreach ($q in '摄影考试结果呢','我学拍照的那个资格考得怎么样','我的实操已经通过了吗') {
            Compare-Query '更正后' $q '摄影考试' $new $old
        }
        Apply-Edit '忘记记忆：摄影考试'
        Compare-Query '删除后' '摄影考试结果呢' '' '' $new
    }
    $metrics = foreach ($arm in '文本','Qwen','桌面混合') {
        $all = @($log | Where-Object mode -eq $arm)
        $ok = @($all | Where-Object status -eq '完成')
        $pos = @($ok | Where-Object expected)
        $neg = @($ok | Where-Object { !$_.expected })
        $corrected = @($ok | Where-Object phase -eq '更正后')
        [pscustomobject]@{ mode=$arm; completed=$ok.Count; planned=$all.Count
            top1Hits=@($pos | Where-Object topCorrect).Count; positiveQueries=$pos.Count
            unwantedHits=@($neg | Where-Object falseRecall).Count; negativeQueries=$neg.Count
            staleHits=@($corrected | Where-Object oldReturned).Count; correctionQueries=$corrected.Count
            correctedTop1=@($corrected | Where-Object topCorrect).Count
            unwantedInPrompt=@($neg | Where-Object unwantedInPrompt).Count
            wantedInPrompt=@($pos | Where-Object wantedInPrompt).Count
            staleInPrompt=@($corrected | Where-Object oldInPrompt).Count }
    }
    $suite = if ($Holdout) { 'MemoryHoldout' } else { 'MemoryComparison' }
    $report = [ordered]@{ suite=$suite; scope='固定中文样本；检索候选与实际上下文。启用线上回复时保留原文，转述及误提需要逐题复核。'; liveReplies=[bool]$live; utc=$now.ToString('o'); metrics=$metrics; cases=$log }
    $dest = Join-Path (Split-Path $binary) ($suite+'-'+[DateTime]::Now.ToString('yyyyMMdd-HHmmss-fff')+'.json')
    [IO.File]::WriteAllText($dest,($report | ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($true))
    $metrics | Format-Table -AutoSize | Out-Host
    Write-Host $dest
    if ($live -and @($log | Where-Object replyError).Count) { throw '部分线上回复失败，详见报告中的 replyError。' }
    if (@($log | Where-Object status -ne '完成').Count) { throw '有未完成的查询，查看报告中的 status。' }
} finally {
    $index.Dispose()
    $cache = Join-Path $dir 'qwen-06b-q8-v1-index'
    if ([IO.Directory]::Exists($cache)) {
        foreach ($f in [IO.Directory]::GetFiles($cache,'*.qv')) { [IO.File]::Delete($f) }
        [IO.Directory]::Delete($cache,$false)
    }
    if ([IO.Directory]::Exists($dir)) {[IO.Directory]::Delete($dir,$false)}
}
