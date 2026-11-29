param([string]$ManifestPath='build/Stage2-Freeze.json')
$ErrorActionPreference='Stop';$manifestFile=(Resolve-Path -LiteralPath $ManifestPath).Path
$root=Split-Path (Split-Path $manifestFile -Parent) -Parent
$entries=[IO.File]::ReadAllText($manifestFile)|ConvertFrom-Json
$files=@(Get-ChildItem -LiteralPath "$root/src" -Filter '*.cs' -File -Recurse)+@(Get-ChildItem -LiteralPath "$root/src/UI" -Filter '*.xaml' -File)
$files+=@('Build.cmd','Open-PRD.cmd','Open-EffectsGallery.cmd','Preview-Migration.cmd','Setup-Qwen.cmd'|ForEach-Object {Get-Item -LiteralPath (Join-Path $root $_)})
$files+=@(Get-ChildItem -LiteralPath $root -Filter 'Test-*.cmd' -File)
$expected=@($files|ForEach-Object {$_.FullName.Substring($root.Length+1).Replace('\','/')}|Sort-Object -Unique)
$actual=@($entries|ForEach-Object {$_.file.Replace('\','/')}|Sort-Object -Unique)
if($entries.Count -ne $actual.Count -or (Compare-Object $expected $actual)){throw 'Freeze coverage differs from the current production file set'}
foreach($entry in $entries){
 $path=[IO.Path]::GetFullPath((Join-Path $root $entry.file))
 if(!$path.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Freeze path escaped the project'}
 if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $entry.sha256){throw "Implementation changed after holdout freeze: $($entry.file)"}
}
Write-Host "PASS Stage 2 freeze integrity and coverage: $($entries.Count) files"
