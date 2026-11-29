# Run in Windows PowerShell 5.1 with -STA after Build.cmd.
param([string]$DataRoot = [IO.Path]::GetTempPath())
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Xaml
$exe = Join-Path (Split-Path $PSScriptRoot -Parent) 'build/WhaleChat.PowerShell.dll'
$null = [Reflection.Assembly]::LoadFrom($exe)
$folder = Join-Path $DataRoot ([guid]::NewGuid().ToString('N'))
$file = Join-Path $folder 'conversation.json'
$store = New-Object WhaleChat.ChatStore $file
$demo = New-Object WhaleChat.LocalDemo

function Open-TestWindow {
    $controller = New-Object WhaleChat.ChatWindow $store,$demo
    $script:testController = $controller
    $view = $controller.View
    $view.ShowActivated = $false
    $view.WindowStartupLocation = 'Manual'
    $view.Left = -15000
    $view.Top = -15000
    $view.ShowInTaskbar = $false
    $view.Show()
    $view.UpdateLayout()
    return $view
}
function Check($ok, $name) {
    if (!$ok) { throw "FAILED: $name" }
    Write-Host "PASS: $name"
}
function Click($name) {
    $view.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
}
function Key($box, $value) {
    $source = [Windows.PresentationSource]::FromVisual($box)
    $event = [Windows.Input.KeyEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,$source,0,$value)
    $event.RoutedEvent = [Windows.Input.Keyboard]::PreviewKeyDownEvent
    $box.RaiseEvent($event)
}

