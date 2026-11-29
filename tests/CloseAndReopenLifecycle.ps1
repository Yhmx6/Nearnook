param([string]$EvidenceDirectory='D:\WhaleChat\build\v39')
$ErrorActionPreference='Stop';$clock=[Diagnostics.Stopwatch]::StartNew();$root=Split-Path $PSScriptRoot -Parent
$env:WHALECHAT_TEST_ROOT=Join-Path $EvidenceDirectory 't';$env:TEMP=$env:WHALECHAT_TEST_ROOT;$env:TMP=$env:TEMP
$env:WHALECHAT_QWEN_ROOT=Join-Path $root 'build/v36/qwen';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
$env:WHALECHAT_TEST_MONITOR='secondary'
. "$PSScriptRoot/TestMonitor.ps1"
Add-Type @"
using System;using System.Runtime.InteropServices;
public static class LifecycleWindow {
 [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h,int command);
 [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
}
"@
$archive=Join-Path $env:TEMP ('life'+[guid]::NewGuid().ToString('N').Substring(0,7));[void][IO.Directory]::CreateDirectory($archive)
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$listener.Start();$port=$listener.LocalEndpoint.Port;$listener.Stop()
$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1 --mute-audio"
$checks=[Collections.Generic.List[string]]::new();$processes=[Collections.Generic.List[Diagnostics.Process]]::new()
function Check($value,[string]$label){if(!$value){throw $label};$checks.Add($label);Write-Host "PASS $label"}
function Launch { $p=Start-Process (Join-Path $root 'WhaleChat.exe') -ArgumentList @('--data-dir',$archive) -WindowStyle Hidden -PassThru;$processes.Add($p);return $p }
function Ready($p){
 for($i=0;$i -lt 100;$i++){$p.Refresh();if($p.MainWindowHandle -ne [IntPtr]::Zero){break};if($p.HasExited){throw 'Main instance exited unexpectedly'};Start-Sleep -Milliseconds 30}
 Check ($p.MainWindowHandle -ne [IntPtr]::Zero) 'Live main window'
 Move-TestWindow $p.MainWindowHandle 1050 720
 $b=Get-TestWindowPhysicalBounds $p.MainWindowHandle
 Check ($b.Left -ge $testMonitor.Left -and $b.Right -le $testMonitor.Right -and $b.Top -ge $testMonitor.Top -and $b.Bottom -le $testMonitor.Bottom) 'Window inside secondary physical work area'
 return $b
}
try {
 $first=Launch;$bounds=Ready $first
 & node "$PSScriptRoot/CloseAndReopenLifecycle.cjs" $port
 Check ($LASTEXITCODE -eq 0) 'Real embedded role and gallery opened successfully'
 $close=[Diagnostics.Stopwatch]::StartNew();Check ($first.CloseMainWindow()) 'Main close delivered'
 Check ($first.WaitForExit(4000)) 'Role and gallery instance exits within 4s';$closeMs=$close.ElapsedMilliseconds
 Check ($first.ExitCode -eq 0) 'First instance clean exit code'
 $second=Launch;$null=Ready $second
 [void][LifecycleWindow]::ShowWindow($second.MainWindowHandle,6)
 Check ([LifecycleWindow]::IsIconic($second.MainWindowHandle)) 'Second instance minimized'
 $third=Launch
 Check ($third.WaitForExit(3000)) 'Duplicate launch exits without a blocking popup'
 Check ($third.ExitCode -eq 0) 'Duplicate launch exits zero'
 for($i=0;$i -lt 50 -and [LifecycleWindow]::IsIconic($second.MainWindowHandle);$i++){Start-Sleep -Milliseconds 20}
 Check (![LifecycleWindow]::IsIconic($second.MainWindowHandle)) 'Duplicate launch restores existing main window'
 $bounds=Get-TestWindowPhysicalBounds $second.MainWindowHandle
 Check ($bounds.Left -ge $testMonitor.Left -and $bounds.Right -le $testMonitor.Right) 'Restored window remains on secondary monitor'
 [void]$second.CloseMainWindow();Check ($second.WaitForExit(4000)) 'Reopened instance exits cleanly'
 Check ($second.ExitCode -eq 0) 'Reopened instance exit code zero'
 $remaining=@(Get-CimInstance Win32_Process -Filter "Name='WhaleChat.exe'" | Where-Object {$_.CommandLine -like "*$archive*"})
 Check ($remaining.Count -eq 0) 'No lingering process for isolated archive'
 @{passed=$true;seconds=$clock.Elapsed.TotalSeconds;closeMilliseconds=$closeMs;checks=$checks;bounds=$bounds;archive=$archive}|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 (Join-Path $EvidenceDirectory 'lifecycle-results.json')
} finally {foreach($p in $processes){if(!$p.HasExited){[void]$p.CloseMainWindow();if(!$p.WaitForExit(1000)){$p.Kill()}}}}
