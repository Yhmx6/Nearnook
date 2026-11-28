param([Parameter(Mandatory=$true)][string]$AssemblyPath,[Parameter(Mandatory=$true)][string]$Report)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$dir=Join-Path $PWD ('build\decision-replay-'+[guid]::NewGuid().ToString('N'));$null=New-Item -ItemType Directory $dir
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
$now=[datetime]::UtcNow;$tickTime=$now.AddMinutes(4)
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
$wish=[WhaleChat.Message]::new($true,'我们一起聊聊摄影吧');$wish.When=$now.AddDays(-2);$wish.Branch='摄影';$wish.WishTopic='摄影';$wish.WishQuote='想选一张有层次的照片';$wish.WishState='open';$rows.Add($wish)
$answer=[WhaleChat.Message]::new($false,'我也想看看');$answer.When=$wish.When;$rows.Add($answer)
$due=[WhaleChat.Message]::new($true,'1分钟后问我画稿进度');$due.FollowUpDue=$now.AddMinutes(1);$due.FollowUpState='pending';$due.FollowUpTopic='画稿进度';$rows.Add($due)
$rows.Add([WhaleChat.Message]::new($false,'记下了。'));$store.Save($rows)
function OpenChat {
 $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false;$w.Show()
 $script:tick=$chat.GetType().GetMethod('CheckFollowUp',$flags)
}
function Click($name){$w.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
function Quiet($enable){Click ConsoleOpen;Click BehaviorToggle;$w.FindName('QuietBox').IsChecked=$enable;Click QuietBox;Click ChatNav}
$steps=[Collections.Generic.List[object]]::new()
function Tick($label,$time=$tickTime) {
 $field=$chat.GetType().GetField('lastInteraction',$flags)
 if($field){$field.SetValue($chat,$now.AddMinutes(-4))}
 else {$session=$chat.GetType().GetField('session',$flags).GetValue($chat);$session.Touch($now.AddMinutes(-4))}
 $null=$tick.Invoke($chat,@($time,$true))
 $saved=$store.Load();$steps.Add([ordered]@{event=$label;public=@($saved|Where-Object Proactive|ForEach-Object Text);appointment=($saved|Where-Object MessageId -eq $due.MessageId).FollowUpState;wish=($saved|Where-Object MessageId -eq $wish.MessageId).WishState})
}
try {
 OpenChat
 $draft=$w.FindName('Draft');$draft.Text='正在写';Tick 'draft';$draft.Clear()
 $composition=$chat.GetType().GetField('composing',$flags);$composition.SetValue($chat,$true);Tick 'IME';$composition.SetValue($chat,$false)
 Click ApiToggle;Tick 'settings';Click ApiClose
 $request=$chat.GetType().GetField('request',$flags);$token=[Threading.CancellationTokenSource]::new();$request.SetValue($chat,$token);Tick 'in-flight';$request.SetValue($chat,$null);$token.Dispose()
 Quiet $true;Tick 'quiet'
 Quiet $false;Tick 'quiet-release'
 Tick 'three-seconds-later' ($tickTime.AddSeconds(3))
 Tick 'four-minutes-later' ($tickTime.AddMinutes(4))
 $w.Close();OpenChat;Tick 'reopened' ($tickTime.AddMinutes(8))
 $steps | ConvertTo-Json -Depth 6 | Set-Content -Encoding UTF8 $Report
 Write-Host ('Saved '+$steps.Count+' replay steps to '+$Report)
} finally {if($w){$w.Close()}}
