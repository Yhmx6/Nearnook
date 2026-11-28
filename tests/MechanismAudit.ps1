param([switch]$Verify)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$exe=Join-Path $root 'build/WhaleChat.PowerShell.dll'
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $exe
$folder=Join-Path $root ('build/mechanism-audit-'+[guid]::NewGuid().ToString('N'))
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$static=[Reflection.BindingFlags]'NonPublic,Static'
$records=[Collections.Generic.List[object]]::new()
function Result($id,$kind,$satisfied,$observation){
    $records.Add([ordered]@{id=$id;entry=$kind;invariantHolds=[bool]$satisfied;observation=$observation})
    Write-Host "$id $satisfied"
}
function Store($label){[WhaleChat.ChatStore]::new((Join-Path $folder "$label/conversation.json"))}
function Open($store){
    $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $w=$chat.View
    $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
    $w.Show();Pump
    return $chat
}
function Talk($chat,$line){
    $w=$chat.View
    Say $line $false
    $rows=$s.Load()
    if($rows[-2].Text -cne $line){throw "未保存测试输入 $line"}
    return $rows[-2]
}
function SessionOf($chat){$chat.GetType().GetField('session',$flags).GetValue($chat)}
function Picture([byte]$shade){
    $bmp=[Windows.Media.Imaging.WriteableBitmap]::new(2,2,96,96,[Windows.Media.PixelFormats]::Bgra32,$null)
    $bmp.WritePixels([Windows.Int32Rect]::new(0,0,2,2),[byte[]](@(30,$shade,25,255)*4),8,0)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
    $ms=[IO.MemoryStream]::new()
    try{$encoder.Save($ms);[Convert]::ToBase64String($ms.ToArray())}finally{$ms.Dispose()}
}
function Photos($chat,$labels,$shade){
    $images=[string[]]@((Picture $shade),(Picture ($shade+1)))
    $null=$chat.GetType().GetMethod('SetPhotos',$flags).Invoke($chat,(,$images))
    return (Talk $chat $labels).MessageId
}
function Mask($rows,$id){
    $ref=[WhaleChat.Message].Assembly.GetType('WhaleChat.PhotoReference')
    $source=$rows.Find([Predicate[WhaleChat.Message]]{param($item) $item.MessageId -ceq $id})
    if(!$source){throw "找不到原始照片 $id"}
    return -join @(0,1|ForEach-Object {[int]$ref.GetMethod('Held',$static).Invoke($null,@($rows,$source.PSObject.BaseObject,[int]$_,[DateTime]::UtcNow))})
}
$ask='今天先别点评刚才那张。'
foreach($mode in 'single','peer-left','peer-right','old-button'){
    $s=Store $mode
    $a=Open $s;$b=$null
    try{
        $one=Photos $a '左边是雨后巷口的红色雨伞，右边是河岸的白鸟。' 31
        $q=Talk $a $ask
        if($q.PhotoChange.Action -ne 'ask-pause'){throw '第一批未触发澄清'}
        $two=$null
        if($mode -ne 'single'){
            $w=$a.View
            $button=@($w.FindName('Rows').Children|ForEach-Object {$_.Children}|Where-Object {$_ -is [Windows.Controls.WrapPanel]}|ForEach-Object {$_.Children}|Where-Object {$_ -is [Windows.Controls.Button]})[0]
            $b=Open $s
            $labels=if($mode -eq 'peer-right'){'左边是广场的钟楼，右边是车站的红色雨伞。'}else{'左边是车站的红色雨伞，右边是广场的钟楼。'}
            $two=Photos $b $labels 101
            $other=Talk $b $ask
            if($other.PhotoChange.Action -ne 'ask-pause' -or $q.MessageId -eq $other.MessageId){throw '第二批未产生独立澄清'}
        }
        if($mode -eq 'old-button'){
            if(!$button){throw '找不到旧窗口的确认按钮'}
            $stamp=(Get-FileHash (Join-Path $s.DataDirectory 'conversation.json')).Hash
            $button.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump
        }else{$null=Talk $a '撑红伞的那张。'}
        $rows=$s.Load()
        $firstMask=Mask $rows $one
        $secondMask=if($two){Mask $rows $two}else{'--'}
        $ok=if($mode -eq 'single'){$firstMask -eq '10'}elseif($mode -eq 'old-button'){(Get-FileHash (Join-Path $s.DataDirectory 'conversation.json')).Hash -eq $stamp -and $secondMask -eq '11' -and $rows[-2].PhotoChange.Action -eq 'ask-pause'}else{
            # Both candidates remain provisionally held while the newer question awaits clarification.
            $firstMask -eq '00' -and $secondMask -eq '11' -and !$rows[-2].PhotoChange -and
                $rows[-1].Text.Contains('确认') -and
                ($rows|Where-Object PhotoChange|Select -Last 1).MessageId -eq $other.MessageId
        }
        Result "photo-$mode" 'WPF' $ok @{first=$firstMask;second=$secondMask;reply=$rows[-1].Text}
    }finally{if($b){$b.View.Close()};$a.View.Close()}
}

