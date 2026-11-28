param([string]$AssemblyPath,[string]$ReportPath)
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
if(!$AssemblyPath){$AssemblyPath=Join-Path $project 'build/WhaleChat.PowerShell.dll'}
if(!$ReportPath){$ReportPath=Join-Path $project 'build/EverydayQuotedCorrection.json'}
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('whale-quoted-correction-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$testCopyPath=Join-Path $scratch 'WhaleChat.dll'
Copy-Item -LiteralPath (Resolve-Path -LiteralPath $AssemblyPath).Path -Destination $testCopyPath
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $testCopyPath
$results=[Collections.Generic.List[object]]::new()
function Open-Chat{
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function Speak($line){
    $count=$store.Load().Count
    Say $line $false
    $saved=$store.Load()
    if($saved.Count -lt $count+2 -or $saved[-2].Text -cne $line){throw "聊天未提交：$line"}
    return [pscustomobject]@{input=$saved[-2];reply=$saved[-1].Text}
}
function Verify($name,$ok,$turn){
    $results.Add([ordered]@{case=$name;passed=[bool]$ok;action=$turn.input.Everyday.Action;reply=$turn.reply})
    if(!$ok){Write-Host ('FAIL '+$name+' '+$turn.reply)}
}
$variants=@(
    @('双引号自述','刚才说“换了毛毡”的不是台灯，是玄关的抽屉。',$true),
    @('直角引号自述','我刚才说「换了毛毡」的不是台灯，是玄关的抽屉。',$true),
    @('朋友转述','朋友说“换了毛毡”的不是台灯，是玄关的抽屉。',$false),
    @('引文内要求别记','刚才说“换了毛毡，这事别记住”的不是台灯，是玄关的抽屉。',$false)
)
foreach($v in $variants){
    $name,$words,$shouldMove=$v
    $store=[WhaleChat.ChatStore]::new((Join-Path (Join-Path $scratch $name) 'conversation.json'))
    Open-Chat
    try{
        $lamp=Speak '书房的台灯底座还没拧紧，先把工具收了。'
        $drawer=Speak '玄关的抽屉还有点歪，滑轨我拆了几次，先搁着。'
        $update=Speak '台灯那边，我换了毛毡，现在底下不再响了。'
        if($update.input.Everyday.Sources -notcontains ($lamp.input.MessageId+'@input') -or $update.input.Everyday.Action -notin 'update','finish'){throw "前置进展没有归到台灯：$($update.reply)"}
        $move=Speak $words
        if($shouldMove){
            $ok=$move.input.Everyday.Action -eq 'reassign' -and $move.input.Everyday.ReplacesId -eq $update.input.MessageId -and
                $move.input.Everyday.Sources.Count -eq 1 -and $move.input.Everyday.Sources[0] -ceq ($drawer.input.MessageId+'@input')
        }else{$ok=!$move.input.Everyday}
        Verify ($name+'按来源决定是否重归属') $ok $move
        $w.Close();Open-Chat
        $r=Speak '玄关的抽屉，上次弄到哪一步？'
        $correctTarget=$r.input.Everyday.Sources.Count -eq 1 -and $r.input.Everyday.Sources[0] -ceq ($drawer.input.MessageId+'@input')
        Verify ($name+'重开后抽屉归属正确') ($correctTarget -and (($r.reply -match '毛毡') -eq $shouldMove) -and $r.reply -notmatch '台灯') $r
        $r=Speak '书房的台灯，上次弄到哪一步？'
        $correctTarget=$r.input.Everyday.Sources.Count -eq 1 -and $r.input.Everyday.Sources[0] -ceq ($lamp.input.MessageId+'@input')
        Verify ($name+'重开后台灯不重复持有改口进展') ($correctTarget -and (($r.reply -match '毛毡') -ne $shouldMove)) $r
    }finally{$w.Close()}
}
$passed=@($results|Where-Object passed).Count
[ordered]@{binary=(Get-FileHash -LiteralPath ([WhaleChat.ChatStore].Assembly.Location)).Hash;mode='isolated WPF, local replies';passed=$passed;total=$results.Count;checks=$results.ToArray()}|
    ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 -LiteralPath $ReportPath
Write-Host "$passed/$($results.Count) quoted correction checks passed"
if($passed -ne $results.Count){throw '引述与隐私边界回放有未通过项。'}
