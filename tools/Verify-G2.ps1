$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$expected=[ordered]@{RoleplayCases=55;RoleplayDesktop=24;ProfileCases=51;ProfileDesktop=19;ModelSmoke=146;WindowSmoke=78;OwnTasteCases=60;WishCases=49;CharacterSmoke=28;IdentityLedger=27;ControlDesk=22;MemorySky=20;PhotoTasteCases=15;DecisionLoopCases=106;LifeCases=53;AgencyCases=46;CaptureLife=15;RoleplayPrd=24}
$suites=@()
foreach($name in $expected.Keys){
 $path=Join-Path $root ('build\G2-'+$name+'.log');$lines=Get-Content -LiteralPath $path
 $count=@($lines|Where-Object {$_ -match '^PASS:'}).Count
 if($count -ne $expected[$name] -or @($lines|Where-Object {$_ -match '^FAIL(?:ED)?:|FullyQualifiedErrorId'}).Count){throw ('Incomplete or failed suite: '+$name)}
 $suites+=[ordered]@{name=$name;checks=$count;passed=$true;log=$path;sha256=(Get-FileHash -LiteralPath $path).Hash}
}
$baseline=Get-Content -LiteralPath (Join-Path $root 'build\g2-baseline\G1-Acceptance.json') -Raw|ConvertFrom-Json
$userFiles=@()
foreach($item in $baseline.originalUserFiles){
 $path=Join-Path (Join-Path $env:LOCALAPPDATA 'WhaleChat') $item.name
 $exists=[IO.File]::Exists($path);$hash=if($exists){(Get-FileHash -LiteralPath $path).Hash}else{$null}
 if($exists -ne $item.exists -or $hash -ne $item.sha256){throw ('Original user file changed: '+$item.name)}
 $userFiles+=[ordered]@{name=$item.name;exists=$exists;sha256=$hash;unchanged=$true}
}
$artifacts=@()
$files=@(Get-ChildItem -LiteralPath $root -File|Where-Object {$_.Extension -in '.cs','.xaml','.exe','.html','.cmd'}|ForEach-Object FullName)
$files+=@(Get-ChildItem (Join-Path $root src) -Recurse -File | ForEach-Object FullName)
$files+=@('build\WhaleChat.Fixture.dll','docs\G2-Roleplay-Acceptance.md','docs\Growth-Learning-Implementation-Plan.md','build\G2-role-editor-440.png','build\G2-role-editor-1060.png','build\G2-role-chat-440.png','build\G2-role-chat-1060.png','build\G2-prd-440.png','build\G2-prd-1060.png')|ForEach-Object {Join-Path $root $_}
foreach($file in $files){$artifacts+=[ordered]@{file=$file.Substring($root.Length+1);sha256=(Get-FileHash -LiteralPath $file).Hash}}
$result=[ordered]@{version='0.26-g2';date='2026-11-24';status='g2-accepted';functionalChecks=814;prdChecks=24;suites=$suites;originalUserFiles=$userFiles;artifacts=$artifacts;limitations=@('G3-G7 pending','Automatic growth disabled','Text-only temporary roles; no NPC or scenario engine','Explicit outside markers and conservative mixed-message exclusion; open semantic classification deferred to G3','Production payload and late-response rejection checked with mock API; no live cloud quality evaluation','Human scoring and real seven-day trial deferred')}
$result|ConvertTo-Json -Depth 8|Set-Content -LiteralPath (Join-Path $root 'build\G2-Acceptance.json') -Encoding UTF8
Write-Host 'PASS: 814 functional checks and 24 PRD checks recorded; original user files unchanged'