foreach($mode in 'exact','contradiction'){
    $s=Store "recall-$mode";$a=Open $s
    try{
        $note=Talk $a '记进日记：我给溪边的小船起名叫晚潮。'
        $null=Talk $a '记进日记：阁楼里有一盏玻璃灯。'
        $q=if($mode -eq 'exact'){'你还记得溪边那艘叫晚潮的船吗？'}else{'你还记得港口那艘叫白鹭的船吗？'}
        $turn=Talk $a $q;$answer=$s.Load()[-1].Text
        $claims=$turn.DiaryTurn.Action -eq 'recall' -and $turn.DiaryTurn.Sources -contains $note.MessageId
        Result "recall-$mode" '单窗口 WPF' ($claims -eq ($mode -eq 'exact')) @{action=$turn.DiaryTurn.Action;answer=$answer;retrievedBoat=$claims}
    }finally{$a.View.Close()}
}
foreach($mode in 'no-location','with-location'){
    $s=Store "homonyms-$mode";$a=Open $s
    try{
        $first=Talk $a '记进日记：溪边的小船叫晚潮。'
        $null=Talk $a '记进日记：海湾的小船叫晚潮。'
        $q=if($mode -eq 'no-location'){'1小时后问我晚潮的小船刷好了吗'}else{'1小时后问我溪边那艘叫晚潮的小船刷好了吗'}
        $turn=Talk $a $q
        $pending=@($s.Load()|Where-Object FollowUpState -eq 'pending')
        $ok=if($mode -eq 'no-location'){$pending.Count -eq 0 -and $s.Load()[-1].Text.Contains('不止一段')}else{$pending.Count -eq 1 -and $turn.FollowUpSourceId -eq $first.MessageId}
        Result "homonyms-$mode" '单窗口 WPF' $ok @{pending=$pending.Count;correctSource=($turn.FollowUpSourceId -eq $first.MessageId);answer=$s.Load()[-1].Text}
    }finally{$a.View.Close()}
}

# Exercise the same persisted rows with and without an appended chat turn.
foreach($mode in 'single','peer-update','peer-append'){
    $s=Store "retention-$mode";$rows=$s.Load();$now=[DateTime]::UtcNow
    $event=[WhaleChat.Message]::new($true,'今天我终于通过了素描考试。');$event.When=$now.AddDays(-179)
    $rows.Add($event);$null=[WhaleChat.MemoryCycle]::Advance($rows,$now);$s.Save($rows)
    $stale=$s.Load();$fresh=$s.Load()
    $asked=[WhaleChat.Message]::new($true,'回忆往事：素描考试')
    $answer=[WhaleChat.MemoryCycle]::Respond($asked,$fresh)
    if(!$answer.Contains('素描考试') -or !$fresh[0].MemoryLastUsed){throw '没有有效的长期记忆命中'}
    if($mode -eq 'peer-append'){$fresh.Add($asked);$fresh.Add([WhaleChat.Message]::new($false,$answer))}
    $s.Save($fresh);$before=$s.Load()[0]
    $blocked=$false
    if($mode -ne 'single'){
        $stale.Add([WhaleChat.Message]::new($true,'今天整理了一下书架。'))
        try{$s.Save($stale)}catch{if($_.Exception.GetBaseException().GetType().Name -ne 'ConversationConflictException'){throw};$blocked=$true}
    }
    $after=$s.Load()
    $last=$after[0].MemoryLastUsed
    $null=[WhaleChat.MemoryCycle]::Advance($after,$now.AddDays(2));$s.Save($after)
    Result "retention-$mode" 'MemoryCycle + ChatStore' ($s.Load()[0].MemoryTier -eq 'long' -and $last -eq $before.MemoryLastUsed) @{staleRejected=$blocked;tierAfterTwoDays=$s.Load()[0].MemoryTier;renewalKept=($last -eq $before.MemoryLastUsed)}
}

$s=Store 'retention-desktop'
$rows=$s.Load();$event=[WhaleChat.Message]::new($true,'今天我终于通过了素描考试。')
$event.When=[DateTime]::UtcNow.AddDays(-179);$rows.Add($event)
$null=[WhaleChat.MemoryCycle]::Advance($rows,[DateTime]::UtcNow);$s.Save($rows)
$a=Open $s
try{
    $stale=$s.Load()
    $null=Talk $a '回忆往事：素描考试'
    $renewed=$s.Load()[0].MemoryLastUsed
    $stale.Add([WhaleChat.Message]::new($true,'旧快照里的草稿'))
    $rejected=$false
    try{$s.Save($stale)}catch{if($_.Exception.GetBaseException().GetType().Name -ne 'ConversationConflictException'){throw};$rejected=$true}
    Result 'retention-desktop' 'WPF 聊天回忆 + 过期提交' ($null -ne $renewed -and $rejected -and $s.Load()[0].MemoryLastUsed -eq $renewed) @{renewed=($null -ne $renewed);staleRejected=$rejected}
}finally{$a.View.Close()}

