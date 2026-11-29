param([switch]$StorageOnly,[string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
Set-Location -LiteralPath $root
$dotnet=Join-Path $env:USERPROFILE '.dotnet/dotnet.exe'
if(Test-Path $dotnet){$env:DOTNET_ROOT=Split-Path $dotnet}else{$dotnet='dotnet'}
$run=Join-Path ([IO.Path]::GetTempPath()) ('whale-storage-'+[guid]::NewGuid().ToString('N'))
$evidence=if($EvidenceDirectory){[IO.Path]::GetFullPath($EvidenceDirectory)}else{Join-Path $root 'build/milestone-c'}
[void][IO.Directory]::CreateDirectory($run)
[void][IO.Directory]::CreateDirectory($evidence)
& .\Build.cmd
if($LASTEXITCODE){throw '正式构建失败'}
& .\Build.cmd --fixture-keys
if($LASTEXITCODE){throw '旧脚本测试程序集构建失败'}
# Produce and read historical wire formats in the Windows PowerShell 5.1 runtime.
$legacy=Join-Path $PSScriptRoot 'StorageChecks/FrameworkArchive.ps1'
& powershell -NoProfile -File $legacy -Archive $run
if($LASTEXITCODE){throw '生成旧格式样本失败'}
& $dotnet run -c Release --project tests/StorageChecks/WhaleChat.StorageChecks.csproj -- $run (Join-Path $evidence 'storage.json')
if($LASTEXITCODE){throw 'NET 8 存储验收失败'}
& powershell -NoProfile -File $legacy -Archive $run -Verify
if($LASTEXITCODE){throw '旧版回读失败'}
if(!$StorageOnly){
 # Framework replay fixtures append hashed media and atomic-write names. Keep their
 # isolated root short enough for the legacy runtime's MAX_PATH boundary.
 $replayRoot=if($env:WHALECHAT_TEST_ROOT){$env:WHALECHAT_TEST_ROOT}else{$evidence}
 $replay=Join-Path $replayRoot ('r-'+[guid]::NewGuid().ToString('N').Substring(0,8))
 & (Join-Path $PSScriptRoot 'MilestoneC-Regressions.ps1') -RunDirectory $replay
 $prior=$env:WHALECHAT_UI_EVIDENCE
 try{
  $env:WHALECHAT_UI_EVIDENCE=$evidence
  & powershell -NoProfile -STA -ExecutionPolicy Bypass -File tests/MilestoneB-CompanionUiAcceptance.ps1
  if($LASTEXITCODE){throw '正式窗口回放失败'}
  Copy-Item (Join-Path $evidence 'host-1100.png') (Join-Path $evidence 'host-polished.png') -Force
 }finally{$env:WHALECHAT_UI_EVIDENCE=$prior}
}

