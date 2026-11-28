param([string]$AssemblyPath='build/WhaleChat.PowerShell.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$dir=Join-Path $env:TEMP ('whale-control-'+[guid]::NewGuid().ToString('N'))
$file=Join-Path $dir 'conversation.json'
$store=[WhaleChat.ChatStore]::new($file)
function Open {
 $script:controller=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new())
 $script:w=$controller.View;$w.ShowActivated=$false;$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.Show()
}
function Find($name){$w.FindName($name)}
function Click($name){(Find $name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));$w.UpdateLayout()}
function Check($ok,$label){if(!$ok){throw "FAILED: $label"};Write-Host "PASS: $label"}
function Pick($label){$p=Find RecordPicker; $p.SelectedItem=@($p.Items|Where-Object {$_.ToString().Contains($label)})[0]; Check ($null -ne $p.SelectedItem) "selected $label"}
$seed=[Collections.Generic.List[WhaleChat.Message]]::new()
$m=[WhaleChat.Message]::new($true,'我喜欢喝乌龙茶');$m.PreferenceKey='饮品';$m.PreferenceValue='乌龙茶';$m.Mentions=2
$seed.Add($m);$seed.Add([WhaleChat.Message]::new($false,'记住啦'))
$m=[WhaleChat.Message]::new($true,'我通过了摄影考试');$m.MemoryName='摄影考试';$m.MemoryNote='通过了摄影考试';$m.MemoryTier='long';$m.MemoryDate='2026-11-12'
$seed.Add($m);$seed.Add([WhaleChat.Message]::new($false,'恭喜'))
$store.Save($seed)
try {
 Open
 (Find Draft).Text='还没说完'
 Check (!(Find ApiToggle).IsVisible -and !(Find MemoryToggle).IsVisible -and (Find ConsoleOpen).IsVisible) 'single management entry'
 Click CharacterName
 $near=$w.OwnedWindows[0]
 Check ($near.FindName('StatusTab').IsSelected -and !$near.FindName('SaveCard').IsVisible) 'name opens read-only status'
 $near.Close()
 Click ConsoleOpen
 Check ((Find MemoryPanel).IsVisible -and !(Find Draft).IsVisible) 'memory management is outside chat'
 Pick '乌龙茶';Click RecordLocate
 Check ((Find RecordSource).Text.Contains('▶ 你') -and (Find RecordSource).Text.Contains('记住啦')) 'original exchange in console'
 (Find RecordDislike).IsChecked=$true;Click RecordSave
 Check (([WhaleChat.PreferenceMemory]::Entries($store.Load())|Select-Object -First 1).Disliked) 'saved new stance'
 Pick '摄影考试';(Find RecordValue).Text='仅通过理论';Click RecordSave
 $rows=$store.Load()
 Check ($rows[2].Text -eq '我通过了摄影考试' -and $rows[2].MemoryNote -eq '仅通过理论') 'edit preserves source'
 Pick '摄影考试';Click RecordForget;Check ($store.Load()[2].MemoryTier -eq 'long') 'destructive action awaits confirmation';Click RecordForget
 Check ($store.Load()[2].MemoryTier -eq 'removed') 'single memory removed'
 (Find NewName).Text='纪念日';(Find NewValue).Text='6月2日';Click NewRecord
 Pick '纪念日';Check (!(Find RecordLocate).IsEnabled) 'manual memory has no fabricated source'
 Click BehaviorToggle
 (Find QuietBox).IsChecked=$true;Click QuietBox
 (Find AppointmentTopic).Text='画稿';Click Schedule
 Check ((Find AppointmentInfo).Text.Contains('画稿')) 'appointment created in console'
 Click NearToggle
 $editor=$controller.GetType().GetField('near','Instance,NonPublic').GetValue($controller)
 $role=$editor.GetType().GetProperty('View',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($editor,$null)
 $role.FindName('Identity').Text='测试身份';$role.FindName('SaveCard').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
 Check ((Get-Content -LiteralPath $store.CardPath -Encoding UTF8 -Raw | ConvertFrom-Json).Identity -eq '测试身份') 'role card saved in console'
 Click ApiToggle;Check ((Find ApiPanel).IsVisible -and (Find QwenStatus).Text) 'model and Qwen in console'
 Click ChatNav
 Check ((Find Draft).Text -eq '还没说完' -and (Find Rows).Children.Count -eq 5) 'draft survives and only four original messages render'
 $export=Join-Path $dir 'recent.json';$store.ExportRecent($export,$store.Load())
 Check ((Get-Content -Raw -LiteralPath $export -Encoding UTF8|ConvertFrom-Json).messages.Count -eq 4) 'no management events in export'
 $w.Close();Open;Click ConsoleOpen;Pick '纪念日';Click BehaviorToggle
 Check ((Find QuietBox).IsChecked -and (Find AppointmentInfo).Text.Contains('画稿')) 'quiet setting and appointment survive restart'
 Click CancelDue;Check (!(Find CancelDue).IsEnabled) 'cancel saved appointment'
 Click ChatNav;(Find Draft).Text='忘记记忆：纪念日';Click Send
 Check ((Find ConsolePage).IsVisible -and @($store.Load()|Where-Object MemoryName -eq '纪念日').Count -eq 1) 'typed administrative command opens console without modifying records'
} finally {if($w){$w.Close()};if([IO.Directory]::Exists($dir)){[IO.Directory]::Delete($dir,$true)}}