foreach($mode in 'already-open','attach-second','reopen'){
    $s=Store "role-$mode";$a=Open $s;$b=$null
    try{
        if($mode -eq 'already-open'){$b=Open $s}
        $def=[WhaleChat.RoleplayDefinition]::new();$def.Name='领航员';$def.Identity='虚构的航线领航员';$def.Tone='平静';$def.Rules='只在虚构的船上对话'
        $ss=SessionOf $a;$start=$ss.ChangeRoleplay('start',$def,'none','start')
        if($start.Status -ne 'active'){throw '角色未启动'}
        if($mode -eq 'reopen'){$a.View.Close();$a=$null}
        if(!$b){$b=Open $s}
        $state=($s.Load()|Where-Object RoleplayEvent|Select -Last 1).RoleplayEvent
        $expect=if($mode -eq 'reopen'){'paused'}else{'active'}
        $actual=if($state.Operation -eq 'pause'){'paused'}elseif($state.Operation -eq 'start'){'active'}else{$state.Operation}
        Result "role-$mode" 'WPF + CompanionSession' ($actual -eq $expect) @{operation=$state.Operation;expected=$expect}
    }finally{if($b){$b.View.Close()};if($a){$a.View.Close()}}
}
foreach($mode in 'both-references','reading-link-only'){
    $s=Store "sources-$mode";$rows=$s.Load();$clock=[DateTime]::UtcNow.AddDays(-1)
    $quote='灯塔下面有一枚青柚色印章'
    $page=[WhaleChat.Message]::new($true,'合成的读书短笺')
    $page.ConsoleEvent=$true;$page.When=$clock;$page.Reading=[WhaleChat.ReadingPage]::new()
    $page.Reading.Book='world-hamlet-soliloquy-v1';$page.Reading.Part=0;$page.Reading.Quote=$quote;$page.Reading.Feeling='我想多看一会儿。'
    $share=[WhaleChat.Message]::new($false,'昨晚我在页边写下：'+$quote)
    $share.Proactive=$true;$share.When=$clock.AddSeconds(1);$share.ReadingLink=$page.MessageId
    if($mode -eq 'both-references'){$share.ContextSources=@($page.MessageId+'@1')}
    $echo=[WhaleChat.Message]::new($false,'上次分享里我提到：'+$quote)
    $echo.When=$clock.AddSeconds(2);$echo.Proactive=$true;$echo.ContextSources=@($share.MessageId+'@1')
    $other=[WhaleChat.Message]::new($false,'窗边那盆薄荷发芽了。');$other.Proactive=$true;$other.When=$clock.AddMinutes(1)
    foreach($m in $page,$share,$echo,$other){$rows.Add($m)};$s.Save($rows)
    $a=Open $s
    try{
        $q=Talk $a ($clock.ToLocalTime().ToString('yyyy-MM-dd')+' 的日记写了什么？')
        if($q.DiaryTurn.Sources -notcontains $page.MessageId){throw '撤回前未定位到读书页'}
        $forget=Talk $a '把这件事忘掉。'
        if($forget.DiaryTurn.Action -ne 'forget'){throw '撤回未执行'}
    }finally{$a.View.Close()}
    $loaded=$s.Load()
    $body=[WhaleChat.ChatApi].GetMethod('Payload',$static).Invoke($null,@([WhaleChat.ModelSettings]::new(),'最近怎么样？',$loaded,$false))
    $blocked=@($page,$share,$echo|ForEach-Object {$key=$_.MessageId;[bool]($loaded|Where-Object MessageId -eq $key).ContextBlocked})
    Result "provenance-$mode" '构造存档 + WPF 遗忘 + ChatApi.Payload' (!$body.Contains($quote) -and $body.Contains('薄荷发芽') -and $blocked[0] -and $blocked[1] -and $blocked[2]) @{blocked=$blocked;payloadHasOldQuote=$body.Contains($quote);payloadKeepsOther=$body.Contains('薄荷发芽')}
}

$report=[ordered]@{binary=(Get-FileHash $exe).Hash;fixtureDirectory=$folder;checks=$records.ToArray()}
$report|ConvertTo-Json -Depth 6|Set-Content -Encoding UTF8 (Join-Path $folder 'audit.json')
Write-Host $folder
if($Verify -and @($records|Where-Object {!$_.invariantHolds}).Count){exit 1}
