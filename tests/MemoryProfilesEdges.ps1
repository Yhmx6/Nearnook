param([string]$Binary='build/WhaleChat.PowerShell.dll')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent;$bin=(Resolve-Path (Join-Path $root $Binary)).Path
$dir=Join-Path $root ('build/memory-profile-edges-'+[guid]::NewGuid().ToString('N'));$null=[IO.Directory]::CreateDirectory($dir)
$lib=Join-Path $dir 'WhaleChat.dll';Copy-Item $bin $lib
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$null=[Reflection.Assembly]::LoadFrom($lib)
Add-Type -ReferencedAssemblies $lib,System.Core -TypeDefinition @'
using System;using System.Linq;using System.Threading;using System.Threading.Tasks;using WhaleChat;
public class DelayedArchiveVectors:ILocalVectors {
 public bool Installed{get{return true;}}
 public bool Delay;
 public TaskCompletionSource<float[][]> Pending=new TaskCompletionSource<float[][]>();
 public float[][] Batch;
 public Task<float[][]> Encode(string[] input,CancellationToken token){
  var output=input.Select(s=>{var v=new float[1024];v[0]=1;return v;}).ToArray();
  if(Delay){Delay=false;Batch=output;return Pending.Task;}
  return Task.FromResult(output);
 }
 public void Dispose(){}
}
'@
$checks=[Collections.Generic.List[string]]::new()
function Check($ok,$name){if(!$ok){throw $name};$checks.Add($name);Write-Host "PASS $name"}
function Fact($title,$note,$age){$m=[WhaleChat.Message]::new($true,'合成记录');$m.When=[datetime]::UtcNow.AddDays(-$age);$m.MemoryDate=$m.When.ToString('yyyy-MM-dd');$m.MemoryTier='long';$m.MemoryName=$title;$m.MemoryNote=$note;return $m}
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
$rows=$store.Load();$one=Fact '旧罗盘' '收在柳条筐里' 33;$rows.Add($one);$store.Save($rows)
$v=[DelayedArchiveVectors]::new();$v.Delay=$true;$index=[WhaleChat.SemanticRecall]::new($dir,$v);$cancel=[Threading.CancellationToken]::None
try{
 $pending=$index.Search($store.Load(),'上次收在哪里',$cancel,$true)
 Check (!$pending.IsCompleted -and $v.Batch.Length -eq 1) '确实有一个旧版本的编码请求在途'
 $one=$store.Load()[0];$store.ReviseMemory('drop-compass',$one.MemoryId,$one.Revision,'',$true,$false)
 $v.Pending.SetResult($v.Batch);$hits=$pending.GetAwaiter().GetResult()
 $cache=Join-Path $dir 'qwen-06b-q8-v1-index'
 Check (!$hits.Count -and @([IO.Directory]::GetFiles($dir,'*.qv','AllDirectories')).Count -eq 0) '另一会话删除之后晚到向量不能重建索引或返回旧事实'
 $rows=$store.Load();$book=Fact '手抄本' '蓝布封面' 20;$rows.Add($book);$store.Save($rows);$null=$index.Search($store.Load(),'之前的封面',$cancel,$true).GetAwaiter().GetResult()
 Check (@([IO.Directory]::GetFiles($cache,'*.qv')).Count -eq 1) '有效记忆仍可建立向量索引'
 $draft=$store.Load();$futurePage=Fact '线装画本' '暖灰纸张' 9;$futurePage.MemoryTier='recent';$draft.Add($futurePage);$store.Save($draft)
 $candidate=$store.Load();$promoted=$candidate[-1];$promoted.MemoryTier='long'
 $hits=$index.Search($candidate,'线装画本',$cancel).GetAwaiter().GetResult()
 Check (@($hits|Where-Object MemoryName -eq '线装画本').Count -eq 1) '跨日刚晋升的长记忆可在同一轮被提起'
 $first=$store.Load()|Where-Object MemoryName -eq '手抄本';$store.ReviseMemory('replace-cover',$first.MemoryId,$first.Revision,'黑布封面',$false,$false)
 Check (@([IO.Directory]::GetFiles($cache,'*.qv')).Count -eq 0) '仅从存档入口更正也会清除旧向量'
}finally{$index.Dispose()}
$expired=Fact '长笛' '过期笛盒' 180;$forever=Fact '纪念册' '蝶形压花' 310;$forever.MemoryTier='permanent'
$rows=$store.Load();$rows.Add($expired);$rows.Add($forever)
$text=[WhaleChat.MemoryCycle].GetMethod('Recall',[Reflection.BindingFlags]'NonPublic,Static')
Check (@($text.Invoke($null,@($rows,'长笛'))|Where-Object {$_}).Count -eq 0) '未进行每日整理时纯文本也不会在第180天召回已淡化记忆'
Check (@($text.Invoke($null,@($rows,'纪念册'))|Where-Object MemoryName -eq '纪念册').Count -eq 1) '同龄永久事实仍可召回'
$payload=[WhaleChat.ChatApi].GetMethod('Payload',[Reflection.BindingFlags]'NonPublic,Static')
$settings=[WhaleChat.ModelSettings]::new();$guard=[WhaleChat.ModelSettings].GetProperty('MissingRecallEvidence',[Reflection.BindingFlags]'NonPublic,Instance')
$recent=[Collections.Generic.List[WhaleChat.Message]]::new();$recent.Add([WhaleChat.Message]::new($true,'我的收音机换了保险丝。'));$recent.Add([WhaleChat.Message]::new($false,'记下了。'))
$null=$payload.Invoke($null,@($settings,'我的收音机最后换的是什么零件？',$recent,$true))
Check (!$guard.GetValue($settings,$null)) '近期的有效原话足以回答，流式入口也不会误报缺依据'
$recent.Clear();$recent.Add([WhaleChat.Message]::new($true,'我的收音机最后换的是什么零件？'));$recent.Add([WhaleChat.Message]::new($false,'我不清楚。'))
$null=$payload.Invoke($null,@($settings,'我的收音机最后换的是什么零件？',$recent,$true))
Check ($guard.GetValue($settings,$null)) '重复一遍问题不会成为答案证据，流式模式同样保留拒答'
$folder=Join-Path $dir 'desktop';$s=[WhaleChat.ChatStore]::new((Join-Path $folder 'conversation.json'))
$rows=$s.Load();$a=Fact '蓝晒底片' '藏在书架顶层' 20;$b=Fact '折页' '藏在铁盒旁' 20
$rows.Add($a);$rows.Add($b);$s.Save($rows)
$w=$null
try{
 $chat=[WhaleChat.ChatWindow]::new($s,[WhaleChat.LocalDemo]::new());$w=$chat.View;$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
 $w.FindName('Draft').Text='回忆往事：蓝晒底片';$w.FindName('Send').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
 $until=[datetime]::UtcNow.AddSeconds(50)
 do{$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$r=$s.Load();if($r.Count -ge 4){break};Start-Sleep -Milliseconds 25}while([datetime]::UtcNow -lt $until)
 $answer=$r[-1];$a=$r[0];$b=$r[1]
 Check ($answer.Text.Contains('书架顶层') -and $answer.ContextSources -contains [WhaleChat.IdentityLedger]::MemoryReference($a) -and $answer.ContextSources -notcontains [WhaleChat.IdentityLedger]::MemoryReference($b)) '桌面回忆回答只引用实际采用的归档'
 $s.ReviseMemory('unrelated',$b.MemoryId,$b.Revision,'',$true,$false)
 Check (!($s.Load()|Where-Object MessageId -eq $answer.MessageId).ContextBlocked) '撤回无关折页后仍保留蓝晒的回答'
 $s.ReviseMemory('actual',$a.MemoryId,$a.Revision,'',$true,$false)
 Check (($s.Load()|Where-Object MessageId -eq $answer.MessageId).ContextBlocked) '撤回蓝晒来源后派生回答退出上下文'
}finally{if($w){$w.Close()}}
$s=[WhaleChat.ChatStore]::new((Join-Path $dir 'portraits/conversation.json'));$rows=$s.Load()
foreach($event in @(@('misunderstood','你误会我了',4),@('repair','我们和好吧',2),@('advice','之后我想听你的建议',1),@('listen-always','这条已撤回的印象不该显示',1))){
 $m=[WhaleChat.Message]::new($true,$event[1]);$m.Scene=$event[0];$m.When=[datetime]::UtcNow.AddDays(-$event[2]);$m.ContextBlocked=$event[0] -eq 'listen-always';$rows.Add($m)
}
$s.Save($rows);$chat=[WhaleChat.ChatWindow]::new($s,[WhaleChat.LocalDemo]::new());$w=$chat.View
try{
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.Show()
 foreach($control in 'ConsoleOpen','NearToggle'){$w.FindName($control).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
 $near=$chat.GetType().GetField('near','NonPublic,Instance').GetValue($chat)
 $panel=$near.GetType().GetProperty('View',[Reflection.BindingFlags]'NonPublic,Instance').GetValue($near,$null)
 $proof=$panel.FindName('RelationSources').Text
 Check ($panel.FindName('Relation').Text.Contains('谈开') -and $proof.Contains('你误会我了') -and $proof.Contains('我们和好吧')) '真实角色面板的关系判断带有两条原话和日期'
 Check ($panel.FindName('Impression').Text.Contains('建议') -and $panel.FindName('ImpressionSource').Text.Contains('我想听你的建议') -and !$panel.FindName('ImpressionSource').Text.Contains('已撤回')) '用户画像的当前表述和出处同步，已屏蔽原话不会出现在面板'
}finally{$w.Close()}
[ordered]@{binary=(Get-FileHash $bin).Hash;checks=$checks.ToArray()}|ConvertTo-Json -Depth 4|Set-Content -Encoding UTF8 (Join-Path $root 'build/MemoryProfiles-Edges.json')
