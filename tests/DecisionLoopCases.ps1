param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http,System.Runtime.Serialization
$assembly=(Resolve-Path $AssemblyPath).Path
$null=[Reflection.Assembly]::LoadFrom($assembly)
Add-Type -Path (Join-Path $PSScriptRoot 'DecisionLoopCases.cs') -ReferencedAssemblies $assembly,System.Core,System.Runtime.Serialization
$folder=Join-Path $PWD ('build\decision-cases-'+[guid]::NewGuid().ToString('N'))
[DecisionLoopCases]::Run($folder) | ForEach-Object {Write-Host $_}
