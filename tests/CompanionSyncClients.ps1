param([string]$EvidenceDirectory='D:\WhaleChat\build\v34')
$ErrorActionPreference='Stop';$root=Split-Path $PSScriptRoot -Parent;$ev=$EvidenceDirectory
$env:TEMP=Join-Path $ev 't';$env:TMP=$env:TEMP;$env:WHALECHAT_TEST_ROOT=$ev;$env:WHALECHAT_QWEN_ROOT=Join-Path $env:TEMP 'q';$env:WHALECHAT_QWEN_DIR=$env:WHALECHAT_QWEN_ROOT
[void][IO.Directory]::CreateDirectory($env:TEMP)
Add-Type -AssemblyName PresentationFramework,System.Net.Http
$asm=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.Fixture.dll'))
Add-Type -ReferencedAssemblies System.Net.Http -TypeDefinition @'
using System;using System.Net.Http;using System.Text;using System.Threading.Tasks;
public class SyncHttpReply{public int Code;public string Text;}
public static class SyncHttp {
 public static async Task<SyncHttpReply> Send(string url,string token,string body,string origin){
  using(var client=new HttpClient(new HttpClientHandler{UseProxy=false})){client.Timeout=TimeSpan.FromSeconds(20);
   var request=new HttpRequestMessage(string.IsNullOrEmpty(body)?HttpMethod.Get:HttpMethod.Post,url);
   if(token!=null)request.Headers.TryAddWithoutValidation("Authorization","Bearer "+token);
   if(!string.IsNullOrEmpty(origin))request.Headers.TryAddWithoutValidation("Origin",origin);
   if(!string.IsNullOrEmpty(body))request.Content=new StringContent(body,Encoding.UTF8,"application/json");
   var r=await client.SendAsync(request).ConfigureAwait(false);return new SyncHttpReply{Code=(int)r.StatusCode,Text=await r.Content.ReadAsStringAsync().ConfigureAwait(false)};
  }
 }
}
'@
$checks=[Collections.Generic.List[string]]::new();$flags=[Reflection.BindingFlags]'Instance,NonPublic'
function Check($ok,$name){if(!$ok){throw "FAIL $name"};$checks.Add($name);Write-Host "PASS $name"}
function Pump {$view.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)}
function Await($task){$deadline=[datetime]::UtcNow.AddSeconds(25);while(!$task.IsCompleted){Pump;Start-Sleep -Milliseconds 10;if([datetime]::UtcNow -gt $deadline){throw 'HTTP timeout'}};return $task.GetAwaiter().GetResult()}
function Request($route,$body=$null,$auth=$server.Token,$origin=$null){$json=if($null -eq $body){$null}else{$body|ConvertTo-Json -Compress};return Await ([SyncHttp]::Send("http://127.0.0.1:$($server.Port)$route",$auth,$json,$origin))}
function State {return (Request '/api/companion/state').Text|ConvertFrom-Json}
function StartHost {
 $script:controller=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$script:view=$controller.View;$view.ShowInTaskbar=$false;$view.Show();Pump
 $script:session=$controller.GetType().GetField('session',$flags).GetValue($controller)
 $panel=$view.FindName('QwenStatus').Parent;$script:enable=@($panel.Children|Where-Object {$_.Content -eq '开启双端接续'})[0]
 Check ($null -eq $controller.GetType().GetField('companionSync',$flags).GetValue($controller)) '启动默认关闭且未监听'
 $enable.IsChecked=$true;Pump;$script:server=$controller.GetType().GetField('companionSync',$flags).GetValue($controller)
 Check ($server -and !$server.Lan -and $server.Token.Length -eq 43) '显式开启后仅 loopback 256bit 配对'
}
$archive=Join-Path $ev ('c'+[guid]::NewGuid().ToString('N').Substring(0,8));$store=[WhaleChat.ChatStore]::new((Join-Path $archive 'conversation.json'))
$rows=[Collections.Generic.List[WhaleChat.Message]]::new();$rows.Add([WhaleChat.Message]::new($true,'你好'));$rows.Add([WhaleChat.Message]::new($false,'我们接着聊。'));$store.Save($rows)
try {
 StartHost
 Check ((Request '/api/companion/state' $null '').Code -eq 401) '无令牌不能读取私有会话'
 Check ((Request '/api/companion/state' $null 'invalid-token').Code -eq 401) '错误令牌不能读取会话'
 Check ((Request '/api/companion/state' $null $server.Token 'https://evil.example').Code -eq 403) '拒绝跨源请求'
 Check ((Request '/companion' $null '').Text.Contains('双端接续')) '配对网页可打开且不内嵌会话'
 $initial=State;Check ($initial.messages.Count -eq 2) '两客户端读取同一会话'
 Check ((Request '/api/companion/turn' @{expectedVersion=$initial.version;text='缺少编号'}).Code -eq 400) '发言必须携带请求编号'
 Check ((Request '/api/companion/turn' @{clientRequestId='too-long';expectedVersion=$initial.version;text=('字'*4001)}).Code -eq 400) '正文长度边界拒绝且不登记'
 $invalid=Await ([SyncHttp]::Send("http://127.0.0.1:$($server.Port)/api/companion/turn",$server.Token,'{bad',$null));Check ($invalid.Code -eq 400) '畸形 JSON 不触发写入'
 Check ((State).version -eq $initial.version) '无效请求不推进状态版本'
 $one=@{clientRequestId='client-a-1';expectedVersion=$initial.version;text='记进日记：v34 两端同看海潮。'}
 $reply=Request '/api/companion/turn' $one;$receipt=$reply.Text|ConvertFrom-Json
 Check ($reply.Code -eq 200 -and $receipt.state -eq 'completed') '客户端 A 经真实桌面回复管线完成'
 Check ((State).version -ne $initial.version) '提交更新持久状态版本'
 $hash=(Get-FileHash (Join-Path $archive 'conversation.json')).Hash
 $retry=Request '/api/companion/turn' $one;Check (($retry.Text|ConvertFrom-Json).reply -eq $receipt.reply) '离线重试返回同一公开回复'
 Check ((Get-FileHash (Join-Path $archive 'conversation.json')).Hash -eq $hash) '重试不重复写入对话、记忆、日记或回访'
 Check (@($store.Load()|Where-Object SyncRequestId -eq 'client-a-1').Count -eq 1) '重试没有重复发言或日记来源'
 $two=@{clientRequestId='client-b-stale';expectedVersion=$initial.version;text='记进日记：旧版本不应写入。'}
 Check ((Request '/api/companion/turn' $two).Code -eq 409) '客户端 B 旧版本冲突'
 $bad=@{clientRequestId='client-a-1';expectedVersion=$initial.version;text='同编号另一句'};Check ((Request '/api/companion/turn' $bad).Code -eq 409) '相同编号不同正文冲突'
 $two.expectedVersion=(State).version;$two.clientRequestId='client-b-2';$two.text='记进日记：v34 手机接着记一笔。'
 $body=$two|ConvertTo-Json -Compress;$url="http://127.0.0.1:$($server.Port)/api/companion/turn"
 $a=[SyncHttp]::Send($url,$server.Token,$body,$null);$b=[SyncHttp]::Send($url,$server.Token,$body,$null);$ra=Await $a;$rb=Await $b
 Check ($ra.Code -in 200,202 -and $rb.Code -in 200,202 -and @($store.Load()|Where-Object SyncRequestId -eq 'client-b-2').Count -eq 1) '双客户端并发同编号只提交一次'
 $stamp=(State).version;Check (((Request ('/api/companion/state?sinceVersion='+[uri]::EscapeDataString($stamp))).Text|ConvertFrom-Json).unchanged) 'sinceVersion 未变时返回空增量'
 Check ((Request '/api/companion/device-ack' @{actionId='wish';outcome='completed';receiptId='r';detail='完成'}).Code -eq 404) '未登记愿望不能冒充外设执行'
 $source=($store.Load()|Where-Object SyncRequestId -eq 'client-a-1').MessageId;$session.RegisterSyncDevice('lamp-1',$source,'测试执行器请求灯光')
 Check ((Request '/api/companion/device-ack' @{actionId='lamp-1';outcome='completed'}).Code -eq 400) '缺少真实回执仍待确认'
 Check (($store.Load()|Where-Object {$_.SyncDevice.Id -eq 'lamp-1'}).SyncDevice.State -eq 'pending') '缺回执不改变设备状态'
 $ack=@{actionId='lamp-1';receiptId='device-receipt-1';outcome='completed';detail='测试驱动确认灯光已亮'}
 Check ((Request '/api/companion/device-ack' $ack).Code -eq 200) '登记操作接受明确回执'
 $stamp=(State).version;Check ((Request '/api/companion/device-ack' $ack).Code -eq 200 -and (State).version -eq $stamp) '重复设备回执幂等'
 $draft=$view.FindName('Draft');$draft.Text='本机正在打字';$new=@{clientRequestId='busy';expectedVersion=(State).version;text='远端发言'};Check ((Request '/api/companion/turn' $new).Code -eq 409 -and $draft.Text -eq '本机正在打字') '远端不抢占桌面草稿';$draft.Clear()
 $locked=@{clientRequestId='write-lock';expectedVersion=(State).version;text='记进日记：写入失败后安全重试。'}
 $handle=[IO.File]::Open((Join-Path $archive 'conversation.json'),'Open','Read','Read')
 try{Check ((Request '/api/companion/turn' $locked).Code -eq 500) '存档锁定时不伪造成功回执'}finally{$handle.Dispose()}
 Check (@($store.Load()|Where-Object {$_.SyncRequest.Id -eq 'write-lock'}).Count -eq 0) '登记失败不留下半条请求'
 Check (((Request '/api/companion/turn' $locked).Text|ConvertFrom-Json).state -eq 'completed') '释放文件锁后同编号可安全提交'
 $pending=[WhaleChat.SyncTurn]::new();$pending.clientRequestId='crash';$pending.expectedVersion=$session.SyncVersion;$pending.text='退出时尚未回复';$null=$session.ReserveSyncTurn($pending)
 $oldToken=$server.Token;$view.Close();StartHost
 Check ($server.Token -ne $oldToken) '重启服务轮换配对令牌'
 Check ((Request '/api/companion/state' $null $oldToken).Code -eq 401) '旧令牌失效'
 $replay=Request '/api/companion/turn' $one;Check (($replay.Text|ConvertFrom-Json).reply -eq $receipt.reply -and @($store.Load()|Where-Object SyncRequestId -eq 'client-a-1').Count -eq 1) '重启后离线重试仍返回唯一原回复'
 $crash=Request '/api/companion/turn' @{clientRequestId='crash';expectedVersion=$pending.expectedVersion;text=$pending.text};Check (($crash.Text|ConvertFrom-Json).state -eq 'interrupted' -and @($store.Load()|Where-Object SyncRequestId -eq 'crash').Count -eq 0) '崩溃中断请求不自动重发'
 $enable.IsChecked=$false;Check ($null -eq $controller.GetType().GetField('companionSync',$flags).GetValue($controller)) '关闭立即撤销监听与配对'
 [ordered]@{passed=$true;checks=$checks;archive=$archive;boundary='Two loopback HTTP clients through actual ChatWindow/CompanionSession. Device receipt is simulated executor evidence, not physical hardware.'}|ConvertTo-Json -Depth 5|Set-Content -Encoding UTF8 "$ev/sync-clients.json"
}finally{if($view){$view.Close()}}
