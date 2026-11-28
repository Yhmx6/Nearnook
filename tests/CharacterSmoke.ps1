param([string]$DataRoot = [IO.Path]::GetTempPath())
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$null=[Reflection.Assembly]::LoadFrom((Join-Path (Split-Path $PSScriptRoot -Parent) 'build/WhaleChat.PowerShell.dll'))
$dir=Join-Path $DataRoot ([guid]::NewGuid().ToString('N'))
$file=Join-Path $dir 'conversation.json'
$store=[WhaleChat.ChatStore]::new($file)
function OpenChat {
    $script:controller=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new()); $w=$controller.View
    $w.WindowStartupLocation='Manual'; $w.Left=-15000; $w.Top=-15000; $w.ShowInTaskbar=$false; $w.ShowActivated=$false
    $w.Show(); return $w
}
function Click($window,$name) { $window.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent)) }
function Say($s) { $w.FindName('Draft').Text=$s; Click $w 'Send' }
function Near { Click $w CharacterName; return $w.OwnedWindows[0] }
function Editor {
    Click $w ConsoleOpen; Click $w NearToggle
    $editor=$controller.GetType().GetField('near','Instance,NonPublic').GetValue($controller)
    return $editor.GetType().GetProperty('View',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($editor,$null)
}
function DropBranch($name) {
    $e=Editor; $e.FindName('BranchPick').SelectedItem=$name
    Click $e ForgetBranch; Click $e ForgetBranch; Click $w ChatNav
}
function Check($ok,$msg) { if (!$ok) { throw "FAILED: $msg" }; Write-Host "PASS: $msg" }
function State { return [WhaleChat.CharacterState]::Build($store.Load(),[datetime]::UtcNow) }
$w=OpenChat
try {
    $n=Near
    Check ($n.FindName('Mood').Text -eq '6/10' -and $n.FindName('Mood').Parent.Content -eq $n.FindName('Mood')) 'mood is one numeric indicator only'
    $n.Close(); $n=Editor
    $n.FindName('Identity').Text='远灯守望者'
    $n.FindName('Voice').Text='潮声到了'
    Click $n 'SaveCard'; Click $w ChatNav; $n=Near
    Say '你是谁'; Check ($store.Load()[-1].Text.Contains('远灯守望者')) 'edited identity participates in local replies'
    Say '你有什么口癖'; Check ($store.Load()[-1].Text -eq '潮声到了') 'edited voice reaches local reply'
    Say '我喜欢喝乌龙茶'
    Check ($n.FindName('Facts').Children[0].Text.Contains('乌龙茶') -and (State).Branches.Count -eq 0) 'user preference stays separate from character interests'
    Say '谢谢你陪我'; $warm=$n.FindName('Thought').Text
    Check ($n.FindName('Mood').Text -eq '8/10' -and $warm.Contains('近了一点')) 'committed interaction updates mood and separate inner voice'
    $n.Close(); $n=Near
    Check ($n.FindName('Thought').Text -eq $warm) 'reopening does not fabricate a new thought'
    Say '我明天要面试'; Check ($n.FindName('Wish').Text.Contains('面试')) 'ordinary chat creates a dated intention'
    Say '我面完了'; Check (!$n.FindName('Wish').Text.Contains('惦记')) 'outcome retires intention'
    Say '今天先别分析'; Check (!(State).Impression.Contains('希望我先听')) 'one-day boundary is temporary'
    Say '以后先听我说'; Say '想跟你说件事'
    Check ((State).Impression.Contains('希望我先听') -and $store.Load()[-1].Text.Contains('慢慢讲')) 'lasting feedback changes the next reply'
    Say '以后可以直接给建议'; Check ((State).Impression.Contains('直接给建议')) 'subsequent feedback revises impression'
    Say '你误会我了'; Check ((State).Relationship.Contains('误会')) 'relationship reflects misunderstanding'
    Say '我们和好吧'; Check ((State).Relationship.Contains('谈开')) 'repair changes relationship'
    Say '我拍了晴天和雨夜两组照片，你想先看哪组？'
    Check ($store.Load()[-1].Text.Contains('先看雨夜') -and $store.Load()[-2].Branch -eq '雨夜摄影') 'character makes its own choice from offered options using card interests'
    $n.Close(); DropBranch '雨夜摄影'; $n=Near
    Say '我们一起聊聊摄影吧'; Say '我们一起聊聊摄影吧'
    Check ((State).Branches[0].Name -eq '摄影' -and (State).Branches[0].Stage -eq '新芽') 'same-day exchanges create one bud'
    Say '我们一起聊聊爵士吧'; Check ((State).Branches.Count -eq 2) 'a different shared choice forms another branch'
    $n.Close(); $w.Close()
    $rows=$store.Load(); $shots=@($rows | Where-Object Branch -eq '摄影')
    $shots[0].When=[datetime]::UtcNow.AddDays(-2); $shots[1].When=[datetime]::UtcNow.AddDays(-1); $store.Save($rows)
    $w=OpenChat; $n=Near
    Check ($n.FindName('Identity').Text -eq '远灯守望者' -and (State).Branches.Count -eq 2) 'card and growth persist across restart'
    Say '我们一起聊聊摄影吧'
    $b=((State).Branches | Where-Object Name -eq '摄影')
    Check ($b.Stage -eq '成枝' -and $b.Sources.Count -eq 3) 'three separate days establish a sourced branch'
    $future=[WhaleChat.CharacterState]::Build($store.Load(),[datetime]::UtcNow.AddDays(24))
    Check ($future.Mood -eq 6 -and $future.Branches[0].Stage -eq '休眠') 'mood recovers and inactive branches sleep'
    $later=[WhaleChat.CharacterState]::Build($store.Load(),[datetime]::UtcNow.AddDays(65))
    Check ($later.Branches.Count -eq 1 -and $later.Branches[0].Name -eq '摄影') 'weak bud fades sooner than established interest'
    $handle=[IO.File]::Open($file,'Open','Read','Read')
    $n.Close()
    try { DropBranch '摄影'; Check ((State).Branches.Count -eq 2) 'failed write keeps committed tree intact' }
    finally { $handle.Dispose() }
    DropBranch '摄影'
    Check ((State).Branches.Count -eq 1 -and $store.Load()[-1].ResetsModelContext -and !($store.Load() | Where-Object Branch -eq '摄影')) 'retry forgets selected branch and removes supporting links'
    Say '这张照片我就是想给你看看。'
    Check ($store.Load()[-1].Text -eq '好呀，我陪你看。' -and !$store.Load()[-2].PreferenceKey) 'local photo sharing is limited to current turn'
    Say '帮我点评这张照片的构图？'
    Check ($store.Load()[-1].Text.Contains('你想听我的看法')) 'explicit critique after sharing receives a new response'
    Say '我心烦的时候，一般都想先安静一会儿'; Say '我又心烦了'
    Check ($store.Load()[-1].Text.Contains('陪你安静')) 'offline reply applies scoped lasting style'
    $n=Editor; $n.FindName('Identity').Text=''; Click $n 'SaveCard'
    Check ($n.FindName('CardStatus').Text.Contains('未保存')) 'invalid card cannot replace saved identity'
    $rows=New-Object 'System.Collections.Generic.List[WhaleChat.Message]'
    foreach($event in 1..12) { $m=[WhaleChat.Message]::new($true,'测试'); $m.Scene='misunderstood'; $rows.Add($m) }
    Check ([WhaleChat.CharacterState]::Build($rows,[datetime]::UtcNow).Mood -eq 1) 'lower mood bound'
    foreach($m in $rows) {$m.Scene='warm'}
    Check ([WhaleChat.CharacterState]::Build($rows,[datetime]::UtcNow).Mood -eq 10) 'upper mood bound'
} finally {
    $w.Close()
    foreach ($f in @($file,$store.CardPath)) { if ([IO.File]::Exists($f)) { [IO.File]::Delete($f) } }
    if ([IO.Directory]::Exists($dir)) { [IO.Directory]::Delete($dir,$false) }
}
