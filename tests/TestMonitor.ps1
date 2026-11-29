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
function Select-TestComboItem($Combo, [string]$Name='') {
 # UIA expand state and a visible/selectable popup item are separate observations.
 # Do not steal foreground focus; re-open if desktop activation collapsed the popup.
 $expand=$Combo.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
 $kind=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty,[Windows.Automation.ControlType]::ListItem)
 $condition=if($Name){[Windows.Automation.AndCondition]::new($kind,[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty,$Name))}else{$kind}
 for($attempt=0;$attempt -lt 60;$attempt++){
  if($expand.Current.ExpandCollapseState -ne 'Expanded'){$expand.Expand()}
  Start-Sleep -Milliseconds 100
  try {
   $item=$Combo.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
   if(!$item -or !$item.Current.IsEnabled -or $item.Current.IsOffscreen){continue}
   $selection=$item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern)
   $selection.Select()
   if(!$selection.Current.IsSelected){continue}
   if($expand.Current.ExpandCollapseState -eq 'Expanded'){$expand.Collapse()}
   return
  } catch [Windows.Automation.ElementNotAvailableException] { continue }
 }
 throw "Visible UIA combo item was not selected within readiness timeout: $Name"
}
