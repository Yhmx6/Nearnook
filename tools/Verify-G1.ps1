$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$expected=[ordered]@{ProfileCases=51;ProfileDesktop=19;ModelSmoke=146;WindowSmoke=78;OwnTasteCases=60;WishCases=49;CharacterSmoke=28;IdentityLedger=27;ControlDesk=22;MemorySky=20;PhotoTasteCases=15;DecisionLoopCases=106;LifeCases=53;AgencyCases=46;CaptureLife=15;ProfilePrd=24}
$suites=@()
foreach($name in $expected.Keys){
 $path=Join-Path $root ('build\G1-'+$name+'.log')
 $lines=Get-Content -LiteralPath $path
 $count=@($lines|Where-Object {$_ -match '^PASS:'}).Count
 if($count -ne $expected[$name] -or @($lines|Where-Object {$_ -match '^FAIL(?:ED)?:|FullyQualifiedErrorId'}).Count){throw ('Incomplete or failed suite: '+$name)}
 $suites+=[ordered]@{name=$name;checks=$count;passed=$true;log=$path;sha256=(Get-FileHash -LiteralPath $path).Hash}
}
$original=Get-Content -LiteralPath (Join-Path $root 'build\g1-baseline-c01df735d22449bd9c297a874c382424\user-files-before.json') -Raw | ConvertFrom-Json
$userFiles=@()
foreach($item in $original){
 $exists=[IO.File]::Exists($item.path)
 $hash=if($exists){(Get-FileHash -LiteralPath $item.path).Hash}else{$null}
 if($exists -ne $item.exists -or $hash -ne $item.sha256){throw ('User file changed: '+$item.name)}
 $userFiles+=[ordered]@{name=$item.name;exists=$exists;sha256=$hash;unchanged=$true}
}
$migration=Get-Content -LiteralPath (Join-Path $root 'build\G1-MigrationRuntime.json') -Raw | ConvertFrom-Json
$retry=Get-Content -LiteralPath (Join-Path $root 'build\G1-MigrationRuntime-Retry.json') -Raw | ConvertFrom-Json
if(!$migration.sourceUnchanged -or !$retry.sourceUnchanged -or !$retry.copy.oldFiveFieldsPreserved -or !$retry.copy.stableMessageIdsPreserved -or !$retry.copy.conversationBytesPreserved){throw 'Migration verification incomplete.'}
$artifacts=@()
foreach($file in @('src/Companion/CompanionProfile.cs','src/Companion/LearningPolicy.cs','src/Companion/Character.cs','src/Memory/Chat.cs','src/Memory/IdentityLedger.cs','src/Session/CompanionSession.cs','src/UI/ChatWindow.cs','src/Providers/ModelApi.cs','src/UI/NearWindow.cs','src/UI/Near.xaml','Build.cmd','WhaleChat.exe','build\WhaleChat.Fixture.dll','WhaleChat-PRD.html','docs\G1-Profile-Acceptance.md','docs\Growth-Learning-Implementation-Plan.md')){
 $artifacts+=[ordered]@{file=$file;sha256=(Get-FileHash -LiteralPath (Join-Path $root $file)).Hash}
}
$result=[ordered]@{version='0.25-g1';date='2026-11-24';status='g1-accepted';functionalChecks=735;prdChecks=24;suites=$suites;originalUserFiles=$userFiles;migrationReports=@('build/G1-MigrationRuntime.json','build/G1-MigrationRuntime-Retry.json');artifacts=$artifacts;limitations=@('G2-G7 pending','Automatic growth disabled','Roleplay isolation not yet implemented','Production payload checked with mock API; no live cloud model evaluation','Human scoring and real seven-day trial deferred')}
$result | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath (Join-Path $root 'build\G1-Acceptance.json') -Encoding UTF8
Write-Host 'PASS: 735 functional checks and 24 PRD checks recorded; original user files unchanged'
