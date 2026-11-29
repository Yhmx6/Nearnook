param([string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$ev=if($EvidenceDirectory){$EvidenceDirectory}else{Join-Path $root 'build/v31-glass-workbench'}
$temp=Join-Path $ev 'temp'
[void][IO.Directory]::CreateDirectory($temp)
[void][IO.Directory]::CreateDirectory((Join-Path $ev 'build'))
$oldTemp,$oldTmp,$oldRoot=$env:TEMP,$env:TMP,$env:WHALECHAT_TEST_ROOT
$oldQwen=$env:WHALECHAT_QWEN_ROOT; $oldQwenDir=$env:WHALECHAT_QWEN_DIR
$env:WHALECHAT_QWEN_ROOT=Join-Path $temp 'qwen'
$env:WHALECHAT_QWEN_DIR=Join-Path $temp 'qwen'
$env:TEMP=$temp
$env:TMP=$temp
$env:WHALECHAT_TEST_ROOT=$ev
$report=[ordered]@{date=(Get-Date -Format o);suites=[ordered]@{};assets=0;contrast=@();screenshots=@();passed=$false}
function Run([string]$name,[string]$tool,[string[]]$arguments){
  $ErrorActionPreference='Continue'
  & $tool @arguments 2>&1 | ForEach-Object { $_.ToString() } | Set-Content -Encoding UTF8 "$ev/$name.log"
  $ErrorActionPreference='Stop'
  $report.suites[$name]=$LASTEXITCODE
  Write-Host "$name · $LASTEXITCODE"
  if($LASTEXITCODE){throw ("$name 失败。"+(Get-Content "$ev/$name.log" -Tail 6|Out-String))}
}
function Suite([string]$name,[string[]]$options=@()){
  Run $name powershell (@('-NoProfile','-STA','-ExecutionPolicy','Bypass','-File',"$PSScriptRoot/$name.ps1")+$options)
}
Push-Location $root
try{
  Run 'Build' "$root/Build.cmd" @()
  Run 'Fixture' "$root/Build.cmd" @('--fixture-keys')
  foreach($log in 'Build','Fixture'){
    $content=Get-Content "$ev/$log.log" -Raw
    if($content -match '(?im)^\s*[1-9]\d*\s+(?:个警告|个错误|Warning|Error)'){throw "$log 出现构建诊断"}
  }
  $src=(Resolve-Path design/glass).Path
  $dst=(Resolve-Path bin/Release/net8.0-windows/design/glass).Path
  $files=@(Get-ChildItem $src -Recurse -File)
  if($files.Count -ne @(Get-ChildItem $dst -Recurse -File).Count){throw '发布资源数不一致'}
  foreach($file in $files){
    $copy=Join-Path $dst $file.FullName.Substring($src.Length+1)
    if((Get-FileHash $file.FullName).Hash -ne (Get-FileHash $copy).Hash){throw "资源不一致 $copy"}
  }
  $report.assets=$files.Count
  if(Test-Path "$ev/group-coverage.jsonl"){Set-Content "$ev/group-coverage.jsonl" '' -NoNewline}
  Suite 'Glass31-Workbench' @('-EvidenceDirectory',$ev)
  $report.suites['Glass31-Workbench.cjs']=$report.suites['Glass31-Workbench']
  $report['workbench']=@('checks','narrow','restart','save-failure','save-retry'|ForEach-Object {
    $check=Get-Content "$ev/workbench-$_.json" -Raw -Encoding UTF8|ConvertFrom-Json
    if(!$check.passed){throw '工作台专项缺少通过回执'}
    $check
  })
  Suite 'Glass26-Polish' @('-LiquidMagnifier','-EvidenceDirectory',$ev)
  $capture=Get-Content "$ev/Glass26-Polish.log" -Raw
  if(!$capture.Contains('PASS WebView2 v28-video') -or !$capture.Contains('PASS WebView2 v28-restart')){throw '缺少视频播放及重启回执'}
  $report.suites['Glass28-Video.cjs']=$report.suites['Glass26-Polish']
  $loupe=Get-Content "$ev/loupe-checks.json" -Raw -Encoding UTF8|ConvertFrom-Json
  if(!$loupe.passed -or $loupe.hold.scale -ne 1.36 -or $loupe.rest.error -ge .5){throw '放大镜专项未通过'}
  $report['loupe']=$loupe
  $report.suites['Glass30-Loupe.cjs']=0
  Run 'Glass30-Kit' node @("$PSScriptRoot/Glass30-Kit.cjs")
  $report['groupCoverage']=@(Get-Content "$ev/group-coverage.jsonl"|Where-Object {$_}|ForEach-Object {$_|ConvertFrom-Json})
  if($report.groupCoverage.Count -ne 5){throw '分组放大镜覆盖不完整'}
  $report.screenshots=@(Get-ChildItem $ev -Filter '0*.png' | Sort-Object Name | ForEach-Object Name)
  if($report.screenshots.Count -ne 9){throw '九景截图不完整'}
  Suite 'GlassDesktopSmoke'
  Suite 'Glass25-Restore' @('-EvidenceDirectory',"$ev/glass25")
  Suite 'DesktopNavigationLayout'
  $checks=(Get-Content "$ev/DesktopNavigation-Release.json" -Raw -Encoding UTF8|ConvertFrom-Json).checks
  if($checks.Count -ne 49 -or @($checks|Where-Object {!$_.pass}).Count){throw '几何断言未全部通过'}
  $report['layoutChecks']=$checks.Count
  Push-Location $ev
  try{
    foreach($name in 'ProfileDesktop','RoleplayDesktop'){Suite $name @('-AssemblyPath',"$root/build/WhaleChat.Fixture.dll")}
  }finally{Pop-Location}
  Suite 'MilestoneC-DotNet8AndStorage' @('-EvidenceDirectory',"$ev/storage")
  $report.contrast=@(Get-ChildItem $ev -Filter '*-contrast.json'|ForEach-Object {
    $c=Get-Content $_.FullName -Raw -Encoding UTF8|ConvertFrom-Json
    [ordered]@{scene=$_.BaseName;runs=$c.runs;minimum=$c.minimum;failures=$c.failures.Count}
  })
  if($report.contrast.Count -ne 28 -or @($report.contrast|Where-Object {$_.failures -or $_.runs -lt 1}).Count){throw '实景文字对比度仍需复核'}
  $native=@(Get-ChildItem $ev -Filter '*-native-ink.json'|ForEach-Object {Get-Content $_.FullName -Raw -Encoding UTF8|ConvertFrom-Json|ForEach-Object {$_}})
  $report['nativeLabelSamples']=@($native|ForEach-Object {$_})
  if(@($native|Where-Object {$_.minimum -lt 4.5}).Count -or $native.Count -lt 6){throw '原生文字取样未达标'}
  $saveButton=@($native|Where-Object {$_.control -eq 'ApiApply'})
  if($saveButton.Count -ne 1 -or $saveButton[0].ink -ne '#FFFFFF' -or $saveButton[0].minimum -le 5.1){throw '保存设置白字未达到 5.1:1'}
  $report['assetHashes']=@($files|ForEach-Object {
    $relative=$_.FullName.Substring($src.Length+1)
    $hash=(Get-FileHash $_.FullName).Hash
    if($hash -ne (Get-FileHash (Join-Path $dst $relative)).Hash){throw "最终资源不同步 $relative"}
    [ordered]@{path=$relative;sha256=$hash}
  })
  Run 'NativeContracts' node @("$PSScriptRoot/Glass31-Contracts.cjs")
  $report['screenshots']=@(Get-ChildItem $ev -Filter '*.png'|Where-Object {$_.Name -notlike 'failure-*' -and $_.Name -notlike 'v31-*-failure.png'}|Sort-Object Name|ForEach-Object Name)
  $report.passed=$true
}finally{
  $report|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 "$ev/results.json"
  $env:TEMP,$env:TMP,$env:WHALECHAT_TEST_ROOT=$oldTemp,$oldTmp,$oldRoot
  $env:WHALECHAT_QWEN_ROOT=$oldQwen; $env:WHALECHAT_QWEN_DIR=$oldQwenDir
  Pop-Location
}
