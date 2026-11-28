param([Parameter(Mandatory=$true)][string]$AssemblyPath,[switch]$Baseline)
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
$mode=if($Baseline){'Baseline'}else{'Acceptance'}
$out=Join-Path $project "build/EverydayAttributeCorrection-$mode.json"
if($Baseline -and (Test-Path -LiteralPath $out)){throw '基线已保留'}
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('whale-attribute-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$release=Join-Path $scratch 'WhaleChat.dll'
Copy-Item -LiteralPath $AssemblyPath -Destination $release
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $release
$checks=[Collections.Generic.List[object]]::new()
function Open-Chat {
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function Speak($line) {
    Say $line $false
    $rows=$store.Load()
    if($rows[-2].Text -cne $line -or $rows[-1].Mine){throw "对话未保存 $line"}
    return [pscustomobject]@{u=$rows[-2];a=$rows[-1].Text}
}
function Is-Bound($t,$action,$id) {return $t.u.Everyday.Action -eq $action -and @($t.u.Everyday.Sources).Count -eq 1 -and $t.u.Everyday.Sources[0] -eq ($id+'@input')}
function Check($name,$pass,$turn) {
    $checks.Add([ordered]@{name=$name;passed=[bool]$pass;input=$turn.u.Text;action=$turn.u.Everyday.Action;reply=$turn.a})
}
foreach($case in 'immediate','named','ambiguous'){
    $script:store=[WhaleChat.ChatStore]::new((Join-Path (Join-Path $scratch $case) 'conversation.json'))
    Open-Chat
    try{
        $lamp=Speak '走廊的台灯开关还没装好，先拿绿夹子固定住。'
        if($case -ne 'immediate'){
            $drawer=Speak '玄关的抽屉滑轨还有一截没装好，先拿绿夹子支着。'
            $null=Speak '等一下，我去开门。'
        }
        $words=if($case -eq 'named'){'说回走廊的台灯，其实夹的是蓝夹子，不是绿的。'}else{'其实夹的是蓝夹子，不是绿的。'}
        $fix=Speak $words
        if($case -eq 'ambiguous'){
            $refs=@($fix.u.Everyday.Sources)
            Check '两件都有夹子，简单更正应先问是哪一件' ($fix.u.Everyday.Action -eq 'clarify-correct' -and $refs.Count -eq 2 -and $refs -contains ($lamp.u.MessageId+'@input') -and $refs -contains ($drawer.u.MessageId+'@input')) $fix
            $answer=Speak '我指的是玄关的抽屉。'
            Check '指定抽屉后更正只落抽屉，保留原问题' ((Is-Bound $answer 'correct' $drawer.u.MessageId) -and $answer.u.Everyday.QuestionId -eq $fix.u.MessageId) $answer
        }else{
            Check ($case+' 正向先说的属性更正只绑定台灯') (Is-Bound $fix 'correct' $lamp.u.MessageId) $fix
        }
        $w.Close()
        Open-Chat
        $r=Speak '走廊的台灯现在到哪一步了？'
        Check ($case+' 重开后台灯属性与来源') ((Is-Bound $r 'recall' $lamp.u.MessageId) -and $(if($case -eq 'ambiguous'){$r.a -match '绿夹子' -and $r.a -notmatch '蓝夹子'}else{$r.a -match '蓝夹子，不是绿的'})) $r
        if($case -ne 'immediate'){
            $r=Speak '玄关的抽屉现在到哪一步了？'
            Check ($case+' 重开后抽屉属性与来源') ((Is-Bound $r 'recall' $drawer.u.MessageId) -and $(if($case -eq 'named'){$r.a -match '滑轨' -and $r.a -notmatch '蓝夹子'}else{$r.a -match '蓝夹子，不是绿的'})) $r
        }
    }finally{$w.Close()}
}
$passed=@($checks|Where-Object passed).Count
[ordered]@{binary=(Get-FileHash -LiteralPath $release).Hash;test=(Get-FileHash -LiteralPath $PSCommandPath).Hash;mode='isolated WPF, synthetic, offline';passed=$passed;total=$checks.Count;checks=$checks.ToArray()}|ConvertTo-Json -Depth 6|Set-Content -LiteralPath $out -Encoding UTF8
Write-Host "$passed/$($checks.Count)"
if(!$Baseline -and $passed -ne $checks.Count){throw '有属性更正对照失败'}
