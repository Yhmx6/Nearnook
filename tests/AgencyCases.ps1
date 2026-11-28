param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http,System.Runtime.Serialization
$assembly=(Resolve-Path $AssemblyPath).Path;$null=[Reflection.Assembly]::LoadFrom($assembly)
Add-Type -Path (Join-Path $PSScriptRoot 'AgencyCases.cs') -ReferencedAssemblies $assembly,System.Core,System.Runtime.Serialization
$visual=[Windows.Media.DrawingVisual]::new();$draw=$visual.RenderOpen();$draw.DrawRectangle([Windows.Media.Brushes]::LightSlateGray,$null,[Windows.Rect]::new(0,0,320,240));$draw.Close()
$bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new(320,240,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($visual)
$jpg=[Windows.Media.Imaging.JpegBitmapEncoder]::new();$jpg.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap));$stream=[IO.MemoryStream]::new();$jpg.Save($stream);$picture=[Convert]::ToBase64String($stream.ToArray());$stream.Dispose()
$folder=Join-Path $PWD ('build\agency-cases-'+[guid]::NewGuid().ToString('N'))
[AgencyCases]::Run($folder,$picture)|ForEach-Object {Write-Host $_}
