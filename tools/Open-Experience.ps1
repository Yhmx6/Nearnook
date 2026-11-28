param([switch]$NoBrowser)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent;$url='http://127.0.0.1:18766'
if(Test-Path -LiteralPath (Join-Path $root 'trial/deferred.json')){Write-Output 'Human rating is deferred. No service was started.';return}
function Ready {
 try{$data=Invoke-RestMethod ($url+'/api/state') -TimeoutSec 2;return $data.pairs.Count -eq 20 -and $data.state.scope.Contains('LocalDemo')}catch{return $false}
}
if(!(Ready)){
 $node=(Get-Command node.exe -ErrorAction SilentlyContinue).Source
 if(!$node -and (Test-Path -LiteralPath 'D:\nodejs\node.exe')){$node='D:\nodejs\node.exe'}
 if(!$node){throw 'Node.js was not found. Install Node.js to open the local experience record.'}
 $null=Start-Process -FilePath $node -ArgumentList @(('"'+(Join-Path $PSScriptRoot 'trial-server.cjs')+'"'),'--port','18766') -WorkingDirectory $root -WindowStyle Hidden -RedirectStandardOutput (Join-Path $root 'build/Stage6-server.log') -RedirectStandardError (Join-Path $root 'build/Stage6-server-error.log') -PassThru
 $ready=$false;foreach($attempt in 1..20){if(Ready){$ready=$true;break};Start-Sleep -Milliseconds 250}
 if(!$ready){throw 'The experience page did not start. See build/Stage6-server-error.log.'}
}
if(!$NoBrowser){Start-Process $url}
Write-Output $url
