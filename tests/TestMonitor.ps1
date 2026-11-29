# Place in the HWND's DPI context; verify separately in physical PerMonitorV2 pixels.
if (!$env:WHALECHAT_TEST_ROOT) {
 $env:WHALECHAT_TEST_ROOT = Join-Path (Split-Path $PSScriptRoot -Parent) 'build/v37/t'
 [void][IO.Directory]::CreateDirectory($env:WHALECHAT_TEST_ROOT)
 $env:TEMP=$env:WHALECHAT_TEST_ROOT;$env:TMP=$env:TEMP
}
if (!('WhaleChat.TestWindowPlacement' -as [type])) {
 $code = "#define TEST_MONITOR
" + [IO.File]::ReadAllText((Join-Path (Split-Path $PSScriptRoot -Parent) 'src/UI/TestWindowPlacement.cs'))
 Add-Type -TypeDefinition $code
}
$testMonitor = [WhaleChat.TestWindowPlacement]::WorkArea()
$testScreenX = $testMonitor.Left
$testScreenY = $testMonitor.Top
function Move-TestWindow([IntPtr]$Handle, [int]$Width, [int]$Height) {
 [WhaleChat.TestWindowPlacement]::Place($Handle, $Width, $Height)
}
function Get-TestWindowPhysicalBounds([IntPtr]$Handle) {
 [WhaleChat.TestWindowPlacement]::PhysicalBounds($Handle)
}