$view = Open-TestWindow
try {
    $box = $view.FindName('Draft')
    Check ($view.IsLoaded -and !$view.FindName('Send').IsEnabled) 'real WPF window with empty-send disabled'
    foreach ($width in 790,440) {
        $view.Width=$width
        $view.UpdateLayout()
        $dock=[Windows.Controls.DockPanel]::GetDock($view.FindName('NavRail'))
        Check (($width -eq 790 -and $dock -eq 'Left') -or ($width -eq 440 -and $dock -eq 'Top')) "navigation fits width $width"
        foreach ($name in 'ChatNav','ConsoleOpen') {
            $b=$view.FindName($name)
            $point=$b.TranslatePoint([Windows.Point]::new(0,0),$view.Content)
            Check ($point.X -ge 0 -and $point.X+$b.ActualWidth -le $view.Content.ActualWidth+1 -and $b.IsVisible) "$name fits at $width"
        }
        $box.Text='还没写完'
        Click 'ConsoleOpen'; Check ($view.FindName('MemoryPanel').IsVisible -and !$box.IsVisible) 'memory owns the page'
        Click 'ApiToggle'; $device=$view.FindName('QwenStatus').Parent
        while($device -and $device -isnot [Windows.Controls.Expander]){$device=[Windows.LogicalTreeHelper]::GetParent($device)}
        if($device){$device.IsExpanded=$true};$view.UpdateLayout()
        Check ($view.FindName('QwenStatus').IsVisible -and $view.FindName('QwenStatus').Text) 'expanded device settings show current Qwen state on first entry'
        Click 'ChatNav'; Check ($box.IsVisible -and $box.Text -eq '还没写完' -and $store.Load().Count -eq 0) 'returning to chat restores unsent draft'
    }
    $view.Width=790
    Click 'Hello'
    Check ($box.Text.Length -gt 0) 'starter fills draft'
    $box.Text = "今天有点累`r`n刚到家"
    Click 'Send'
    $saved = $store.Load()
    Check ($saved.Count -eq 2 -and $saved[0].Mine -and !$saved[1].Mine -and $saved[0].Text.Contains("`n")) 'ordered pair, Chinese and newline persisted'
    Check ($box.Text.Length -eq 0 -and $saved[1].Text.Contains('安静')) 'local reply delivered'
    $box.Text = '晚安'
    $composition = [Windows.Input.TextComposition]::new([Windows.Input.InputManager]::Current,$box,'晚')
    $compositionEvent = [Windows.Input.TextCompositionEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,$composition)
    $compositionEvent.RoutedEvent = [Windows.Input.TextCompositionManager]::PreviewTextInputStartEvent
    $box.RaiseEvent($compositionEvent)
    Key $box 'Return'
    Check ($store.Load().Count -eq 2) 'Enter does not submit during IME composition'
    $compositionEvent.RoutedEvent = [Windows.Input.TextCompositionManager]::PreviewTextInputEvent
    $box.RaiseEvent($compositionEvent)
    $box.Text = '晚安'
    Key $box 'Return'
    Check ($store.Load().Count -eq 4) 'Enter submits after composition'
    $box.Text = '   '
    Key $box 'Return'
    Check ($store.Load().Count -eq 4) 'blank input ignored'
    Click 'SearchToggle'
    $view.FindName('Query').Text = '晚安'
    Check ($view.FindName('Hits').Text -eq '2 条') 'search finds both sides'
    $view.FindName('Query').Text = 'nonexistent-xyz'
    Check ($view.FindName('Hits').Text -eq '0 条') 'empty search result'
    Click 'CloseSearch'
    $view.Close()
    $view = Open-TestWindow
    Check ($view.FindName('Rows').Children.Count -eq 5) 'reopened transcript includes all four messages'
    $hold = [IO.File]::Open($file,'Open','Read','Read')
    try {
        $view.FindName('Draft').Text = '留在草稿'
        Click 'Send'
        Check ($view.FindName('Draft').Text -eq '留在草稿' -and $view.FindName('Notice').IsVisible -and $store.Load().Count -eq 4) 'failed save preserves draft and transcript'
    } finally { $hold.Dispose() }
    Click 'Send'
    Check ($store.Load().Count -eq 6) 'retry commits exactly one pair'
    $view.Close()
    [IO.File]::WriteAllText($file,'broken')
    $view = Open-TestWindow
    $view.FindName('Draft').Text = '暂存'
    Key $view.FindName('Draft') 'Return'
    Check ([IO.File]::ReadAllText($file) -eq 'broken' -and !$view.FindName('Send').IsEnabled -and $view.FindName('Retry').IsVisible) 'corrupt history remains intact'
    # Explicit fixture restoration, not an application write over a corrupt archive.
    $stream=[IO.File]::Create($file)
    try { [Runtime.Serialization.Json.DataContractJsonSerializer]::new($saved.GetType()).WriteObject($stream,$saved) } finally { $stream.Dispose() }
    Click 'Retry'
    Check ($view.FindName('Send').IsEnabled -and $view.FindName('Draft').Text -eq '暂存') 'reload restores sending and preserves draft'
    function Say([string]$text) {
        $view.FindName('Draft').Text = $text
        Click 'Send'
        return $store.Load()[-1].Text
    }
    $null = Say '以后叫我小姜'
    Check ((Say '你好').Contains('小姜')) 'normal greeting recalls saved name'
    function PickFact($key) {
        $picker=$view.FindName('RecordPicker')
        $item=@($picker.Items | Where-Object { $_.ToString().Contains($key) })
        if($item.Count -ne 1){throw "Missing or ambiguous memory $key"}
        $picker.SelectedItem=$item[0]
    }
    function ForgetFact($key) {
        Click 'ConsoleOpen'
        PickFact $key
        Click 'RecordForget'
        Click 'RecordForget'
        Click 'ChatNav'
    }
    $null = Say '我平时喜欢喝拿铁。'
    Click 'ConsoleOpen'
    PickFact '拿铁'
    $view.FindName('RecordValue').Text='乌龙'
    $hold = [IO.File]::Open($file,'Open','Read','Read')
    try {
        Click 'RecordSave'
        Check (([WhaleChat.PreferenceMemory]::Entries($store.Load()) | Where-Object PreferenceValue -eq '拿铁') -and $view.FindName('RecordResult').Text.Contains('未保存')) 'failed correction leaves prior memory active'
    } finally { $hold.Dispose() }
    Click 'RecordSave'
    $view.FindName('NewName').Text=''
    $view.FindName('NewValue').Text=''
    Click 'NewRecord'
    Check (@([WhaleChat.PreferenceMemory]::Entries($store.Load())).Count -eq 2) 'malformed update creates no memory'
    Click 'ChatNav'
    $null = Say '我的饮品是汽水'
    $view.Close()
    $view = Open-TestWindow
    $null = Say '回想：饮品'
    Click 'ConsoleOpen'
    PickFact '乌龙'
    Check ($view.FindName('RecordSource').Text.Contains('我平时喜欢喝拿铁') -and $view.FindName('RecordValue').Text -eq '乌龙') 'reopened window recalls corrected value and original source'
    Check ($view.FindName('MemoryPanel').IsVisible -and $view.FindName('RecordPicker').Items.Count -ge 2) 'notebook displays entries with sources'
    Click 'ChatNav'
    Click 'SearchToggle'
    Check (!$view.FindName('MemoryPanel').IsVisible -and $view.FindName('SearchPanel').IsVisible) 'history search available on chat'
    Click 'CloseSearch'
    ForgetFact '乌龙'
    $view.Close()
    $view = Open-TestWindow
    Check ((Say '回想：饮品').Contains('还没有记下') -and (Say '你好').Contains('小姜')) 'forget survives reopening and preserves independent name'
    function Facts { @([WhaleChat.PreferenceMemory]::Entries($store.Load())) }
    function Item($value) { Facts | Where-Object PreferenceValue -eq $value }
    $null = Say '我平时喜欢喝无糖乌龙。'
    Check ((Item '无糖乌龙').Mentions -eq 1 -and !$view.FindName('Suggestion')) 'explicit preference auto-saved without popup'
    $view.Close(); $view=Open-TestWindow
    $null = Say '我喜欢喝无糖乌龙'
    Check ((Item '无糖乌龙').Mentions -eq 2) 'independent restatement after restart raises weight'
    $null = Say '我喜欢喝酸梅汤'
    Check ((Item '无糖乌龙') -and (Item '酸梅汤')) 'several likes coexist in one category'
    $first = [WhaleChat.PreferenceRecall]::Find('想喝点什么',$store.Load())[0]
    Check ($first.PreferenceValue -eq '无糖乌龙') 'mentions break ties in relevant recall'
    foreach ($ignored in @('她喜欢喝可可','我喜欢喝绿茶吗？','我喜欢喝茶但晚上不喝','今天不想喝无糖乌龙','桌上有无糖乌龙')) {
        $null = Say $ignored
        Check (!$store.Load()[-2].PreferenceKey -and (Item '无糖乌龙').Mentions -eq 2) "filtered: $ignored"
    }
    $hold = [IO.File]::Open($file,'Open','Read','Read')
    try { $view.FindName('Draft').Text='我现在不喜欢喝无糖乌龙了'; Click 'Send'; Check (!(Item '无糖乌龙').Disliked) 'failed write preserves old stance' }
    finally { $hold.Dispose() }
    Click 'Send'; $view.Close(); $view=Open-TestWindow
    Check ((Item '无糖乌龙').Disliked -and (Item '无糖乌龙').Mentions -eq 1 -and (Item '酸梅汤')) 'retry and restart preserve one reversal and other likes'
    Check ((Say '回想：无糖乌龙').Contains('不喜欢无糖乌龙')) 'lookup conveys negative stance'
    $null=Say '我又喜欢喝无糖乌龙了'
    Check (!(Item '无糖乌龙').Disliked -and (Item '无糖乌龙').Mentions -eq 1) 'later positive statement reverses dislike'
    $null=Say '我喝无糖乌龙喝腻了'
    Check ((Item '无糖乌龙').Disliked) 'item-specific aversion updates known drink'
    $null=Say '我以前喜欢喝酸梅汤，现在不喜欢了'
    Check ((Item '酸梅汤').Disliked) 'explicit past-versus-present updates current stance'
    $null=Say '我经常听爵士乐'
    Check (!(Item '爵士乐')) 'single habit is tentative'
    $null=Say '我经常听爵士乐'
    Check ((Item '爵士乐').Mentions -eq 2) 'repeated independent habit crosses threshold'
    $null=Say '我不喜欢它了'
    Check ((Item '爵士乐').Disliked) 'adjacent reversal resolves the previous explicit item'
    ForgetFact '无糖乌龙'
    Check (!(Item '无糖乌龙') -and (Item '酸梅汤')) 'item forget preserves siblings'
    $null=Say '我想喝热可可'; $null=Say '我想喝热可可'
    Check ((Item '热可可').Mentions -eq 2) 'two independent choices can become a preference'
    $null=Say '她说她喜欢喝热可可'; $null=Say '我爱人喜欢喝咖啡'
    Check ((Item '热可可').Mentions -eq 2 -and !$store.Load()[-2].PreferenceKey) 'reported speech and spouse do not add personal evidence'
    $history = $store.Load()
    Check (@($history | Where-Object { $_.Text -eq '我平时喜欢喝拿铁。' }).Count -eq 1) 'original transcript remains searchable'
    $parameters = New-Object System.CodeDom.Compiler.CompilerParameters
    $parameters.GenerateInMemory = $true
    [void]$parameters.ReferencedAssemblies.Add($exe)
    $probeSource = @'
using System.Collections.Generic;
public class CountContext : WhaleChat.IReplyProvider {
    public string Reply(string text, IList<WhaleChat.Message> history) {
        return history.Count.ToString();
    }
}
'@
    $compiler = New-Object Microsoft.CSharp.CSharpCodeProvider
    try { $compiled = $compiler.CompileAssemblyFromSource($parameters, $probeSource) }
    finally { $compiler.Dispose() }
    if ($compiled.Errors.HasErrors) { throw $compiled.Errors[0].ErrorText }
    $probe = $compiled.CompiledAssembly.CreateInstance('CountContext')
    $question = New-Object WhaleChat.Message($true,'今天怎么样')
    $week=[System.Collections.Generic.List[WhaleChat.Message]]::new()
    foreach ($i in 1..8) { $week.Add([WhaleChat.Message]::new($true,"u$i")); $week.Add([WhaleChat.Message]::new($false,"a$i")) }
    $question.When=[datetime]::UtcNow
    Check ([WhaleChat.PreferenceMemory]::Respond($question,$week,$probe) -eq '16') 'ordinary reply provider includes the seven-day window beyond five rounds'
    $export = Join-Path $folder 'recent.json'
    try {
        $store.ExportRecent($export,$history)
        $json = [IO.File]::ReadAllText($export) | ConvertFrom-Json
        Check ($json.ok -eq $true -and $json.rounds -eq 5 -and $json.messages.Count -eq 10) 'exports bounded upstream success envelope'
        $visibleHistory=@($history | Where-Object { !$_.ConsoleEvent })
        for ($i=0; $i -lt 10; $i++) {
            $expected = $visibleHistory[$visibleHistory.Count-10+$i]
            $role = if ($expected.Mine) {'user'} else {'assistant'}
            $timestamp = ([datetimeoffset]$expected.When.ToUniversalTime()).ToUnixTimeMilliseconds()
            if ($json.messages[$i].role -ne $role -or $json.messages[$i].content -cne $expected.Text -or $json.messages[$i].ts -ne $timestamp) { throw 'export message mismatch' }
        }
        Check ($true) 'timestamp in Unix milliseconds, roles, text and chronology match history'
        Check ([WhaleChat.RecentChat]::From($history,0).Messages.Count -eq 0) 'zero-round context is empty'
        $blocked = $false
        try { $store.ExportRecent($file,$history) } catch { $blocked=$true }
        Check ($blocked -and $store.Load().Count -eq $history.Count) 'export cannot overwrite active history'
    } finally { if ([IO.File]::Exists($export)) { [IO.File]::Delete($export) } }
    # Keep the same window and actual scroll viewport across page changes.
    $view.Close()
    $history=[Collections.Generic.List[WhaleChat.Message]]::new()
    foreach ($i in 1..65) {
        $history.Add([WhaleChat.Message]::new($true,"阅读定位 第 $i 轮"))
        $history.Add([WhaleChat.Message]::new($false,"第 $i 轮的回复"))
    }
    # Replace the isolated fixture with the long scrolling sample.
    $stream=[IO.File]::Create($file)
    try { [Runtime.Serialization.Json.DataContractJsonSerializer]::new($history.GetType()).WriteObject($stream,$history) } finally { $stream.Dispose() }
    $view=Open-TestWindow
    $view.Width=1060
    function Layout { $view.UpdateLayout(); $view.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle) }
    Layout
    Check (!$view.FindName('GlancePanel').IsVisible -and $view.FindName('RecordIndex').IsVisible) 'wide chat defaults to the three column shell'
    Click 'GlanceToggle'; Layout
    Check ($view.FindName('GlancePanel').IsVisible) 'wide chat can open the live status panel'
    $null=Say '1分钟后问我画稿怎么样了'
    Layout
    Click 'CharacterName'; Layout
    $near=$view.OwnedWindows[0]
    foreach ($pair in @(@('GlanceMood','Mood'),@('GlanceThought','Thought'),@('GlanceWish','Wish'),@('GlanceRelation','Relation'))) {
        $value=$view.FindName($pair[0]).Text
        Check ($value -and $near.FindName($pair[1]).Text -eq $value) "status matches the character window: $($pair[0])"
    }
    Check ($view.FindName('GlanceAppointment').Text.Contains('画稿') -and !$view.FindName('GlanceWish').Text.Contains('画稿')) 'committed appointment stays separate from her wish'
    $near.Close()
    Add-Type -AssemblyName System.Drawing
    $paths=[string[]]@((Join-Path $folder 'red.png'),(Join-Path $folder 'blue.png'))
    try {
        for ($i=0;$i -lt 2;$i++) {
            $bmp=[Drawing.Bitmap]::new(64,64)
            $g=[Drawing.Graphics]::FromImage($bmp)
            try { $color=@([Drawing.Color]::Red,[Drawing.Color]::Blue)[$i]; $g.Clear($color); $bmp.Save($paths[$i],[Drawing.Imaging.ImageFormat]::Png) } finally { $g.Dispose();$bmp.Dispose() }
        }
        $argsForPhotos=[object[]]::new(1);$argsForPhotos[0]=$paths
        $flags=[Reflection.BindingFlags]'Instance,NonPublic'
        $testController.GetType().GetMethod('LoadPhotos',$flags).Invoke($testController,$argsForPhotos)
        $view.FindName('Draft').Text='先留着这两张'
        $vision=$testController.GetType().GetField('draftVision',$flags)
        $original=@($vision.GetValue($testController))
        Check ($original.Count -eq 2 -and $original[0] -ne $original[1]) 'two distinct images loaded in their original order'
        foreach ($width in 1060,440) {
            $view.Width=$width; Layout
            $scroll=$view.FindName('Transcript')
            $scroll.ScrollToVerticalOffset([Math]::Floor($scroll.ScrollableHeight * 0.41)); Layout
            $offset=$scroll.VerticalOffset
            Check ($offset -gt 0 -and $offset -lt $scroll.ScrollableHeight) "reading in the middle at width $width"
            Click 'ConsoleOpen'; Layout
            Click 'ApiToggle'; Layout
            Check (!$view.FindName('GlancePanel').IsVisible) 'settings have the full page'
            Click 'ChatNav'; Layout
            Check ([Math]::Abs($scroll.VerticalOffset-$offset) -lt 2) "keeps the long conversation reading position at $width"
            $current=@($vision.GetValue($testController))
            Check ($view.FindName('PendingPhotos').Children.Count -eq 2 -and $view.FindName('Draft').Text -eq '先留着这两张' -and $current.Count -eq 2 -and $current[0] -ceq $original[0] -and $current[1] -ceq $original[1]) "two photos and text survive page switches at $width"
            Check ($view.FindName('GlancePanel').IsVisible -eq ($width -ge 980)) "glance follows chat width $width"
        }
        Click 'CharacterName'; Layout
        Check ($view.OwnedWindows[0].FindName('StatusTab').IsSelected) 'narrow chat still opens status from the name'
        $view.OwnedWindows[0].Close()
    } finally { foreach ($path in $paths) { if([IO.File]::Exists($path)){[IO.File]::Delete($path)} } }
} finally {
    $view.Close()
    if ([IO.File]::Exists($file)) { [IO.File]::Delete($file) }
    if ([IO.File]::Exists($file+'.pre-generation.bak')) { [IO.File]::Delete($file+'.pre-generation.bak') }
    if ([IO.Directory]::Exists($folder)) { [IO.Directory]::Delete($folder,$false) }
}
