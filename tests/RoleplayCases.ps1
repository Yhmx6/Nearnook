param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http,System.Runtime.Serialization
$assembly=(Resolve-Path $AssemblyPath).Path
$null=[Reflection.Assembly]::LoadFrom($assembly)
Add-Type -Path (Join-Path $PSScriptRoot 'RoleplayCases.cs') -ReferencedAssemblies @($assembly,'System.Core','System.Runtime.Serialization','System.Xml')
$root=Join-Path (Split-Path $PSScriptRoot -Parent) ('build\g2-cases-'+[guid]::NewGuid().ToString('N'))
try{[RoleplayCases]::Run($root)|ForEach-Object {Write-Host $_}}catch{[RoleplayCases]::Progress|ForEach-Object {Write-Host $_};Write-Host $_.Exception.InnerException.ToString();throw}
