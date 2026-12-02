param([string]$EvidenceDirectory='D:\WhaleChat\build\v39',[switch]$Coalescence,[switch]$WideWave,[switch]$LiveEffects,[string]$ExecutablePath="",[switch]$ChatTail)
$ErrorActionPreference='Stop';$clock=[Diagnostics.Stopwatch]::StartNew()
$root=Split-Path $PSScriptRoot -Parent
$env:WHALECHAT_TEST_ROOT=Join-Path $EvidenceDirectory 't';$env:TEMP=$env:WHALECHAT_TEST_ROOT;$env:TMP=$env:TEMP
$env:WHALECHAT_QWEN_ROOT=Join-Path $root 'build/v36/qwen';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
[void][IO.Directory]::CreateDirectory($env:TEMP)
. (Join-Path $PSScriptRoot 'TestMonitor.ps1')
Add-Type -AssemblyName PresentationFramework
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.Fixture.dll'))
$archive=Join-Path $env:TEMP ('c'+[guid]::NewGuid().ToString('N').Substring(0,6));[void][IO.Directory]::CreateDirectory($archive)
$store=[WhaleChat.ChatStore]::new((Join-Path $archive 'conversation.json'))
$card=[WhaleChat.CompanionProfiles]::Read($store.CardPath)
$null=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'v39-isolated')
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
if($ChatTail){
 for($i=0;$i -lt 8;$i++){
  $question=[WhaleChat.Message]::new($true,'今天想去海边。');$question.Scope='companion';$rows.Add($question)
  $answer=[WhaleChat.Message]::new($false,'好，我们沿海边走。');$answer.Scope='companion';$rows.Add($answer)
 }
}
foreach($pair in @(@('coast-day','晴海礁湾','海风正好。'),@('mountain-dawn','晨雾雪岭','雾慢慢越过远山，也越过我们刚才走来的路。我想把清晨这一小片安静留下来，等下次翻开时，还能听见风吹过山谷的声音。'))){
 $source=[WhaleChat.Message]::new($true,$pair[1]);$source.Scope='companion'
 $base64=[Convert]::ToBase64String([IO.File]::ReadAllBytes((Join-Path $root ('design/glass/wallpapers/'+$pair[0]+'.jpg'))))
 $source.PhotoPreviews=[string[]]@($base64);$rows.Add($source)
 $leaf=[WhaleChat.Message]::new($false,'');$leaf.ConsoleEvent=$true;$leaf.Journal=[WhaleChat.JournalPage]::new();$page=$leaf.Journal
 $page.Id='journal_'+$source.MessageId;$page.SourceId=$source.MessageId;$page.PhotoId=[WhaleChat.PhotoJournal]::PhotoId($base64)
 $page.Created=[datetime]::UtcNow;$page.Saved=[datetime]::UtcNow;$page.State='saved';$page.Title=$pair[1];$page.Caption=$pair[2];$page.Reason='隔离照片对齐夹具';$rows.Add($leaf)
}
$reply=[WhaleChat.Message]::new($false,'让海风轻轻经过，留下这一刻。');$reply.Scope='companion';$rows.Add($reply);$store.Save($rows)
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop()
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1 --mute-audio"
try {
 if(!$ExecutablePath){$ExecutablePath=Join-Path $root 'WhaleChat.exe'}
 $app=Start-Process $ExecutablePath -ArgumentList @('--data-dir',$archive) -WindowStyle Hidden -PassThru
 for($i=0;$i -lt 80 -and $app.MainWindowHandle -eq [IntPtr]::Zero;$i++){$app.Refresh();Start-Sleep -Milliseconds 50}
 if($app.MainWindowHandle -eq [IntPtr]::Zero){throw 'Isolated window not ready'}
 Move-TestWindow $app.MainWindowHandle 1600 1000
 $bounds=Get-TestWindowPhysicalBounds $app.MainWindowHandle
 if($bounds.Left -lt $testMonitor.Left -or $bounds.Right -gt $testMonitor.Right -or $bounds.Top -lt $testMonitor.Top -or $bounds.Bottom -gt $testMonitor.Bottom){throw 'Physical window escaped selected monitor'}
 $bounds|ConvertTo-Json|Set-Content -Encoding UTF8 (Join-Path $EvidenceDirectory 'window-bounds.json')
 [string[]]$extra=@(if($ChatTail){'--chat-tail'}elseif($LiveEffects){'--live-effects'}elseif($WideWave){'--wide-wave'}elseif($Coalescence){'--coalescence'})
 & node (Join-Path $PSScriptRoot 'Glass39-FastCheck.cjs') $port $EvidenceDirectory @extra
 if($LASTEXITCODE){throw 'Glass39 targeted WebView check failed'}
 $bounds=Get-TestWindowPhysicalBounds $app.MainWindowHandle
 if($bounds.Left -lt $testMonitor.Left -or $bounds.Right -gt $testMonitor.Right){throw 'Window moved off secondary monitor'}
 Write-Host ('PASS Glass39 targeted verification: '+[Math]::Round($clock.Elapsed.TotalSeconds,2)+'s; secondary physical bounds '+($bounds|ConvertTo-Json -Compress))
} finally {if($app -and !$app.HasExited){[void]$app.CloseMainWindow();if(!$app.WaitForExit(1500)){$app.Kill()}}}
@{seconds=$clock.Elapsed.TotalSeconds;passed=$true}|ConvertTo-Json|Set-Content -Encoding UTF8 (Join-Path $EvidenceDirectory 'fast-timing.json')
