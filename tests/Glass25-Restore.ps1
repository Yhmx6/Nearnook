param([string]$Executable='WhaleChat.exe',[string]$EvidenceDirectory)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'TestMonitor.ps1')
$root=Split-Path $PSScriptRoot -Parent
$exe=(Resolve-Path (Join-Path $root $Executable)).Path
$assets=Join-Path (Split-Path $exe -Parent) 'design/glass/index.html'
$v26=Select-String -LiteralPath $assets -SimpleMatch 'id="chatPresenceBar"' -Quiet
$evidence=if($EvidenceDirectory){[IO.Path]::GetFullPath($EvidenceDirectory)}elseif($v26){Join-Path $root 'build/v26-polish/glass25-regression'}else{Join-Path $root 'build/glass25-restore'}
$archive=Join-Path ([IO.Path]::GetTempPath()) ('whale-glass25-'+[guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($archive)
[void][IO.Directory]::CreateDirectory($evidence)
$old=$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class Glass25Capture {
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string cls,string title);
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,string text);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
 [DllImport("user32.dll")] static extern IntPtr GetDlgItem(IntPtr hwnd,int id);
 [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
 public static bool ConfirmFile(IntPtr field) {
   var dialog=GetAncestor(field,2);
   var ok=GetDlgItem(dialog,1);
   return ok!=IntPtr.Zero && PostMessage(dialog,0x111,new IntPtr(1),ok);
 }
 public static bool FileName(IntPtr handle,string path) {
   if(handle==IntPtr.Zero)return false;
   IntPtr combo=FindWindowEx(handle,IntPtr.Zero,"ComboBox",null);
   IntPtr edit=FindWindowEx(combo==IntPtr.Zero?handle:combo,IntPtr.Zero,"Edit",null);
   return edit!=IntPtr.Zero && SendMessage(edit,12,IntPtr.Zero,path)!=IntPtr.Zero;
 }
 [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd,IntPtr dc,uint flags);
}
'@
$uia=[Windows.Automation.AutomationElement]
$tree=[Windows.Automation.TreeScope]::Descendants
function Start-Chat {
 $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$listener.Start()
 $script:port=$listener.LocalEndpoint.Port;$listener.Stop()
 $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1"
 $script:app=Start-Process $exe -ArgumentList @('--data-dir',('"'+$archive+'"')) -PassThru -WindowStyle Hidden
}
function Stop-Chat {
 if($app -and !$app.HasExited){$null=$app.CloseMainWindow();if(!$app.WaitForExit(7000)){$app.Kill();Write-Warning '已关闭本次测试的隔离窗口'}}
}
function Web($step){
 & node (Join-Path $PSScriptRoot 'Glass25-WebView.cjs') $port $step $archive $evidence
 if($LASTEXITCODE){throw "前端验收失败 $step，隔离目录 $archive"}
}
function Find-Id($id,$type=$null){
 $condition=[Windows.Automation.PropertyCondition]::new($uia::AutomationIdProperty,$id)
 if($type){$condition=[Windows.Automation.AndCondition]::new($condition,[Windows.Automation.PropertyCondition]::new($uia::ControlTypeProperty,$type))}
 $owner=[Windows.Automation.PropertyCondition]::new($uia::ProcessIdProperty,$app.Id)
 for($i=0;$i -lt 60;$i++){
  foreach($window in $uia::RootElement.FindAll([Windows.Automation.TreeScope]::Children,$owner)){
   $item=$window.FindFirst($tree,$condition)
   if($item -and !$item.Current.IsOffscreen){return $item}
  }
  Start-Sleep -Milliseconds 120
 }
 throw "隔离窗口中没有可见控件 $id"
}
function Invoke-Button($e){$e.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()}
try{
 Start-Chat
 Web pick
 $fileName=Find-Id '1148'
 $inputField=$fileName.FindFirst($tree,[Windows.Automation.PropertyCondition]::new($uia::ControlTypeProperty,[Windows.Automation.ControlType]::Edit))
 if(!$inputField){$inputField=$fileName}
 $photoPath=Join-Path $root 'design/companion-ui/assets/train.jpg'
 $value=$null
 if($inputField.TryGetCurrentPattern([Windows.Automation.ValuePattern]::Pattern,[ref]$value)){$value.SetValue($photoPath)}
 elseif(![Glass25Capture]::FileName([intptr]$fileName.Current.NativeWindowHandle,$photoPath)){
  $fileName.SetFocus()
  $edit=Find-Id '1001'
  $edit.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($photoPath)
 }
 if(![Glass25Capture]::ConfirmFile([intptr]$fileName.Current.NativeWindowHandle)){throw '无法确认隔离窗口的文件选择'}
 Web send
 $protocol=Find-Id 'ApiProtocol'
 $expand=$protocol.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
 foreach($name in '自动识别','OpenAI 兼容','Gemini 原生','Claude 原生'){
  $expand.Expand()
  $item=$protocol.FindFirst($tree,[Windows.Automation.PropertyCondition]::new($uia::NameProperty,$name))
  if(!$item -or !$item.Current.IsEnabled){throw "协议无法选择 $name"}
  $item.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
  if($expand.Current.ExpandCollapseState -eq 'Expanded'){$expand.Collapse()}
 }
 $online=(Find-Id 'ApiEnabled').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
 if($online.Current.ToggleState -eq 'On'){$online.Toggle()}
 (Find-Id 'ApiUrl').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('https://api.anthropic.com')
 (Find-Id 'ApiModel').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('claude-sonnet-4')
 $vision=(Find-Id 'ApiVision').GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
 if($vision.Current.ToggleState -ne 'Indeterminate'){throw '旧版设置缺省应为自动识图'}
 for($i=0;$i -lt 3 -and $vision.Current.ToggleState -ne 'On';$i++){$vision.Toggle()}
 if($vision.Current.ToggleState -ne 'On'){throw '未开启图片识图'}
 $app.Refresh()
 $rect=$uia::FromHandle($app.MainWindowHandle).Current.BoundingRectangle
 $bmp=[Drawing.Bitmap]::new([int]$rect.Width,[int]$rect.Height)
 $g=[Drawing.Graphics]::FromImage($bmp)
 try{$dc=$g.GetHdc();try{$ok=[Glass25Capture]::PrintWindow($app.MainWindowHandle,$dc,2)}finally{$g.ReleaseHdc($dc)}
  if(!$ok){throw '模型工作台截图失败'}
  $bmp.Save((Join-Path $evidence 'glass25-model.png'),[Drawing.Imaging.ImageFormat]::Png)
 }finally{$g.Dispose();$bmp.Dispose()}
 Invoke-Button (Find-Id 'ApiApply')
 Web chat
 $saved=Get-Content -LiteralPath (Join-Path $archive 'model-settings.json') -Raw -Encoding utf8 |ConvertFrom-Json
 if($saved.Protocol -ne 'anthropic' -or $saved.VisionEnabled -ne $true -or $saved.Enabled){throw '模型设置回读失败'}
 Write-Output 'PASS 玻璃控制台四种协议、三态识图、保存与返回'
 Stop-Chat
 # Advance only the synthetic archive's real activity scheduler, without waiting in real time.
 $null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.PowerShell.dll'))
 $store=[WhaleChat.ChatStore]::new((Join-Path $archive 'conversation.json'))
 $rows=$store.Load();foreach($row in $rows){$row.When=$row.When.AddMinutes(-20)};$store.Save($rows)
 $session=[WhaleChat.CompanionSession]::new($store)
 try{
  $session.Reload();$start=[datetime]::UtcNow.AddMinutes(-10);$session.Touch($start.AddMinutes(-4))
  foreach($i in 0,1,2,3){$null=$session.Tick($start.AddMinutes($i),[WhaleChat.AttentionSnapshot]::new())}
 }finally{$session.Dispose()}
 if(!($store.Load()|Where-Object {$_.Journal.State -eq 'saved'})){throw '活动回放未生成相册页'}
 Start-Chat
 Web album
 if(!$v26 -and !$EvidenceDirectory){Copy-Item -LiteralPath (Join-Path $evidence 'glass25-desktop.png') -Destination (Join-Path $root 'build/v25-glass-restored.png') -Force}
 Write-Output "PASS 默认正式入口、图片外置与重启相册。证据 $evidence"
}finally{try{Stop-Chat}finally{$env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS=$old}}
