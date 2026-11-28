# Windows PowerShell 5.1, STA. Exercise the normal WPF send/save/reopen path with synthetic data.
param([switch]$FixtureKeys)
$ErrorActionPreference='Stop'
$testBinary = if ($FixtureKeys) { 'build\WhaleChat.Fixture.dll' } else { 'build/WhaleChat.PowerShell.dll' }
if ($FixtureKeys) { Write-Host 'Testing with synthetic, process-local tokens. User-profile DPAPI is tested separately.' }
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$null=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot -Parent) $testBinary))
$dir=Join-Path ([IO.Path]::GetTempPath()) ('WhaleChat-wishes-'+[guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($dir)
$file=Join-Path $dir 'conversation.json'
$store=[WhaleChat.ChatStore]::new($file)
function OpenChat($provider=$null) {
    $script:chat=if ($provider){[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$provider)}else{[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new())}
    $script:w=$chat.View
    $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false;$w.Show()
}
function Click($window,$name){$window.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
function Say($text){
    $w.FindName('Draft').Text=$text;Click $w Send
    $deadline=[datetime]::UtcNow.AddSeconds(12)
    while($w.FindName('CancelRequest').IsVisible){
        if([datetime]::UtcNow -gt $deadline){throw 'Timed out waiting for the desktop reply.'}
        $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
        Start-Sleep -Milliseconds 10
    }
    return $store.Load()[-1].Text
}
function Wishes($topic){$store.Load()|Where-Object {$_.WishTopic -eq $topic -and $_.WishState}}
function Check($ok,$label){if(!$ok){throw "FAIL: $label"};Write-Host "PASS: $label"}
function Age($days){
    $w.Close()
    $rows=$store.Load()
    foreach($m in $rows){$m.When=$m.When.AddDays(-$days);if($m.WishAsked){$m.WishAsked=$m.WishAsked.AddDays(-$days)}}
    $store.Save($rows);OpenChat
}
function RolePage {
    Click $w ConsoleOpen; Click $w NearToggle
    $editor=$chat.GetType().GetField('near',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($chat)
    $editor.GetType().GetProperty('View',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($editor,$null)
}
function Quiet([bool]$enable) {
    Click $w ConsoleOpen; Click $w BehaviorToggle
    $w.FindName('QuietBox').IsChecked=$enable; Click $w QuietBox; Click $w ChatNav
}
function ManageWish($title,$action) {
    Click $w ConsoleOpen;Click $w BehaviorToggle
    $items=$w.FindName('WishControls').Children
    $label=@($items | Where-Object {$_ -is [Windows.Controls.TextBlock] -and $_.Text.StartsWith($title)})[0]
    if(!$label){throw "Missing wish $title"}
    $buttons=$items[$items.IndexOf($label)+1]
    if($buttons -is [Windows.Controls.TextBlock]){$buttons=$items[$items.IndexOf($buttons)+1]}
    $button=@($buttons.Children|Where-Object Content -eq $action)[0]
    if(!$button){throw "Missing action $action for $title"}
    $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
    Click $w ChatNav
}
function StatusText{
    $n=RolePage
    $s=($n.FindName('WishRecords').Children | ForEach-Object Text) -join ' '
    Click $w ChatNav;return $s
}
try{
    OpenChat
    $null=Say '我朋友明天要去拍雾里的山';$null=Say '我明天可能去拍雾里的山';$null=Say '如果我明天去拍雾里的山呢'
    $null=Say '我明天去拍篮球'
    Check (@(Wishes '摄影').Count -eq 0) 'reported, uncertain, hypothetical and non-photography plans do not create wishes'
    $source='我明天打算去拍雾里的山'
    $reply=Say $source
    Check ($reply.Contains('我想看看') -and (Wishes '摄影').WishState -eq 'open') 'a grounded photo plan creates one public character wish'
    $null=Say '今天想聊聊摄影'
    Check ((Wishes '摄影').WishState -eq 'open') 'no same-day nudge'
    $null=Say '我们一起聊聊爵士乐吧'
    Check ((Wishes '音乐').WishState -eq 'open' -and (Wishes '音乐').Branch -eq '爵士乐') 'shared interest and her expressed curiosity create a separate music wish'
    $view=StatusText
    Check ($view.Contains($source) -and $view.Contains('爵士乐') -and $view.Contains('等合适的话题')) 'configuration displays original evidence for both wishes'
    Age 1
    # Drive the production timer handler on the isolated desktop with an eligible experience.
    $original=$store.Load()
    $flags=[Reflection.BindingFlags]'Instance,NonPublic'
    $tick=$chat.GetType().GetMethod('CheckFollowUp',$flags)
    function TickIdle([bool]$foreground=$true,[int]$minutes=4) { $tick.Invoke($chat,@([datetime]::UtcNow.AddMinutes($minutes),$foreground)) }
    $null=$w.Activate()
    $draft=$w.FindName('Draft')
    $draft.Text='正在写'; TickIdle
    Check ($store.Load().Count -eq $original.Count) 'an idle timer tick preserves an unfinished draft'
    $draft.Clear()
    $ime=[Windows.Input.TextComposition]::new([Windows.Input.InputManager]::Current,$draft,'我')
    $evt=[Windows.Input.TextCompositionEventArgs]::new([Windows.Input.Keyboard]::PrimaryDevice,$ime)
    $evt.RoutedEvent=[Windows.Input.TextCompositionManager]::PreviewTextInputStartEvent
    $draft.RaiseEvent($evt); TickIdle
    Check ($store.Load().Count -eq $original.Count) 'uncommitted IME composition suppresses an eligible share'
    $evt.RoutedEvent=[Windows.Input.TextCompositionManager]::PreviewTextInputEvent
    $draft.RaiseEvent($evt); $draft.Clear()
    Click $w ApiToggle; TickIdle
    Check ($store.Load().Count -eq $original.Count) 'settings never receive an idle share'
    Click $w ChatNav
    Click $w CharacterName; $detail=$w.OwnedWindows[0]; $null=$detail.Activate(); TickIdle $false
    Check ($store.Load().Count -eq $original.Count) 'a background chat yields to the character window'
    $detail.Close(); $null=$w.Activate()
    TickIdle $true 0
    Check ($store.Load().Count -eq $original.Count) 'returning to chat restarts the quiet interval'
    $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
    TickIdle
    $delivered=$store.Load()
    Check ($delivered.Count -eq $original.Count+1 -and $delivered[-1].Proactive -and $delivered[-1].WishFocus -eq '音乐') 'the foreground chat shares its sourced wish after the quiet interval'
    $w.Close()
    # Reset the test clock fixture explicitly; production rejects stale snapshots.
    $stream=[IO.File]::Create($file)
    try { [Runtime.Serialization.Json.DataContractJsonSerializer]::new($original.GetType()).WriteObject($stream,$original) } finally { $stream.Dispose() }
    OpenChat
    $copy=$store.Load()
    $domain=([WhaleChat.Message].Assembly.GetType('WhaleChat.CompanionWishes'))
    $share=$domain.GetMethod('Share',[Reflection.BindingFlags]'Static,NonPublic')
    function TryShare($messages) {
        $arguments=[object[]]::new(2)
        $arguments[0]=$messages
        $arguments[1]=[datetime]::UtcNow
        return $share.Invoke($null,$arguments)
    }
    $quietRow=[WhaleChat.Message]::new($true,'安静模式')
    $quietRow.QuietMode=$true
    $copy.Add($quietRow)
    Check (!(TryShare $copy)) 'quiet suppresses sharing of a real experience'
    $null=$copy.Remove($quietRow)
    $music=$copy | Where-Object WishTopic -eq '音乐' | Select-Object -Last 1
    $music.WishState='paused'
    Check (!(TryShare $copy)) 'paused experience and unrelated future photo plan stay silent'
    $music.WishState='open'
    Check ((TryShare $copy) -and $copy[$copy.Count-1].Proactive -and $copy[$copy.Count-1].WishFocus -eq '音乐') 'idle share selects the grounded experience'
    Check (!(TryShare $copy)) 'a delivered experience is not shared twice'
    $null=Say '帮我算一下三加四'
    Click $w ConsoleOpen;Click $w BehaviorToggle;Click $w ChatNav
    Check ((Wishes '摄影').WishState -eq 'open' -and (Wishes '音乐').WishState -eq 'open') 'unrelated chat and ambiguous pause change neither wish'
    Quiet $true;$null=Say '今天想聊聊摄影'
    Check (!(Wishes '摄影').WishAsked) 'global quiet prevents a cross-day question'
    Quiet $false
    $reply=Say '今天想聊聊摄影'
    Check ((Wishes '摄影').WishState -eq 'asked' -and $reply.Contains('上次') -and (Wishes '摄影').WishAsked) 'topic invitation after restart triggers one grounded follow-up'
    $null=Say '先放放'
    Check ((Wishes '摄影').WishState -eq 'paused' -and (Wishes '音乐').WishState -eq 'open') 'nearby shorthand pauses only the discussed wish'
    $null=Say '今天想聊聊音乐'
    Check (!(Wishes '音乐').WishAsked) 'at most one wish is raised per local calendar day'
    Age 1
    $null=Say '今天想聊聊摄影'
    Check ((Wishes '摄影').WishState -eq 'paused') 'paused wish survives restart and a topical cue'
    $reply=Say '今天想聊聊音乐'
    Check ((Wishes '音乐').WishState -eq 'asked' -and $reply.Contains('节奏')) 'music wish recalls its own origin rather than inventing a recording plan'
    $null=Say '今天想聊聊音乐'
    Check (!$store.Load()[-1].Text.Contains('上次聊到音乐时')) 'already-raised wish is not asked again'
    ManageWish '想再一起听听节奏的变化' '结束';ManageWish '想看看你最后选中的那一张' '恢复'
    Check ((Wishes '摄影').WishState -eq 'open' -and (Wishes '音乐').WishState -eq 'done') 'explicit resume and close stay topic-specific'
    $lock=[IO.File]::Open($file,'Open','Read','Read')
    try {$null=Say '我拍完了';Check ((Wishes '摄影').WishState -eq 'open') 'failed save leaves the committed wish unchanged'}
    finally {$lock.Dispose()}
    Click $w Send
    Check ((Wishes '摄影').WishState -eq 'done' -and @(Wishes '摄影').Count -eq 1) 'retry commits the result exactly once'
    $reply=Say '今天想聊聊摄影'
    Check (!$reply.Contains('上次你说想去拍照')) 'closed plan is not re-raised'
    $null=Say '我后天准备去拍山雾';Age 1;$null=Say '今天想聊聊摄影'
    $latest=@(Wishes '摄影')[-1]
    Check ($latest.WishState -eq 'open' -and !$latest.WishAsked) 'day-after-tomorrow plan is not raised early'
    Age 8
    $reply=Say '今天想聊聊摄影'
    Check ((StatusText).Contains('已到期') -and !$reply.Contains('上次你说想去拍照')) 'expired wishes remain inspectable and silent'
    $null=Say '我们一起聊聊爵士乐吧'
    $role=RolePage;$pick=$role.FindName('BranchPick');$pick.SelectedItem='爵士乐'
    Click $role ForgetBranch
    Check (@(Wishes '音乐').Count -gt 0) 'branch removal waits for a second click'
    $locked=[IO.File]::Open($file,'Open','Read','Read')
    try {Click $role ForgetBranch;Check (@(Wishes '音乐').Count -gt 0 -and $w.FindName('RoleResult').Text.Contains('未保存')) 'failed removal preserves the wish and branch'}
    finally {$locked.Dispose()}
    Click $role ForgetBranch;Click $role ForgetBranch;Click $w ChatNav
    $w.Close();OpenChat
    Check (!($store.Load()|Where-Object Branch -eq '爵士乐')) 'retried removal survives restart'
    Check (@(Wishes '音乐').Count -eq 0) 'forgetting a shared branch also removes wishes derived from it'
    $null=Say '明天我想去拍照';Age 1
    $appointment=Say '1分钟后问我简历改得怎么样了'
    if($store.Load()[-2].FollowUpDue.ToLocalTime().Date -eq [datetime]::Today){
        $null=Say '今天想聊聊摄影'
        Check (!(@(Wishes '摄影')[-1].WishAsked)) 'explicit appointment for today takes precedence'
    }
    ManageWish '想看看你最后选中的那一张' '暂停';$w.Close()
    Add-Type -ReferencedAssemblies ([Net.Http.HttpClient].Assembly.Location) -TypeDefinition @'
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
public sealed class WishProbe : HttpMessageHandler {
    public string Body;
    public int Calls;
    public string Output="{\"choices\":[{\"message\":{\"content\":\"fixture reply\"}}]}";
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token) {
        Calls++;Body=await r.Content.ReadAsStringAsync().ConfigureAwait(false);
        return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(Output)};
    }
}
'@
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new([Windows.Threading.Dispatcher]::CurrentDispatcher))
    $probe=[WishProbe]::new();$http=[Net.Http.HttpClient]::new($probe)
    OpenChat ([WhaleChat.ChatApi]::new($http))
    $settings=([WhaleChat.ModelSettings]::new()).Change('https://fixture.invalid','fixture','local-fixture-only',$true)
    $chat.GetType().GetField('settings','Instance,NonPublic').SetValue($chat,$settings)
    $null=Say '摄影里的快门速度是什么？'
    $system=(($probe.Body|ConvertFrom-Json).messages|Where-Object role -eq 'system').content
    Check ($system.Contains('摄影心愿：已暂停') -and $system.Contains('不额外追问')) 'paused wish boundary reaches the production chat payload'
    $null=Say '怎样挑一本小说？'
    $system=(($probe.Body|ConvertFrom-Json).messages|Where-Object role -eq 'system').content
    Check (!$system.Contains('摄影心愿：')) 'unrelated question receives no wish context'
    function ModelSays($line,$reply){
        $probe.Output=@{choices=@(@{message=@{content=$reply}})}|ConvertTo-Json -Depth 5 -Compress
        Say $line
    }
    $quote='我想挑一个下雨的下午，把窗边那块地方收拾出来，泡一壶茉莉花茶，什么都不干，就听雨'
    $q='说说你自己想做的一件小事吧。'
    $null=ModelSays $q ($quote+'。嗯，很小的一件事，但想想就挺满足的。')
    $row=@($store.Load()|Where-Object WishQuote -eq $quote)
    Check ($row.Count -eq 1 -and $row[0].WishState -eq 'open' -and $row[0].Text -eq $q) 'public first-person intention is captured with its original turn'
    Check (!(($store.Load()|Where-Object WishQuote -eq $quote).FollowUpDue)) 'personal wish has no appointment'
    $null=ModelSays '再说一次刚才那件小事吧。' ($quote+'。')
    $second='我想写一首关于海边的歌'
    $locked=[IO.File]::Open($file,'Open','Read','Read')
    try {$null=ModelSays '闲下来时还有什么打算？' ($second+'。');Check (!($store.Load()|Where-Object WishQuote -eq $second)) 'failed turn leaves no orphan wish'}
    finally {$locked.Dispose()}
    $calls=$probe.Calls;Click $w Send
    Check ($probe.Calls -eq $calls -and @($store.Load()|Where-Object WishQuote).Count -eq 2) 'retry commits a second distinct wish without duplicate calls or wishes'
    $null=ModelSays '随便聊聊。' '你可以试着画一幅海边速写。'
    $null=ModelSays '帮我复述这句。' '我想收拾一下书桌。'
    $null=ModelSays '你会怎么建议？' '我想建议你画一幅画。'
    Check (@($store.Load()|Where-Object WishQuote).Count -eq 2) 'user advice and quoted roleplay produce no wishes'
    Click $w ConsoleOpen;Click $w BehaviorToggle
    $labels=($w.FindName('WishControls').Children|Where-Object {$_ -is [Windows.Controls.TextBlock]}|ForEach-Object Text) -join ' '
    Check ($labels.Contains($quote) -and $labels.Contains($second)) 'console shows both personal wishes independently'
    Click $w ChatNav;ManageWish $quote '暂停'
    $w.Close();OpenChat ([WhaleChat.ChatApi]::new($http));$chat.GetType().GetField('settings','Instance,NonPublic').SetValue($chat,$settings)
    $null=ModelSays '聊聊你自己想做的事吧。' '今天想轻松一点。'
    $system=(($probe.Body|ConvertFrom-Json).messages|Where-Object role -eq 'system').content
    Check ($system.Contains($second) -and !$system.Contains($quote)) 'reopened chat sends only the active wish in its wish context'
    ManageWish $quote '恢复';ManageWish $second '结束'
    $rows=[Collections.Generic.List[WhaleChat.Message]]::new()
    $source=($store.Load()|Where-Object WishQuote -eq $quote)
    $rows.Add($source);$rows.Add([WhaleChat.Message]::new($false,$quote+'。'))
    Check (!(TryShare $rows)) 'personal wish waits at least until the next local date'
    $source.When=$source.When.AddDays(-1)
    Check ((TryShare $rows) -and $rows[-1].Text.Contains($quote) -and !(TryShare $rows)) 'cross-day share quotes her wish once'
    $w.Close();OpenChat
    Check ((($store.Load()|Where-Object WishQuote -eq $quote).WishState -eq 'open') -and (($store.Load()|Where-Object WishQuote -eq $second).WishState -eq 'done')) 'resume and finish survive another restart'
    $w.Close();OpenChat ([WhaleChat.ChatApi]::new($http));$chat.GetType().GetField('settings','Instance,NonPublic').SetValue($chat,$settings)
    $book='想去逛一趟旧书店，翻翻有没有画册或者摄影集，不一定买，就是站在那闻闻旧纸的味道'
    $null=ModelSays '我要写一段逛书店的对白。' ($book+'。')
    Check (!($store.Load()|Where-Object WishQuote -eq $book)) 'subjectless statement needs a question addressed to her'
    $null=ModelSays '周末你自己想做什么？挑一件具体的小事就好。' ($book+'。嗯，具体又不用费什么力。')
    Check (@($store.Load()|Where-Object WishQuote -eq $book).Count -eq 1) 'subjectless answer to her own wish question keeps the bookstore quote'
    $follow='还是想去旧书店翻画册那件事，站在旧纸味儿里慢慢看'
    $null=ModelSays '刚才聊到旧书店了。你自己想做哪件事？' ($follow+'。嗯，被你这么一问，好像更想去了。')
    Check (!($store.Load()|Where-Object WishQuote -eq $follow)) 'reference to the same bookstore wish does not create a second entry'
    $http.Dispose()
}finally{
    if($w -and $w.IsVisible){$w.Close()}
    foreach($f in [IO.Directory]::GetFiles($dir)){[IO.File]::Delete($f)}
    if(![IO.Directory]::GetFileSystemEntries($dir).Length){[IO.Directory]::Delete($dir,$false)}
}
