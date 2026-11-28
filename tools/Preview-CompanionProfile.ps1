param(
 [string]$SourceDirectory=(Join-Path $env:LOCALAPPDATA 'WhaleChat'),
 [string]$CopyDirectory,
 [string]$ReportPath=(Join-Path (Split-Path $PSScriptRoot -Parent) 'build\G1-MigrationRuntime.json')
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$source=[IO.Path]::GetFullPath($SourceDirectory).TrimEnd('\')
$report=[IO.Path]::GetFullPath($ReportPath)
function Within($candidate,$directory){return $candidate.Equals($directory,[StringComparison]::OrdinalIgnoreCase) -or $candidate.StartsWith($directory+'\',[StringComparison]::OrdinalIgnoreCase)}
if(Within $report $source){throw 'Report must be outside the source directory.'}
$copy=$null
if($CopyDirectory){
 $copy=[IO.Path]::GetFullPath($CopyDirectory).TrimEnd('\')
 if((Within $copy $source) -or (Within $source $copy)){throw 'Copy and source directories must be independent.'}
 if(Within $report $copy){throw 'Report must be outside the copy directory.'}
}
function Inventory {
 foreach($name in @('persona.json','conversation.json')){
  $path=Join-Path $source $name
  if(Test-Path -LiteralPath $path -PathType Container){throw 'A source file path is a directory.'}
  [pscustomobject]@{name=$name;exists=[IO.File]::Exists($path);sha256=$(if([IO.File]::Exists($path)){(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash}else{$null})}
 }
}
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Runtime.Serialization
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.PowerShell.dll'))
$before=@(Inventory)
$profilePath=Join-Path $source 'persona.json'
$profile=[WhaleChat.CompanionProfiles]::Read($profilePath)
$conversation=Join-Path $source 'conversation.json'
$store=[WhaleChat.ChatStore]::new($conversation)
$messages=$store.PreviewMigration()
$result=[ordered]@{mode='read-only-preview';source=$source;before=$before;messageCount=$messages.Count;legacyUnscopedCount=@($messages|Where-Object {[WhaleChat.MessageScope]::Effective($_) -eq 'legacy-unscoped'}).Count;profileSchema=$profile.ProfileSchema;profileVersion=$profile.ProfileVersion;historyCount=$profile.ProfileHistory.Count;ageUnset=($null -eq $profile.Deep.Age);appearanceUnset=[string]::IsNullOrEmpty($profile.Deep.Appearance);automaticGrowthEnabled=$profile.Deep.Learning.Enabled;copy=$null}
if($copy){
 if([IO.File]::Exists($copy)){throw 'Copy directory is a file.'}
 if(Test-Path -LiteralPath $copy){
  $extra=@(Get-ChildItem -LiteralPath $copy -Force | Where-Object {$_.Name -notin @('persona.json','conversation.json')})
  if($extra.Count){throw 'Copy destination contains unrelated files; choose a fresh independent directory.'}
 }
 $copyConversation=Join-Path $copy 'conversation.json'
 if([IO.File]::Exists($copyConversation) -and (![IO.File]::Exists($conversation) -or (Get-FileHash -LiteralPath $copyConversation).Hash -ne (Get-FileHash -LiteralPath $conversation).Hash)){throw 'Existing conversation copy differs; no overwrite.'}
 $null=New-Item -ItemType Directory -Path $copy -Force
 $copied=[WhaleChat.CompanionProfiles]::MigrateCopy($profilePath,(Join-Path $copy 'persona.json'))
 if([IO.File]::Exists($conversation) -and ![IO.File]::Exists($copyConversation)){[IO.File]::Copy($conversation,$copyConversation,$false)}
 $reloaded=[WhaleChat.ChatStore]::new($copyConversation).PreviewMigration()
 $fields=@('Identity','Nature','Self','Voice','Interests')
 $preserved=@($fields|Where-Object {$profile.$_ -cne $copied.$_}).Count -eq 0
 $sameIds=(@($messages|ForEach-Object MessageId) -join '|') -eq (@($reloaded|ForEach-Object MessageId) -join '|')
 if(!$preserved -or !$sameIds){throw 'Copy verification failed.'}
 $result.copy=[ordered]@{directory=$copy;oldFiveFieldsPreserved=$preserved;stableMessageIdsPreserved=$sameIds;messageCount=$reloaded.Count;profileVersion=$copied.ProfileVersion;historyCount=$copied.ProfileHistory.Count;conversationBytesPreserved=(!$before[1].exists -or (Get-FileHash -LiteralPath $copyConversation).Hash -eq $before[1].sha256)}
}
$after=@(Inventory)
$unchanged=($before|ConvertTo-Json -Compress) -ceq ($after|ConvertTo-Json -Compress)
$result.after=$after;$result.sourceUnchanged=$unchanged
if(!$unchanged){throw 'Source changed during preview; report not accepted.'}
$null=New-Item -ItemType Directory -Path (Split-Path $report -Parent) -Force
$result|ConvertTo-Json -Depth 8|Set-Content -LiteralPath $report -Encoding UTF8
Write-Host ('PASS: read-only preview; '+$messages.Count+' messages; source bytes unchanged')
if($copy){Write-Host 'PASS: independent copy reload preserves five profile fields, message IDs and source conversation bytes'}
Write-Host ('Report: '+$report)
