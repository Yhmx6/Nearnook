param(
    [string]$AssemblyPath=(Join-Path (Split-Path $PSScriptRoot -Parent) 'build/WhaleChat.PowerShell.dll'),
    [string]$ReportPath,
    [switch]$MeasureOnly
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Net.Http,System.Web.Extensions
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path -LiteralPath $AssemblyPath).Path)
$qwen=[WhaleChat.LocalQwen]::new()
if (!$qwen.Installed) {throw '本专项需要实际安装的本地 Qwen 权重和服务。'}
$timeout=[Threading.CancellationTokenSource]::new(90000)
$roots=[Collections.Generic.List[WhaleChat.Message]]::new()
@('帆布袋的提手我缝了好几次，老是皱。','我把收纳筐的毛边拆了重新缝，到一半针线用完了。','薄荷换盆后叶子全耷拉着，我还没找到合适的位置。','我修椅子时发现椅背松了，最后一颗钉子还没固定住。') | ForEach-Object {
    $roots.Add([WhaleChat.Message]::new($true,$_))
}
$cases=[ordered]@{
    '袋子'= '昨天手拎的那一截，我把两边重新对齐了，总算平了。'
    '两样布活'= '昨天我接着弄了那块布，边上已经顺一些。'
    '薄荷'= '昨天那株，挪到阴凉的窗边，叶片又立起来了。'
    '椅子'= '上次人一靠就晃的那件，今天坐下去稳当了。'
    '陌生话题'= '昨天卡在副歌的高音，今天我把调降了半音。'
    '无所指'= '昨天的事情，后来我又试了几次。'
}
$expected=[ordered]@{
    '袋子'=@(); '两样布活'=@(0,1); '薄荷'=@(2); '椅子'=@(3); '陌生话题'=@(); '无所指'=@()
}
function Cosine($a,$b){
    $dot=0.0;$aa=0.0;$bb=0.0
    for($i=0;$i -lt $a.Length;$i++){ $dot+=$a[$i]*$b[$i];$aa+=$a[$i]*$a[$i];$bb+=$b[$i]*$b[$i] }
    return [Math]::Round($dot/[Math]::Sqrt($aa*$bb),4)
}
function Test-DesktopConfirmation($records) {
    $scratch=Join-Path ([IO.Path]::GetTempPath()) ('whale-vector-confirm-'+[guid]::NewGuid().ToString('N'))
    [IO.Directory]::CreateDirectory($scratch)|Out-Null
    $testBinary=Join-Path $scratch 'WhaleChat.dll'
    Copy-Item -LiteralPath $asm.Location -Destination $testBinary
    . (Join-Path $PSScriptRoot 'G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $testBinary
    Add-Type -ReferencedAssemblies $testBinary,System.Net.Http -TypeDefinition @'
using System.Threading;
using System.Threading.Tasks;
using WhaleChat;
public sealed class ObservedEverydayQwen:ILocalVectors {
    readonly LocalQwen actual=new LocalQwen();
    public int Calls;
    public bool Installed { get { return actual.Installed; } }
    public Task<float[][]> Encode(string[] text,CancellationToken cancel) {
        Interlocked.Increment(ref Calls);
        return actual.Encode(text,cancel);
    }
    public void Dispose(){actual.Dispose();}
}
'@
    function Open-Desktop {
        $script:liveVector=[ObservedEverydayQwen]::new()
        $script:api=[G3Api]::new()
        $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,$liveVector)
        $script:w=$chat.View
        [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
    }
    function New-DesktopStore($name,[string[]]$lines,[switch]$Withdrawn) {
        $script:store=[WhaleChat.ChatStore]::new((Join-Path (Join-Path $scratch $name) 'conversation.json'))
        $seed=[Collections.Generic.List[WhaleChat.Message]]::new()
        $when=(Get-Date).AddDays(-1).ToUniversalTime()
        foreach($line in $lines) {
            $source=[WhaleChat.Message]::new($true,$line);$source.When=$when;$source.ContextBlocked=$Withdrawn.IsPresent
            $answer=[WhaleChat.Message]::new($false,'嗯，我在听。');$answer.When=$when.AddSeconds(1)
            $answer.ContextSources=[string[]]@($source.MessageId+'@input')
            $seed.Add($source);$seed.Add($answer);$when=$when.AddMinutes(1)
        }
        $store.Save($seed)
        Open-Desktop
    }
    function Talk($line) {
        Say $line $false
        $watch=[Diagnostics.Stopwatch]::StartNew()
        do {
            Pump
            $rows=$store.Load()
            if($rows.Count -ge 2 -and $rows[-2].Text -ceq $line){return $rows[-1]}
            Start-Sleep -Milliseconds 25
        }while($watch.Elapsed.TotalSeconds -lt 25)
        throw ('发送未提交：'+$line)
    }
    function Verified([bool]$ok,$name,$reply) {
        if(!$ok){Write-Host ('FAIL '+$name+'；实际回复 '+$reply)}
        $records.Add([ordered]@{case=$name;pass=$ok;reply=$reply})
    }
    $lines=[string[]]@($roots|ForEach-Object Text)
    New-DesktopStore 'single' $lines
    try{
        $id=$store.Load()[4].MessageId
        $reply=Talk $cases['薄荷']
        $turn=$store.Load()[-2];$asked=$turn.MessageId
        Verified ($liveVector.Calls -ge 2 -and $turn.Everyday.Action -eq 'clarify-update' -and
            $turn.Everyday.Sources.Count -eq 1 -and $turn.Everyday.Sources[0] -eq ($id+'@input') -and $reply.Text -match '薄荷.*[？?]') '桌面实际调用 Qwen，单一建议先征求确认' $reply.Text
        $reply=Talk '对，就是它。'
        $turn=$store.Load()[-2]
        Verified (($turn.Everyday.Action -in 'update','finish') -and $turn.Everyday.QuestionId -eq $asked -and
            $turn.Everyday.Sources[0] -eq ($id+'@input') -and $reply.Text -match '窗边|叶片|立起来') '确认原建议后接住确认前说的新进展' $reply.Text
    }finally{$w.Close();$liveVector.Dispose()}
    Open-Desktop
    try{
        $reply=Talk '薄荷换盆那件事，上次最后弄到哪一步？'
        Verified ($reply.Text -match '窗边|叶片|立起来' -and $store.Load()[-2].Everyday.Sources[0] -eq ($id+'@input')) '隔离存档重开后仍能回顾原进展' $reply.Text
    }finally{$w.Close();$liveVector.Dispose()}
    New-DesktopStore 'two' $lines
    try{
        $reply=Talk $cases['两样布活']
        $turn=$store.Load()[-2]
        Verified ($liveVector.Calls -ge 2 -and $turn.Everyday.Action -eq 'clarify-update' -and
            $turn.Everyday.Sources.Count -eq 2 -and $reply.Text -match '提手|帆布袋' -and $reply.Text -match '收纳筐') '桌面两种布活都像时只展示候选' $reply.Text
        $reply=Talk '都不是。'
        Verified (!$store.Load()[-2].Everyday -and @($store.Load()|Where-Object {$_.Everyday.Action -in 'update','finish','correct'}).Count -eq 0) '拒绝全部建议后没有写入进展' $reply.Text
    }finally{$w.Close();$liveVector.Dispose()}
    foreach($kind in '私密','全撤回'){
        $lines=if($kind -eq '私密'){@($roots|ForEach-Object {'这件事请保密。'+$_.Text})}else{@($roots|ForEach-Object Text)}
        New-DesktopStore $kind $lines -Withdrawn:($kind -eq '全撤回')
        try{
            $reply=Talk $cases['薄荷']
            Verified ($liveVector.Calls -eq 0 -and !$store.Load()[-2].Everyday -and $reply.Text -notmatch '薄荷|收纳筐|椅背|帆布袋') ($kind+'来源没有进入日常向量建议') $reply.Text
        }finally{$w.Close();$liveVector.Dispose()}
    }
}
try {
    $flags=[Reflection.BindingFlags]'Static,NonPublic'
    $type=$asm.GetType('WhaleChat.EverydaySimilarity')
    $instruction=if($type){$type.GetField('Instruction',$flags).GetRawConstantValue()}else{"Instruct: Given a Chinese personal conversation query, retrieve past events that answer the query.`nQuery: "}
    if(!$MeasureOnly -and !$type){throw '选定的编译产物未包含日常经历语义建议。'}
    if($type){$suggest=$type.GetMethod('Suggest',$flags)}
    $docs=$qwen.Encode([string[]]@($roots|ForEach-Object Text),$timeout.Token).GetAwaiter().GetResult()
    $qs=$qwen.Encode([string[]]@($cases.Values|ForEach-Object {$instruction+$_}),$timeout.Token).GetAwaiter().GetResult()
    if($docs.Length -ne $roots.Count -or $docs[0].Length -ne 1024){throw '本地向量的维数或条数异常。'}
    $records=[Collections.Generic.List[object]]::new()
    $i=0
    foreach($name in $cases.Keys){
        $scores=@(foreach($doc in $docs){Cosine $qs[$i] $doc})
        $record=[ordered]@{case=$name;scores=$scores}
        if(!$MeasureOnly){
            $suggested=$suggest.Invoke($null,[object[]]@($qwen,$cases[$name],$roots,$timeout.Token)).GetAwaiter().GetResult()
            $indices=@($suggested|ForEach-Object {$roots.IndexOf($_)}|Sort-Object)
            $record.suggested=$indices
            $record.pass=($indices -join ',') -ceq ($expected[$name] -join ',')
            if(!$record.pass){throw ("语义候选不符合预期：$name，得到 "+($indices -join ','))}
        }
        $records.Add($record)
        Write-Host ($name+' '+($scores -join ', '))
        $i++
    }
    if(!$MeasureOnly){
        $roots[0].ContextBlocked=$true
        $r=$suggest.Invoke($null,[object[]]@($qwen,$cases['薄荷'],$roots,$timeout.Token)).GetAwaiter().GetResult()
        if($r.Count -ne 0){throw '失效来源混入待评分集合。'}
        $records.Add([ordered]@{case='包含撤回来源时保留不确定';pass=$true})
        $roots[0].ContextBlocked=$false
        $large=[Collections.Generic.List[WhaleChat.Message]]::new()
        1..9|ForEach-Object {$large.Add([WhaleChat.Message]::new($true,"沙发套样品$_，还没缝完。"))}
        $r=$suggest.Invoke($null,[object[]]@($qwen,$cases['薄荷'],$large,$timeout.Token)).GetAwaiter().GetResult()
        if($r.Count -ne 0){throw '超出预算时不可从截断列表中猜测。'}
        $records.Add([ordered]@{case='过多候选保留不确定';pass=$true})
        $stopped=$false
        try{$null=$suggest.Invoke($null,[object[]]@($qwen,$cases['薄荷'],$roots,[Threading.CancellationToken]::new($true))).GetAwaiter().GetResult()}
        catch {if($_.Exception.GetBaseException() -isnot [OperationCanceledException]){throw};$stopped=$true}
        if(!$stopped){throw '取消信号未传回聊天入口。'}
        $records.Add([ordered]@{case='取消请求及时终止';pass=$true})
        Test-DesktopConfirmation $records
        if(!$ReportPath){$ReportPath=Join-Path (Split-Path $PSScriptRoot -Parent) 'build/EverydaySimilarity.json'}
        $report=[ordered]@{
            binary=(Get-FileHash -LiteralPath $asm.Location).Hash;engine='local Qwen3-Embedding-0.6B Q8_0';dimensions=$docs[0].Length
            candidateOrder=@('布袋提手','收纳筐','盆栽薄荷','椅背');checks=$records.ToArray()
        }
        $report|ConvertTo-Json -Depth 6|Set-Content -Encoding UTF8 -LiteralPath $ReportPath
        $failed=@($records|Where-Object {!$_.pass})
        if($failed.Count){throw ($failed.Count.ToString()+' 项日常语义回放未通过。')}
        Write-Host ($records.Count.ToString()+' local vector and desktop checks passed')
    }
}finally{
    $timeout.Dispose()
    $qwen.Dispose()
}
