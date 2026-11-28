param(
    [string]$AssemblyPath = (Join-Path (Split-Path $PSScriptRoot -Parent) 'WhaleChat.exe'),
    [string]$ReportPath,
    [string]$ReplayFile,
    [switch]$Live
)
$ErrorActionPreference='Stop'
$liveTransport=$Live.IsPresent
if($liveTransport -and $ReplayFile){throw '选择真实请求或已采样回包中的一种模式。'}
if($ReplayFile){
    $recordFile=(Resolve-Path -LiteralPath $ReplayFile).Path
    $record=Get-Content -Raw -Encoding UTF8 -LiteralPath $recordFile | ConvertFrom-Json
    if($record.mode -ne 'live-synthetic' -or !$record.outcomes){throw '需要已采样的合成线上回包报告。'}
    if(!$ReportPath){$ReportPath=Join-Path (Split-Path $recordFile -Parent) 'EverydayVoice-Recorded.json'}
    if([IO.Path]::GetFullPath($ReportPath) -eq $recordFile){throw '回放结果需要使用独立文件。'}
}
$verifiedBinary=(Resolve-Path -LiteralPath $AssemblyPath).Path
$temp=Join-Path ([IO.Path]::GetTempPath()) ('WhaleChat-voice-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($temp) | Out-Null
$dll=Join-Path $temp 'WhaleChat.dll'
Copy-Item -LiteralPath $verifiedBinary -Destination $dll
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $dll
Add-Type -ReferencedAssemblies $dll,System.Core,System.Web.Extensions -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using WhaleChat;
public sealed class EverydayVoiceProbe : IChatApi {
    public string Raw,Body,Mode;
    public int Calls,HistoryCount;
    public TaskCompletionSource<string> Pending;
    public Task<string> CompleteAsync(ModelSettings config,string text,List<Message> rows,CancellationToken token){
        Calls++;HistoryCount=rows.Count;
        Body=(string)typeof(ChatApi).GetMethod("Payload",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{config,text,rows,false});
        if(Mode=="error")throw new InvalidOperationException("模拟服务商失败");
        if(Mode=="wait"){Pending=new TaskCompletionSource<string>();return Pending.Task;}
        return Task.FromResult(Raw);
    }
}
'@
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$checks=[Collections.Generic.List[object]]::new()
$outcomes=[Collections.Generic.List[object]]::new()
$canary='另一个话题的专属暗记青铜海鸥'
$cases=@(
    [pscustomobject]@{name='修灯';old='台灯底座那颗螺丝拧不进去，工具先收了。';now='昨天卡住的地方，今天换了把短柄起子，终于转动了。';before='螺丝拧不进去';detail='换了把短柄起子'},
    [pscustomobject]@{name='熬汤';old='锅里的南瓜汤还是太稀，今晚先这样。';now='昨天那锅，今天我多熬了十分钟，终于挂勺了。';before='南瓜汤还是太稀';detail='终于挂勺了'}
)
if($liveTransport){
    $online=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat/model-settings.json'))
    if(!$online.Enabled -or !$online.HasKey -or $online.BaseUrl.TrimEnd('/') -notin @('https://api.deepseek.com','https://api.deepseek.com/v1')){throw '本机未启用官方服务。'}
}
function Verify([string]$name,[bool]$ok) {
    $checks.Add([pscustomobject]@{name=$name;passed=$ok})
    if(!$ok){Write-Host ('FAIL '+$name)}
}
function Open-Probe($case,$mode) {
    $dir=Join-Path $temp ([guid]::NewGuid().ToString('N'))
    $script:store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
    $rows=[Collections.Generic.List[WhaleChat.Message]]::new()
    $when=[datetime]::UtcNow.AddDays(-1)
    foreach($line in @($case.old,$canary)){
        $m=[WhaleChat.Message]::new($true,$line);$m.When=$when;$rows.Add($m)
        $r=[WhaleChat.Message]::new($false,'嗯，我听着呢。');$r.When=$when.AddSeconds(1);$rows.Add($r)
        $when=$when.AddMinutes(10)
    }
    $store.Save($rows)
    $script:rootId=$rows[0].MessageId
    if($liveTransport){$script:api=[G3Api]::new();$api.Live=$true;$config=$online}
    else {
        $script:api=[EverydayVoiceProbe]::new();$api.Mode=$mode
        $config=[WhaleChat.ModelSettings]::new().Change('https://fixture.invalid','fixture',$null,$false)
        $config.GetType().GetProperty('Enabled').GetSetMethod($true).Invoke($config,@($true))|Out-Null
    }
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
    $chat.GetType().GetField('settings',$flags).SetValue($chat,$config)
}
function Wait-Turn {
    $watch=[Diagnostics.Stopwatch]::StartNew()
    while($chat.GetType().GetField('request',$flags).GetValue($chat) -and $watch.Elapsed.TotalSeconds -lt 35){Start-Sleep -Milliseconds 40;Pump}
}
function Wording-Route($response,$answer) {
    if(!$response -or [string]::IsNullOrEmpty($response.reply)){return 'local'}
    if($response.reply -ceq $answer){return 'provider'}
    if($answer -ceq ('上回你说「'+$response.before+'」。这次你说「'+$response.now+'」。')){return 'verified-excerpts'}
    if($answer -and $response.reply.StartsWith($answer,[StringComparison]::Ordinal) -and $answer -match '[。！!.]$' -and $answer.Contains($response.before) -and $answer.Contains($response.now)){return 'verified-first-sentence'}
    return 'local'
}
function Probe($case,$mode,$sample=$null) {
    Open-Probe $case $mode
    try{
        $expected='上回你说'+$case.before+'，这次'+$case.detail+'，我听着呢。'
        $suggested=switch($mode){
            'invented' {$expected.TrimEnd('。')+'，我替你买好了台灯。'}
            'invented-tail' {$expected+'我替你买好了台灯。'}
            'one-anchor' {'上次你说「'+$case.before+'」。我替你买好了台灯，今天「'+$case.detail+'」。'}
            default {$expected}
        }
        if(!$liveTransport){
            $quote=if($mode -eq 'misquoted'){'已经完成了'}else{$case.detail}
            $before=if($mode -eq 'negative'){'进去，工具先收了'}else{$case.before}
            $bodyData=if($sample){@{before=$sample.before;now=$sample.now;reply=$sample.providerReply}}else{@{before=$before;now=$quote;reply=$suggested}}
            $api.Raw=$bodyData|ConvertTo-Json -Compress
        }
        Say $case.now $false
        if($mode -eq 'wait'){
            Verify ($case.name+' 取消前请求已发起') ($api.Calls -eq 1 -and $null -ne $api.Pending)
            Click $w 'CancelRequest';Pump
            if($api.Pending){$api.Pending.SetResult($expected)};Wait-Turn
            Verify ($case.name+' 取消后的迟到回答没有提交') (@($store.Load()|Where-Object Text -ceq $case.now).Count -eq 0)
            return
        }
        Wait-Turn
        $saved=$store.Load();$u=$saved[-2];$answer=$saved[-1].Text
        $label=$case.name+' '+$mode
        Verify ($label+' 只请求一次') ($api.Calls -eq 1)
        Verify ($label+' 正常入口保存到同一件事') ($u.Text -ceq $case.now -and $u.Everyday.Action -in @('update','finish') -and $u.Everyday.Sources -contains ($rootId+'@input'))
        $body=if($api.Body){$api.Body|ConvertFrom-Json}
        $evidence=if($body.messages.Count -eq 2){$body.messages[1].content|ConvertFrom-Json}
        Verify ($label+' 请求只含一个固定身份和选中的两段原文') ($body.messages.Count -eq 2 -and $body.messages[0].role -eq 'system' -and $body.messages[1].role -eq 'user' -and $evidence.earlier -ceq $case.old -and $evidence.current -ceq $case.now -and @($evidence.PSObject.Properties).Count -eq 2 -and $api.Body -notmatch $canary)
        if($sample){
            $response=$api.Raw|ConvertFrom-Json
            $route=Wording-Route $response $answer
            $outcomes.Add([ordered]@{case=$case.name;transport='recorded';networkCalls=0;wording=$route;reply=$answer;providerReply=$response.reply;before=$response.before;now=$response.now})
            $grounded=$case.old.Contains($sample.before) -and $case.now.Contains($sample.now) -and $answer.Contains($sample.before) -and $answer.Contains($sample.now)
            Verify ($label+' 已采用的模型措辞能追溯到新旧原话') ($route -eq 'local' -or $grounded)
        }elseif($liveTransport){
            $response=try{if($api.LiveContent){$api.LiveContent|ConvertFrom-Json}}catch{$null}
            $route=Wording-Route $response $answer
            $outcomes.Add([ordered]@{case=$case.name;calls=$api.Calls;received=![string]::IsNullOrEmpty($api.LiveContent);wording=$route;inputTokens=$api.InputTokens;outputTokens=$api.OutputTokens;reply=$answer;providerReply=$response.reply;before=$response.before;now=$response.now})
        }else{
            Verify ($label+' 传输适配器未收到历史列表') ($api.HistoryCount -eq 0)
            $route=if($mode -eq 'error'){'local'}else{Wording-Route ($api.Raw|ConvertFrom-Json) $answer}
            $outcomes.Add([ordered]@{case=$case.name;fixture=$mode;wording=$route;reply=$answer})
            if($mode -eq 'valid'){Verify ($label+' 展示通过检查的服务商措辞') ($answer -ceq $expected)}
            elseif($mode -eq 'invented-tail'){
                Verify ($label+' 保留首个完整的双证据句并丢弃添写的结果') ($answer -ceq $expected)
            }elseif($mode -in @('invented','one-anchor')){
                Verify ($label+' 只用两个核实过的原文片段重组') ($answer -ceq ('上回你说「'+$case.before+'」。这次你说「'+$case.detail+'」。'))
            }else{
                Verify ($label+' 采用原本的本地回复') ($answer -cne $expected -and $answer -cne ('上回你说「'+$case.before+'」。这次你说「'+$case.detail+'」。') -and $answer -notmatch '替你买|模拟服务商失败|已经完成了' -and $answer.Contains($case.before))
            }
        }
    }finally{$w.Close()}
}
if($ReplayFile){
    foreach($sample in $record.outcomes){
        $match=@($cases|Where-Object name -ceq $sample.case)
        if($match.Count -ne 1 -or !$sample.received -or !$sample.providerReply -or !$sample.before -or !$sample.now){throw '该合成样本缺少原始回包字段或对应的对话夹具。'}
        Probe $match[0] 'recorded' $sample
    }
}elseif($liveTransport){foreach($c in $cases){Probe $c 'live'}}
else{foreach($c in $cases){Probe $c 'valid'};foreach($mode in 'invented','invented-tail','one-anchor','negative','misquoted','error','wait'){Probe $cases[0] $mode}}
$pass=@($checks|Where-Object passed).Count
$report=[ordered]@{binary=(Get-FileHash -LiteralPath $verifiedBinary).Hash;mode=if($ReplayFile){'recorded-response-wpf'}elseif($liveTransport){'live-synthetic'}else{'captured-local'};passed=$pass;total=$checks.Count;checks=$checks;outcomes=$outcomes}
$counts=[ordered]@{}
foreach($route in 'provider','verified-first-sentence','verified-excerpts','local'){$counts[$route]=@($outcomes|Where-Object {$_.wording -eq $route}).Count}
$report.wordingCounts=$counts
if($ReplayFile){$report.sourceBinary=$record.binary;$report.sourceReportSha256=(Get-FileHash -LiteralPath $recordFile).Hash;$report.sourceReport=[IO.Path]::GetFileName($recordFile);$report.networkCalls=0}
if($ReportPath){$report|ConvertTo-Json -Depth 7|Set-Content -Encoding UTF8 -LiteralPath $ReportPath}
Write-Output ("$pass/"+$checks.Count+' checks passed')
if($pass -ne $checks.Count){throw '日常措辞专项未通过。'}
