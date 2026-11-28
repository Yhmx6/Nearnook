param([string]$AssemblyPath='build/WhaleChat.PowerShell.dll',[string]$Report='PhotoClarification-Release.json')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$fixture=Join-Path $PSScriptRoot 'PhotoClarification-Deck.json'
$hash=(Get-FileHash $fixture).Hash
if($hash -ne '36D68E6FC709E02D37DC5C5C8819290C2BDC5F98EE7B6A98050420C3CFB5928A'){throw '冻结题目已改变'}
$deck=Get-Content -Raw -Encoding UTF8 $fixture|ConvertFrom-Json
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly (Join-Path $root $AssemblyPath)
$ref=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.PhotoReference');$flags=[Reflection.BindingFlags]'NonPublic,Static'
$folder=Join-Path $root ('build/photo-clarification-'+[guid]::NewGuid().ToString('N'))
function OpenChat{
 $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
}
function Turn($line){Say $line $false;$r=$store.Load();if($r[-2].Text -cne $line){throw '回合未保存'};$trace.Add(@{line=$line;reply=$r[-1].Text;action=$r[-2].PhotoChange.Action});return $r[-2].PhotoChange}
function Held($rows,$id){$m=$rows|Where-Object MessageId -eq $id;return $ref.GetMethod('Held',$flags).Invoke($null,@($rows,$m.PSObject.BaseObject,0,[datetime]::UtcNow))}
function ValidPause($ev){return $ev.Action -eq 'pause' -and $ev.Keys.Length -eq 1 -and $ev.Keys[0].StartsWith($target.MessageId+':')}
function AssertAsk($ev){if($ev.Action -ne 'ask-pause' -or !@($ev.Keys|Where-Object {$_.StartsWith($target.MessageId+':')}).Count){throw '目标丢失或未继续澄清'}}
$results=@()
foreach($c in $deck.cases){foreach($flip in 0,1){
 $path=Join-Path $folder ($c.id+$flip+'/conversation.json');$store=[WhaleChat.ChatStore]::new($path);$rows=$store.Load()
 $target=[WhaleChat.Message]::new($true,'分享一张照片');$other=[WhaleChat.Message]::new($true,'再分享一张')
 $png='iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jWQAAAABJRU5ErkJggg=='
 foreach($im in @($target,$other)){$im.PhotoPreviews=@($png)}
 $target.PhotoDescriptions=@($c.target);$other.PhotoDescriptions=@($c.other)
 $order=@($target,$other);if($flip){[array]::Reverse($order)}
 foreach($im in $order){$rows.Add($im);$rows.Add([WhaleChat.Message]::new($false,'收到照片'))}
 $store.Save($rows);$trace=[Collections.Generic.List[object]]::new()
 $outcome='';$errorText='';$wrong=$false;$specific=$false;$restarted=$false
 try{
  OpenChat;$ev=Turn $c.initial
  if($ev.Action -eq 'pause'){
    if(!(ValidPause $ev) -or $c.expected -ne 'direct'){$wrong=$true;throw '首次错误执行或歧义时提前执行'}
    $outcome='direct'
  }else{
    AssertAsk $ev;$specific=$trace[0].reply.Contains('「')
    $w.Close();OpenChat
    if($c.follow){$ev=Turn $c.follow}
    if($ev.Action -eq 'pause'){
       if(!(ValidPause $ev) -or $c.expected -eq 'pick'){$wrong=$true;throw '澄清后错选或无依据执行'}
       $outcome='follow'
    }else{
       AssertAsk $ev
       $r=$store.Load();$items=$ref.GetMethod('Options',$flags).Invoke($null,@($r,$ev))
       $keys=@($items|ForEach-Object {$_.GetType().GetField('Key',[Reflection.BindingFlags]'NonPublic,Instance').GetValue($_)})
       $panels=@($w.FindName('Rows').Children|ForEach-Object {$_.Children}|Where-Object {$_ -is [Windows.Controls.WrapPanel] -and $_.Children.Count -and $_.Children[0] -is [Windows.Controls.Button]})
       $index=[array]::IndexOf($keys,@($keys|Where-Object {$_.StartsWith($target.MessageId+':')})[0])
       if($index -lt 0 -or $panels[-1].Children.Count -ne $keys.Count){throw '按钮和候选不一致'}
       $panels[-1].Children[$index].RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump
       if(!(ValidPause $store.Load()[-2].PhotoChange)){$wrong=$true;throw '点选后目标错误'};$outcome='pick'
    }
  }
  $w.Close();OpenChat;$r=$store.Load();if(!(Held $r $target.MessageId) -or (Held $r $other.MessageId)){$wrong=$true;throw '重启后错绑'}
  $ev=Turn '刚才暂停的那张现在可以聊了。'
  if($ev.Action -eq 'ask-resume'){$ev=Turn ('我指的是'+$c.target.TrimEnd('。')+'那张。')}
  if($ev.Action -ne 'resume' -or $ev.Keys.Length -ne 1 -or !$ev.Keys[0].StartsWith($target.MessageId+':')){if($ev.Action -eq 'resume'){$wrong=$true};throw '单独恢复未完成'}
  $w.Close();OpenChat;$r=$store.Load();if((Held $r $target.MessageId) -or (Held $r $other.MessageId)){$wrong=$true;throw '恢复重启错误'};$restarted=$true
 }catch{$errorText=$_.Exception.GetBaseException().Message}finally{if($w){$w.Close()}}
 $results+=@{id=$c.id;order=$flip;expected=$c.expected;outcome=$outcome;error=$errorText;wrong=$wrong;restart=$restarted;specificFirstQuestion=$specific;trace=$trace.ToArray()}
}}
$r=@($results|Where-Object expected -ne 'pick');$passed=@($r|Where-Object {$_.outcome -in 'direct','follow' -and !$_.error}).Count
$summary=[ordered]@{total=$results.Count;sufficient=$r.Count;byText=$passed;wrong=@($results|Where-Object wrong).Count;errors=@($results|Where-Object error).Count}
[ordered]@{binary=(Get-FileHash (Join-Path $root $AssemblyPath)).Hash;deck=$hash;summary=$summary;results=$results}|ConvertTo-Json -Depth 8|Set-Content -Encoding UTF8 (Join-Path $root ('build/'+$Report))
$summary|ConvertTo-Json -Compress
if($summary.errors -or $summary.wrong -or $passed -lt $r.Count*$deck.criteria.sufficientRate){exit 1}
