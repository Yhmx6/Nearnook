param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$dir=Join-Path $PWD ('build\decision-cost-'+[guid]::NewGuid().ToString('N'));$null=New-Item -ItemType Directory $dir
$file=Join-Path $dir 'conversation.json';$store=[WhaleChat.ChatStore]::new($file);$rows=[Collections.Generic.List[WhaleChat.Message]]::new();$store.Save($rows)
$session=[WhaleChat.CompanionSession]::new($store);$session.Reload();$now=[datetime]::UtcNow;$session.Touch($now.AddMinutes(-4));$attention=[WhaleChat.AttentionSnapshot]::new()
try{
 $null=$session.Tick($now,$attention);$before=(Get-FileHash -LiteralPath $file).Hash;$measurements=@()
 foreach($i in 1..500){$timer=[Diagnostics.Stopwatch]::StartNew();$null=$session.Tick($now.AddSeconds($i*2),$attention);$timer.Stop();$measurements+=$timer.Elapsed.TotalMilliseconds}
 $sorted=@($measurements|Sort-Object);$report=[ordered]@{kind='local idle decision, including cache hits';samples=500;p50_ms=$sorted[249];p95_ms=$sorted[474];cloud_calls=0;cloud_tokens=0;archive_unchanged=($before -eq (Get-FileHash -LiteralPath $file).Hash);cloud_first_token='not measured';qwen_retrieval='not measured';voice_latency='not implemented'}
 $report|ConvertTo-Json|Set-Content -Encoding UTF8 build/Stage6-Cost.json;$report|ConvertTo-Json
}finally{$session.Dispose()}
