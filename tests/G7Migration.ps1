param([string]$LegacyPath=(Join-Path $env:LOCALAPPDATA 'WhaleChat\conversation.json'),[string]$RestartCopy)
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
Add-Type -AssemblyName PresentationFramework,System.Runtime.Serialization
$null=[Reflection.Assembly]::LoadFrom((Join-Path $project 'build/WhaleChat.PowerShell.dll'))
function Verify($ok,$label){if(!$ok){throw "FAIL $label"};Write-Host "PASS: $label"}
function Digest($file){(Get-FileHash -LiteralPath $file).Hash}
if($RestartCopy){
 $file=[IO.Path]::GetFullPath($RestartCopy)
 $parent=Split-Path $file -Parent
 if((Split-Path $parent -Parent) -ne $env:TEMP -or (Split-Path $parent -Leaf) -notmatch '^whale-g7-[a-f0-9]{32}$' -or (Split-Path $file -Leaf) -ne 'conversation.json'){throw 'Expected an isolated G7 copy'}
 $store=[WhaleChat.ChatStore]::new($file)
 $state=Get-Content (Join-Path $parent 'expected.json') -Raw|ConvertFrom-Json
 $rows=$store.Load()
 Verify (($rows|Select-Object -First $state.count -ExpandProperty MessageId) -join ',' -eq ($state.ids -join ',')) 'fresh process reopens identical migration IDs and order'
 $before=Digest $file
 $store.ReviseMemory('g7-correction',$state.fact,1,'更正后的测试值',$false,$false)
 Verify ((Digest $file) -eq $before) 'same request replayed after process restart leaves exact bytes unchanged'
 try{$store.ReviseMemory('g7-correction',$state.fact,1,'另一测试值',$false,$false);$denied=$false}catch{$denied=$true}
 Verify ($denied -and (Digest $file) -eq $before) 'same request with conflicting data cannot change the archive'
 $store.ReviseMemory('g7-forget',$state.fact,2,'',$true,$false)
 $after=Digest $file;$store.ReviseMemory('g7-forget',$state.fact,2,'',$true,$false)
 Verify ((Digest $file) -eq $after -and !(@($store.Load()|Where-Object PreferenceId -eq $state.fact)[0].PreferenceValue)) 'replayed removal keeps tombstone without duplicate write'
 return
}
$source=(Resolve-Path -LiteralPath $LegacyPath).Path
$dir=(New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('whale-g7-'+[guid]::NewGuid().ToString('N')))).FullName
$file=Join-Path $dir 'conversation.json'
$before=Digest $source
try{
 Copy-Item -LiteralPath $source -Destination $file
 Verify ((Digest $file) -eq $before) 'disposable archive starts byte-identical to read-only source'
 $old=Get-Content -Raw -Encoding UTF8 -LiteralPath $file|ConvertFrom-Json
 Verify ($old.Count -gt 0 -and @($old|Where-Object MessageId).Count -eq 0) 'input predates stable message IDs'
 $store=[WhaleChat.ChatStore]::new($file);$rows=$store.PreviewMigration();$again=$store.PreviewMigration()
 Verify ((Digest $file) -eq $before -and !(Test-Path ($file+'.pre-identity.bak'))) 'two previews make no disk changes'
 Verify (($rows.MessageId -join ',') -eq ($again.MessageId -join ',') -and @($rows.MessageId|Select-Object -Unique).Count -eq $old.Count) 'preview generates one deterministic ID per historical message'
 $store.Save($rows)
 Verify ((Digest ($file+'.pre-identity.bak')) -eq $before) 'first committed migration retains exact legacy backup'
 $new=Get-Content -Raw -Encoding UTF8 -LiteralPath $file|ConvertFrom-Json
 $same=$old.Count -eq $new.Count
 for($i=0;$i -lt $old.Count;$i++){foreach($prop in $old[$i].PSObject.Properties){
  $value=$new[$i].PSObject.Properties[$prop.Name]
  if(!$value -or ((ConvertTo-Json -InputObject $prop.Value -Compress -Depth 15) -cne (ConvertTo-Json -InputObject $value.Value -Compress -Depth 15))){Write-Host "Changed field: row $i $($prop.Name)";$same=$false}
 }}
 Verify $same 'every preexisting field survives in original row order'
 Verify (@($rows|Where-Object {[WhaleChat.MessageScope]::EligibleForNewGrowth($_)}).Count -eq 0) 'legacy unscoped conversation cannot become new growth evidence'
 $stable=Digest $file;$store.Save($store.Load())
 Verify ((Digest $file) -eq $stable -and (Digest ($file+'.pre-identity.bak')) -eq $before) 'resaving migrated copy is byte-stable'
 $ids=@($rows.MessageId)
 $probe=[WhaleChat.Message]::new($true,'仅隔离验收用');$probe.PreferenceKey='G7合成字段';$probe.PreferenceValue='原测试值'
 $rows.Add($probe);$store.Save($rows);$fact=$rows[-1].PreferenceId
 $store.ReviseMemory('g7-correction',$fact,1,'更正后的测试值',$false,$false)
 @{ids=$ids;count=$old.Count;fact=$fact}|ConvertTo-Json|Set-Content (Join-Path $dir 'expected.json') -Encoding UTF8
 & powershell -NoProfile -STA -ExecutionPolicy Bypass -File $PSCommandPath -RestartCopy $file
 if($LASTEXITCODE){throw 'Restart probe failed'}
 $after=Digest $source;Verify ($before -eq $after) 'original private archive hash is unchanged after all replay writes'
 [ordered]@{archive='local legacy conversation, isolated temporary copy';rows=$old.Count;sourceBefore=$before;sourceAfter=$after;stableMigratedHash=$stable;restart='separate Windows PowerShell process using production assembly';productionHash=(Digest (Join-Path $project 'build/WhaleChat.PowerShell.dll'));privateTextExported=$false}|ConvertTo-Json|Set-Content (Join-Path $project 'build/G7-Migration.json') -Encoding UTF8
}finally{
 foreach($name in 'conversation.json','conversation.json.pre-identity.bak','expected.json'){$p=Join-Path $dir $name;if(Test-Path -LiteralPath $p){Remove-Item -LiteralPath $p}}
 if(!(Get-ChildItem -LiteralPath $dir -Force)){[IO.Directory]::Delete($dir)}
}

