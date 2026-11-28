param([Parameter(Mandatory=$true)][string]$AssemblyPath,[switch]$Baseline)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$kind=if($Baseline){'Baseline'}else{'Acceptance'}
$out=Join-Path $root "build/EverydayAttributeBoundary-$kind.json"
if($Baseline -and (Test-Path $out)){throw '此基线已冻结'}
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('whale-attribute-boundary-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$copy=Join-Path $scratch 'WhaleChat.dll'
Copy-Item -LiteralPath $AssemblyPath -Destination $copy
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $copy
$checks=[Collections.Generic.List[object]]::new()
function Open-Chat {
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function Speak($words) {
    Say $words $false
    $rows=$store.Load()
    if($rows[-2].Text -cne $words -or $rows[-1].Mine){throw '聊天未保存'}
    return [pscustomobject]@{u=$rows[-2];a=$rows[-1].Text}
}
function Check($label,$ok,$turn) {
    $checks.Add([ordered]@{name=$label;passed=[bool]$ok;question=$turn.u.Text;reply=$turn.a;action=$turn.u.Everyday.Action})
}
foreach($scenario in 'value','objects'){
    $store=[WhaleChat.ChatStore]::new((Join-Path (Join-Path $scratch $scenario) 'conversation.json'))
    Open-Chat
    try{
        $lamp=Speak '走廊的台灯开关还没装好，先用一圈胶带固定住。'
        $drawer=Speak '玄关的抽屉滑轨还有一截没装好，先用了铜垫片支着。'
        $null=Speak '走廊的台灯现在到哪一步了？'
        if($scenario -eq 'value'){
            $t=Speak '其实用的是铜垫片，不是铁的。'
            $refs=@($t.u.Everyday.Sources)
            Check '新值只出现在抽屉，但正在聊台灯，澄清同时允许两种指向' ($t.u.Everyday.Action -eq 'clarify-correct' -and $refs -contains ($drawer.u.MessageId+'@input') -and $refs -contains ($lamp.u.MessageId+'@input')) $t
            $answer=Speak '我指的是走廊的台灯。'
            Check '经明确选择，将原话作为台灯的更正' ($answer.u.Everyday.Action -eq 'correct' -and $answer.u.Everyday.Sources[0] -eq ($lamp.u.MessageId+'@input') -and $answer.u.Everyday.QuestionId -eq $t.u.MessageId) $answer
        }else{
            $t=Speak '我装的是抽屉，不是台灯。'
            Check '两值均是事项而没有哪一条安装进展可移动，询问具体进展' (!$t.u.Everyday -and $t.a -match '哪一步|哪一条|哪条') $t
        }
        $w.Close()
        Open-Chat
        $r=Speak '玄关的抽屉现在到哪一步了？'
        Check ($scenario+' 抽屉原有滑轨进展重开后仍在') ($r.u.Everyday.Sources[0] -eq ($drawer.u.MessageId+'@input') -and $r.a -match '一截没装好' -and $r.a -notmatch '不是铁的|不是台灯') $r
    }finally{$w.Close()}
}
$passed=@($checks|Where-Object passed).Count
[ordered]@{binary=(Get-FileHash -LiteralPath $copy).Hash;test=(Get-FileHash -LiteralPath $PSCommandPath).Hash;mode='isolated WPF, offline';passed=$passed;total=$checks.Count;checks=$checks.ToArray()}|ConvertTo-Json -Depth 5|Set-Content -LiteralPath $out -Encoding UTF8
Write-Host "$passed/$($checks.Count)"
if(!$Baseline -and $passed -ne $checks.Count){throw '属性和事项边界未通过'}
