param()
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$ev=Join-Path $root 'build/v29-boreal-tide'
$temp=Join-Path $ev 'temp'
[void][IO.Directory]::CreateDirectory($temp)
[void][IO.Directory]::CreateDirectory((Join-Path $ev 'build'))
$oldTemp,$oldTmp,$oldRoot=$env:TEMP,$env:TMP,$env:WHALECHAT_TEST_ROOT
$oldQwen=$env:WHALECHAT_QWEN_ROOT
$env:WHALECHAT_QWEN_ROOT=Join-Path $temp 'qwen'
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
  Suite 'Glass26-Polish' @('-BorealTide')
  $capture=Get-Content "$ev/Glass26-Polish.log" -Raw
  if(!$capture.Contains('PASS WebView2 v28-video') -or !$capture.Contains('PASS WebView2 v28-restart')){throw '缺少视频播放及重启回执'}
  $report.suites['Glass28-Video.cjs']=$report.suites['Glass26-Polish']
  $report.screenshots=@(Get-ChildItem $ev -Filter '0*.png' | Sort-Object Name | ForEach-Object Name)
  if($report.screenshots.Count -ne 8){throw '八景截图不完整'}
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
  if($report.contrast.Count -ne 8 -or @($report.contrast|Where-Object {$_.failures -or $_.runs -lt 1}).Count){throw '实景文字对比度仍需复核'}
  $native=@(Get-ChildItem $ev -Filter '*-native-ink.json'|ForEach-Object {Get-Content $_.FullName -Raw -Encoding UTF8|ConvertFrom-Json|ForEach-Object {$_}})
  $report['nativeLabelSamples']=@($native|ForEach-Object {$_})
  if(@($native|Where-Object {$_.minimum -lt 4.5}).Count -or $native.Count -lt 6){throw '原生文字取样未达标'}
  $saveButton=@($native|Where-Object {$_.control -eq 'ApiApply'})
  if($saveButton.Count -ne 1 -or $saveButton[0].ink -ne '#FFFFFF' -or $saveButton[0].minimum -le 5.1){throw '保存设置白字未达到 5.1:1'}
  $report.passed=$true
}finally{
  $report|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 "$ev/results.json"
  $env:TEMP,$env:TMP,$env:WHALECHAT_TEST_ROOT=$oldTemp,$oldTmp,$oldRoot
  $env:WHALECHAT_QWEN_ROOT=$oldQwen
  Pop-Location
}
