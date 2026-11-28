param([string]$DataRoot=[IO.Path]::GetTempPath())
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.PowerShell.dll'))
$engine=[WhaleChat.LocalQwen]::new()
if (!$engine.Installed) {$engine.Dispose(); throw 'The official Qwen3-Embedding-0.6B-Q8_0 weights and llama-server are not installed.'}
$dir=Join-Path $DataRoot ([guid]::NewGuid().ToString('N'))
$index=[WhaleChat.SemanticRecall]::new($dir,$engine)
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
foreach($pair in @(@('摄影考试','拿到了摄影师资格证书'),@('音乐会','和朋友听了一场钢琴演奏会'),@('徒步','周末爬到了山顶'))) {
    $m=[WhaleChat.Message]::new($true,'验收样本')
    $m.MemoryTier='long'; $m.MemoryName=$pair[0]; $m.MemoryNote=$pair[1]; $rows.Add($m)
}
try {
    $clock=[Diagnostics.Stopwatch]::StartNew()
    $hit=$index.Search($rows,'还记得我考过的那个拍照相关的证吗',[Threading.CancellationToken]::None).GetAwaiter().GetResult()
    Write-Host ("Cold retrieval {0} ms; {1}" -f $clock.ElapsedMilliseconds,$index.Status)
    if ($index.Status -ne '本次已使用本地 Qwen 检索。') {throw 'Local embeddings did not complete.'}
    if (!$hit.Count -or $hit[0].MemoryName -ne '摄影考试') {throw 'The live paraphrase did not rank the photography exam first.'}
    $clock.Restart()
    $miss=$index.Search($rows,'怎么清洗洗衣机的滤网',[Threading.CancellationToken]::None).GetAwaiter().GetResult()
    Write-Host ("Warm retrieval {0} ms; unrelated hits {1}" -f $clock.ElapsedMilliseconds,$miss.Count)
    if ($miss.Count) {throw 'The unrelated query produced a memory; threshold needs evaluation.'}
    Write-Host 'PASS: real local retrieval, paraphrase and negative control'
    $event = $rows[0]
    $event.When = [DateTime]::UtcNow.AddDays(-35)
    $paraphrase = '之前我通过了什么拍照方面的考试'
    $token = [Threading.CancellationToken]::None
    $past = $index.Search($rows, $paraphrase, $token).GetAwaiter().GetResult()
    if ($index.Status -ne '本次已使用本地 Qwen 检索。' -or !$past.Count -or $past[0] -ne $event) {
        throw 'A 35-day-old event did not rank first for its paraphrase.'
    }
    Write-Host 'PASS: 35-day-old event recalled outside the short-term window'
    $event.MemoryNote = '更正：通过了摄影理论考试，实操还没考。'
    $index.Prune($rows)
    $updated = $index.Search($rows, $paraphrase, $token).GetAwaiter().GetResult()
    if ($index.Status -ne '本次已使用本地 Qwen 检索。' -or !$updated.Count -or $updated[0].MemoryNote -ne $event.MemoryNote) {
        throw 'The corrected event was not returned with its current note.'
    }
    Write-Host 'PASS: corrected event returned with its current text'
    $rows.RemoveAt(0)
    $index.Prune($rows)
    $forgotten = $index.Search($rows, $paraphrase, $token).GetAwaiter().GetResult()
    if ($index.Status -ne '本次已使用本地 Qwen 检索。' -or @($forgotten | Where-Object { $_.MemoryName -eq '摄影考试' }).Count) {
        throw 'The removed event resurfaced or Qwen was unavailable.'
    }
    Write-Host 'PASS: forgotten event excluded from subsequent retrieval'
} finally {
    $index.Dispose()
    $cache=Join-Path $dir 'qwen-06b-q8-v1-index'
    if([IO.Directory]::Exists($cache)) { foreach($f in [IO.Directory]::GetFiles($cache,'*.qv')) {[IO.File]::Delete($f)}; [IO.Directory]::Delete($cache,$false) }
    if([IO.Directory]::Exists($dir)) { [IO.Directory]::Delete($dir,$false) }
}
