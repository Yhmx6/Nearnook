param([Parameter(Mandatory=$true)][string]$AssemblyPath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml,System.Net.Http
$binary=(Resolve-Path -LiteralPath $AssemblyPath).Path
$null=[Reflection.Assembly]::LoadFrom($binary)
$testDir=Join-Path ([IO.Path]::GetTempPath()) ('WhaleChat-turn-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($testDir)
$store=[WhaleChat.ChatStore]::new((Join-Path $testDir 'conversation.json'))
$history=[Collections.Generic.List[WhaleChat.Message]]::new()
$past=[datetime]::UtcNow.AddDays(-35)
foreach($sample in @(@('摄影考试','摄影理论和实操都已通过'),@('摄影展','在美术馆看了黑白街头作品'),@('古琴课','周末学了古琴的指法'),@('搬家','新住处在桂花巷'),@('帆船证书','拿到了小帆船驾驶资格'),@('钢琴演奏会','和姐姐去听了肖邦夜曲'))) {
    $message=[WhaleChat.Message]::new($true,'那件事是'+$sample[1])
    $message.When=$past; $message.MemoryDate=$past.ToLocalTime().ToString('yyyy-MM-dd')
    $message.MemoryTier='long'; $message.MemoryName=$sample[0]; $message.MemoryNote=$sample[1]
    $history.Add($message)
    $answer=[WhaleChat.Message]::new($false,'我记下了。'); $answer.When=$past; $history.Add($answer)
}
$store.Save($history)
$results=[Collections.Generic.List[object]]::new()
$w=$null
function Say([string]$query,[string]$need,[string]$exclude) {
    $before=$store.Load().Count
    $w.FindName('Draft').Text=$query
    $button=$w.FindName('Send')
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    $until=[datetime]::UtcNow.AddSeconds(90)
    do {
        $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
        $messages=$store.Load()
        if($messages.Count -gt $before) {break}
        if([datetime]::UtcNow -gt $until){throw ('桌面未保存回复：'+$query+' '+$w.FindName('Issue').Text)}
        Start-Sleep -Milliseconds 30
    } while($true)
    $last=$messages[$messages.Count-1]
    $pass=($messages.Count -eq $before+2 -and $messages[$before].Text -eq $query -and !$last.Mine -and $last.Text -and
        (!$need -or $last.Text -match $need) -and (!$exclude -or $last.Text -notmatch $exclude))
    $results.Add([pscustomobject]@{query=$query; reply=$last.Text; pass=[bool]$pass})
    Write-Host ('['+$pass+'] '+$query+' -> '+$last.Text)
}
try {
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new([Windows.Threading.Dispatcher]::CurrentDispatcher))
    $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new())
    $w=$chat.View; $w.ShowActivated=$false; $w.WindowStartupLocation='Manual'
    $w.Left=-15000; $w.Top=-15000; $w.ShowInTaskbar=$false; $w.Show()
    Say '我学拍照的那个资格考得怎么样' '摄影理论和实操都已通过' '帆船'
    Say '那次听肖邦是跟谁去的' '姐姐' '帆船'
    Say '我上次学的是哪种七弦乐器' '古琴' '钢琴'
    Say '我搬到哪条巷子了' '桂花巷' ''
    Say '上次我学的是哪种管乐器' '' '周末学了古琴的指法'
    Say '我上次学的是哪种六弦乐器' '' '古琴课|周末学了古琴的指法'
    Say '上次我搬到哪座海岛了' '' '桂花巷'
    Say '我打算搬到哪条巷子比较合适' '' '桂花巷'
    Say '我朋友上次搬到哪条巷子了' '' '桂花巷'
    Say '朋友的摄影考试要带什么证件' '' '摄影理论和实操都已通过|黑白街头作品'
    function DeskClick($name) { $w.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent)) }
    function SelectExam {
        DeskClick 'ConsoleOpen'
        $p=$w.FindName('RecordPicker')
        $p.SelectedItem=@($p.Items|Where-Object {$_.ToString().Contains('摄影考试')})[0]
        if (!$p.SelectedItem) {throw '未找到测试记忆'}
    }
    SelectExam
    $w.FindName('RecordValue').Text='仅通过摄影理论，实操待考'
    DeskClick 'RecordSave'
    if (($store.Load() | Where-Object MemoryName -eq '摄影考试').MemoryNote -ne '仅通过摄影理论，实操待考') {throw '控制台更正失败'}
    DeskClick 'ChatNav'
    Say '我的实操已经通过了吗' '实操待考' '理论和实操都已通过'
    SelectExam; DeskClick 'RecordForget'; DeskClick 'RecordForget'; DeskClick 'ChatNav'
    if (@($store.Load()|Where-Object MemoryName -eq '摄影考试').Count) {throw '控制台忘记失败'}
    Say '摄影考试结果呢' '' '摄影展|黑白街头作品|实操待考|理论和实操都已通过'
} finally {
    if($w){$w.Close()}
    $dest=Join-Path (Split-Path $binary) ('DesktopMemoryTurns-'+[datetime]::Now.ToString('yyyyMMdd-HHmmss-fff')+'.json')
    [IO.File]::WriteAllText($dest,(ConvertTo-Json -InputObject $results.ToArray() -Depth 4),[Text.UTF8Encoding]::new($true))
    Write-Host $dest
    if([IO.Directory]::Exists($testDir)){[IO.Directory]::Delete($testDir,$true)}
}
if($results.Count -ne 12 -or @($results | Where-Object { !$_.pass }).Count){throw '桌面回复验收未全部通过，详见 DesktopMemoryTurns 报告。'}
