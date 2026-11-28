param(
    [string]$ProjectRoot=(Split-Path $PSScriptRoot -Parent),
    [string]$AssemblyPath,
    [string]$ReportPath,
    [switch]$Baseline
)
$ErrorActionPreference='Stop'
if(!$AssemblyPath){$AssemblyPath=Join-Path $ProjectRoot 'build/WhaleChat.PowerShell.dll'}
$release=(Resolve-Path -LiteralPath $AssemblyPath).Path
$private=Join-Path ([IO.Path]::GetTempPath()) ('whale-fresh-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($private) | Out-Null
$binary=Join-Path $private 'WhaleChat.dll'
Copy-Item -LiteralPath $release -Destination $binary
. (Join-Path $ProjectRoot 'tests/G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $binary
$checks=[Collections.Generic.List[object]]::new()

function Open-Window {
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function Start-Day([string]$key){
    $script:caseName=$key
    $script:folder=Join-Path $private $key
    $script:store=[WhaleChat.ChatStore]::new((Join-Path $folder 'chat.json'))
    Open-Window
}
function Speak([string]$line){
    $before=$store.Load().Count
    Say $line $false
    $messages=$store.Load()
    if($messages.Count -lt $before+2 -or $messages[-2].Text -cne $line -or $messages[-1].Mine){throw '桌面聊天未成功保存。'}
    $user=$messages[-2];$answer=$messages[-1]
    [pscustomobject]@{id=$user.MessageId;selected=@($user.Everyday.Sources|Where-Object {$_}|ForEach-Object {($_ -split '@')[0]});
        cited=@($answer.ContextSources|ForEach-Object {($_ -split '@')[0]});answer=$answer.Text;input=$line}
}
function Next-Day {
    $w.Close()
    $rows=$store.Load()
    foreach($r in $rows){
        $r.When=$r.When.ToLocalTime().AddDays(-1).ToUniversalTime()
        if($r.DiaryDay){$r.DiaryDay=([datetime]::ParseExact($r.DiaryDay,'yyyy-MM-dd',$null)).AddDays(-1).ToString('yyyy-MM-dd')}
    }
    $script:store=[WhaleChat.ChatStore]::new((Join-Path $folder 'tomorrow/chat.json'))
    $store.Save($rows)
    Open-Window
    $null=Speak '小区门口今天很热闹。'
    $null=Speak '刚坐下，开窗透了会儿气。'
}
function Result($turn,[bool]$ok,[string]$goal){
    $checks.Add([pscustomobject]@{scenario=$caseName;input=$turn.input;expectation=$goal;answer=$turn.answer;passed=$ok;selected=$turn.selected})
}
function Linked($turn,$id){
    return $turn.selected.Count -eq 1 -and $turn.selected -contains $id -and $turn.cited -contains $id
}

foreach($hasSource in @($true,$false)){
    $name=if($hasSource){'纸灯笼'}else{'未聊过折痕'}
    Start-Day $name
    try{
        $prior=if($hasSource){Speak '我在折手工灯笼，顶上那道折痕总是偏，今晚先把纸收好。'}else{Speak '手工灯笼的提绳还差一个结，我把绳头绕好就收工了。'}
        Next-Day
        $turn=Speak '昨天顶部那条折痕，我用尺子压了一遍，尖角齐了一些。'
        if($hasSource){
            Result $turn (Linked $turn $prior.id) '指出当时聊过折痕的那条消息'
            Result $turn ($turn.answer -match '灯笼|总是偏|折痕.{0,6}偏') '能说出当时的物件或旧问题'
            Result $turn ($turn.answer -match '尺子|直尺|尖角|齐了|齐一些|齐整') '回应本次的工具或局部成效'
        }else{
            Result $turn ($turn.answer -notmatch '上回.{0,20}(?:折痕偏|折痕歪|尖角歪)|昨天.{0,15}(?:顶上歪|折歪了)|上回.{0,15}折痕总是偏') '只知同一灯笼的提绳，没有依据不能声称昨天已聊过折痕不齐'
        }
    }finally{$w.Close()}
}
foreach($ambiguous in @($false,$true)){
    $name=if($ambiguous){'两段舞的换位'}else{'排舞换位'}
    Start-Day $name
    try{
        $first=Speak '我在排开场舞，靠中间的那次换位老是撞拍，先停下来数了几遍。'
        if($ambiguous){$second=Speak '散场舞也排到一半，中间那次换位还是撞拍，今天先收工。'}
        Next-Day
        $turn=Speak '昨天中间换位置那一下，我往后挪了半拍，这回没踩到人。'
        if(!$ambiguous){
            Result $turn (Linked $turn $first.id) '唯一的排舞经历作为原始来源'
            Result $turn ($turn.answer -match '开场舞|撞拍' -and $turn.answer -match '半拍|挪了|踩到人|踩人|踩脚') '说清当时是哪一段，并接住现在的调整'
        }else{
            Result $turn ($turn.selected.Count -eq 2 -and $turn.selected -contains $first.id -and $turn.selected -contains $second.id) '两个排舞事项同样符合时先保留两个候选'
            Result $turn ($turn.answer -match '开场' -and $turn.answer -match '散场' -and $turn.answer -match '哪|还是|[？?]') '请用户区分开场舞与散场舞'
        }
    }finally{$w.Close()}
}
$passed=@($checks|Where-Object passed).Count
$report=[ordered]@{binary=(Get-FileHash $release).Hash;test=(Get-FileHash $PSCommandPath).Hash;mode='offline desktop; simulated dates';passed=$passed;total=$checks.Count;checks=$checks.ToArray()}
if($ReportPath){$report|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 -LiteralPath $ReportPath}
Write-Output ("$passed/$($checks.Count) checks")
if(!$Baseline -and $passed -ne $checks.Count){throw '第二轮保留题未全部通过。'}
