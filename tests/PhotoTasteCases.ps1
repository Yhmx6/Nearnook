# Run in Windows PowerShell 5.1, STA. All conversations and photos here are synthetic.
param([switch]$Live)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$project = Split-Path $PSScriptRoot -Parent
$assembly = [Reflection.Assembly]::LoadFrom((Join-Path $project 'build/WhaleChat.PowerShell.dll'))
$folder = Join-Path ([IO.Path]::GetTempPath()) ('WhaleChat-photo-' + [guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($folder)
$store = [WhaleChat.ChatStore]::new((Join-Path $folder 'conversation.json'))
[Threading.SynchronizationContext]::SetSynchronizationContext(
    [Windows.Threading.DispatcherSynchronizationContext]::new([Windows.Threading.Dispatcher]::CurrentDispatcher))
function OpenChat {
    $script:chat = [WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new())
    $script:w = $chat.View
    $w.WindowStartupLocation='Manual'; $w.Top=-15000; $w.Left=-15000
    $w.ShowInTaskbar=$false; $w.ShowActivated=$false; $w.Show()
}
function Click($win,$name) { $win.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent)) }
function Say($text) {
    $count=$store.Load().Count
    $w.FindName('Draft').Text=$text; Click $w Send
    $deadline=[DateTime]::UtcNow.AddSeconds(75)
    while ($w.FindName('CancelRequest').IsVisible) {
        $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
        if ([datetime]::UtcNow -gt $deadline) { throw 'Reply timed out.' }
        Start-Sleep -Milliseconds 25
    }
    if ($store.Load().Count -ne $count+2) { throw ('Reply was not committed: ' + $w.FindName('Issue').Text) }
    return $store.Load()[-1].Text
}
function Branches { [WhaleChat.CharacterState]::Build($store.Load(),[datetime]::UtcNow).Branches }
function Check($condition,$label) { if (!$condition) {throw "FAIL: $label"}; Write-Host "PASS: $label" }
function AssertPreview {
    $img=Join-Path $folder 'sample.png'
    $pixels=[byte[]](200,120,50,100,120,220)
    $source=[Windows.Media.Imaging.BitmapSource]::Create(2,1,96,96,[Windows.Media.PixelFormats]::Rgb24,$null,$pixels,6)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($source))
    $stream=[IO.File]::Create($img)
    try {$encoder.Save($stream)} finally {$stream.Dispose()}
    $reader=$assembly.GetType('WhaleChat.PhotoAttachments').GetMethod('Read',[Reflection.BindingFlags]'Static,NonPublic')
    $argsRead=[object[]]::new(1); $argsRead[0]=[string[]]@($img,$img)
    $previews=$reader.Invoke($null,$argsRead)
    $argsPreview=[object[]]::new(1); $argsPreview[0]=$previews
    $chat.GetType().GetMethod('SetPhotos',[Reflection.BindingFlags]'Instance,NonPublic').Invoke($chat,$argsPreview)
    Check ($w.FindName('PendingPhotos').Children.Count -eq 2) 'two real PNG inputs produce local draft previews'
    [IO.File]::Delete($img)
}
try {
    OpenChat
    AssertPreview
    $answer=Say '第一张是夕阳，第二张是雾景，你更喜欢哪张？'
    Check ($answer.Contains('先看雾景') -and $answer.Contains('轮廓')) 'character chooses fog and explains its appeal'
    Check ($store.Load()[-2].PhotoPreviews.Count -eq 2 -and $w.FindName('PendingPhotos').Children.Count -eq 0) 'previews commit with the message and leave the draft'
    $null=Say '雾景太平了，我还是喜欢夕阳'
    $entries=@([WhaleChat.PreferenceMemory]::Entries($store.Load()))
    Check ($entries.Count -eq 1 -and $entries[0].PreferenceValue -eq '夕阳' -and @(Branches)[0].Name -eq '雾景摄影') 'user taste and character branch have separate owners'
    Check ((Say '那你自己呢？').Contains('偏爱雾景')) 'elliptical question returns her own choice'
    Check ((Say '那帮我选一张吧').Contains('挑夕阳')) 'recommendation follows the user'
    $w.Close()
    $history=$store.Load()
    foreach($m in $history){$m.When=$m.When.AddDays(-9)}
    $store.Save($history); OpenChat
    Check ($store.Load()[0].PhotoPreviews.Count -eq 2) 'previews persist without the original image'
    Check ((Say '我又拍了一张雾景照片').Contains('上回你说雾景太平')) 'day-nine share recalls the sourced disagreement'
    $null=Say '这次拍的雾景里山脊更清楚了'
    $b=@(Branches)[0]
    Check ($b.Stage -eq '生长中' -and $b.Sources.Count -eq 2 -and $b.Sources[1].PhotoReason.Contains('山脊')) 'new observation grows the branch and refines its reason'
    Click $w NearToggle; $near=$w.OwnedWindows[0]
    $treeItem=@($near.FindName('Tree').Items[0].Items | Where-Object Tag -eq '雾景摄影')[0]
    $evidence=($treeItem.Items | ForEach-Object Text) -join ' '
    Check ($evidence.Contains('第一张是夕阳') -and $evidence.Contains('山脊更清楚') -and $evidence.Contains('她：')) 'tree exposes origin, new evidence and character words'
    Check ($near.FindName('Mood').Text -match '^(10|[1-9])/10$') 'mood remains a single 1-10 measure'
    Click $w ChatNav
    $null=Say '这事先别聊了'; $w.Close(); OpenChat
    $quiet=Say '这张雾景照片给你看看'
    Check ($quiet -eq '收到这张照片了。' -and @(Branches)[0].Sources.Count -eq 2) 'pause persists and prevents prompting or reinforcement'
    $null=Say '我们继续聊雾景照片吧'
    Check ((Say '那你自己呢？').Contains('山脊')) 'explicit resumption recalls the refined reason'
    if ($Live) {
        $main=[WhaleChat.ChatStore]::new((Join-Path $env:LOCALAPPDATA 'WhaleChat\conversation.json'))
        $settings=[WhaleChat.ModelSettings]::Load($main.ModelSettingsPath)
        if (!$settings.Enabled -or !$settings.HasKey -or $settings.BaseUrl -ne [WhaleChat.ModelSettings]::OfficialBase) {throw 'Official DeepSeek configuration unavailable.'}
        $chat.GetType().GetField('settings','NonPublic,Instance').SetValue($chat,$settings)
        $visible=Say '摄影展的留言卡有两栏，分别写你和我偏爱的题材。帮我各写一句，注明是谁。'
        Write-Host "DEEPSEEK VISIBLE REPLY: $visible"
        Check ($visible.Contains('雾') -and $visible.Contains('夕阳')) 'live reply includes both subjects; inspect attribution in the report'
        $chat.GetType().GetField('settings','NonPublic,Instance').SetValue($chat,[WhaleChat.ModelSettings]::new())
    }
    Click $w ConsoleOpen; Click $w NearToggle; $near=$w.OwnedWindows[0]
    $near.FindName('BranchPick').SelectedItem='雾景摄影'
    Click $near ForgetBranch; Click $near ForgetBranch
    Check (@(Branches).Count -eq 0 -and !($store.Load() | Where-Object PhotoReason)) 'forget removes branch and its stored reasons'
    $near.FindName('Interests').Text='落日、晚霞与暖色'; Click $near SaveCard; Click $w ChatNav
    Check ((Say '我拍了雾景和夕阳两组照片，你想先看哪组？').Contains('先看夕阳')) 'another persona card leads to a different initial choice'
} finally {
    if ($w -and $w.IsVisible) {$w.Close()}
    foreach($f in [IO.Directory]::GetFiles($folder)) {[IO.File]::Delete($f)}
    if (![IO.Directory]::GetFileSystemEntries($folder).Length) {[IO.Directory]::Delete($folder)}
}
