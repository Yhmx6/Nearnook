param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
$assembly=(Resolve-Path $AssemblyPath).Path
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http,System.Runtime.Serialization
$null=[Reflection.Assembly]::LoadFrom($assembly)
Add-Type -Path (Join-Path $PSScriptRoot 'ProfileCases.cs') -ReferencedAssemblies @($assembly,'System.Core','System.Runtime.Serialization','System.Xml')
$root=Join-Path (Split-Path $PSScriptRoot -Parent) ('build\g1-profile-cases-'+[guid]::NewGuid().ToString('N'))
[ProfileCases]::Run($root) | ForEach-Object {Write-Host $_}
