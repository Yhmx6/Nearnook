param([string]$Archive=(Join-Path $env:LOCALAPPDATA 'WhaleChat\conversation.json'),[string]$Report='build\Stage1-MigrationRuntime.json')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$source=[IO.Path]::GetFullPath($Archive)
$output=[IO.Path]::GetFullPath((Join-Path $root $Report))
if($source -eq $output){throw 'Report must not overwrite the source archive'}
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.PowerShell.dll'))
$before=[IO.File]::ReadAllBytes($source)
$store=[WhaleChat.ChatStore]::new($source)
$first=$store.PreviewMigration();$second=$store.PreviewMigration()
$original=[IO.File]::ReadAllText($source)|ConvertFrom-Json
$sha=[Security.Cryptography.SHA256]::Create()
try {
 $digest=[BitConverter]::ToString($sha.ComputeHash($before)).Replace('-','')
 $after=[BitConverter]::ToString($sha.ComputeHash([IO.File]::ReadAllBytes($source))).Replace('-','')
} finally {$sha.Dispose()}
$reportData=[ordered]@{mode='read-only';source=$source;sha256=$digest;source_unchanged=($digest -eq $after);rows=$first.Count;
 ids_stable=(($first.MessageId -join '|') -eq ($second.MessageId -join '|'));
 ids_unique=(@($first.MessageId|Select-Object -Unique).Count -eq $first.Count);
 order_and_text_preserved=(($original.Text -join '|') -eq ($first.Text -join '|'));
 photo_references_preserved=((@($original|ForEach-Object {$_.PhotoPreviews}) -join '|') -eq (@($first|ForEach-Object {$_.PhotoPreviews}) -join '|'));
 legacy_reply_count=@($first|Where-Object {!$_.Mine -and $null -eq $_.ContextSources}).Count}
foreach($key in @('source_unchanged','ids_stable','ids_unique','order_and_text_preserved','photo_references_preserved')){if(!$reportData[$key]){throw ('Migration preview failed: '+$key)}}
[IO.File]::WriteAllText($output,($reportData|ConvertTo-Json),[Text.UTF8Encoding]::new($false))
$reportData|ConvertTo-Json
