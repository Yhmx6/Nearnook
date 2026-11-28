param([string]$Executable='WhaleChat.exe')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$dir=Join-Path ([IO.Path]::GetTempPath()) ('whale-ui-b-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($dir)|Out-Null
$tcp=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$tcp.Start()
$port=$tcp.LocalEndpoint.Port;$tcp.Stop()
$old=$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
try {
 $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1"
 $exe=(Resolve-Path (Join-Path $root $Executable)).Path
 $process=Start-Process $exe -ArgumentList @('--companion-ui','--data-dir',('"'+$dir+'"')) -PassThru -WindowStyle Hidden
 & node (Join-Path $PSScriptRoot 'MilestoneB-WebView.cjs') $port $dir
 if($LASTEXITCODE -ne 0){throw "WebView2 验收失败，隔离目录 $dir"}
 Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
 $uia=[Windows.Automation.AutomationElement]
 $scope=[Windows.Automation.TreeScope]::Descendants
 $match=[Windows.Automation.PropertyCondition]::new($uia::AutomationIdProperty,'ReturnToGlass')
 $deadline=[datetime]::UtcNow.AddSeconds(7)
 do {
  $process.Refresh();$window=$uia::FromHandle($process.MainWindowHandle)
  $back=$window.FindFirst($scope,$match)
  if($back -and !$back.Current.IsOffscreen){break}
  Start-Sleep -Milliseconds 100
 }while([datetime]::UtcNow -lt $deadline)
 if(!$back -or $back.Current.IsOffscreen){throw '原生诊断入口未显示'}
 $back.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
 Write-Output 'PASS 原生诊断工作台及返回按钮'
}finally{
 $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=$old
 if($process -and !$process.HasExited){$null=$process.CloseMainWindow();if(!$process.WaitForExit(4000)){$process.Kill()}}
}