param([switch]$LiveCatalog,[switch]$Continuation,[switch]$OpenCatalog)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$release=Join-Path $root 'build/WhaleChat.PowerShell.dll'
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $release
$asm=[WhaleChat.ChatStore].Assembly;$f=[Reflection.BindingFlags]'Instance,NonPublic';$st=[Reflection.BindingFlags]'Static,NonPublic'
$books=$asm.GetType('WhaleChat.ReadingBook').GetField('Shelf',$st).GetValue($null)
$path=Join-Path $root ('build/discovery-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $path 'conversation.json'))
$card=[WhaleChat.WhalePersona]::Apply([WhaleChat.CompanionProfiles]::Read($store.CardPath))
$card.Interests=$card.Self='我喜欢读书，也想知道故事里的人为什么改主意。'
if($OpenCatalog){$card.Self=$card.Interests="我喜欢阅读古典文学与山水，不爱徐霞客。"}
$null=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$card,$card.ProfileRevisionId,'test')
$checks=[Collections.Generic.List[string]]::new()
function Check($ok,$msg){if(!$ok){throw $msg};$checks.Add($msg)}
function Fld($o,$k){$o.GetType().GetField($k,$f).GetValue($o)}
$start=[datetime]::UtcNow.Date.AddDays(-12).AddHours(6)
$rows=$store.Load();$i=0
$anchorBook=if($OpenCatalog){'pool-classic-v1'}elseif($LiveCatalog -and !$Continuation){'bell-classic-v1'}else{'world-windmills-v1'}
$ordered=@($books|Where-Object {(Fld $_ Id) -notin @('stall-v1',$anchorBook)})+@($books|Where-Object {(Fld $_ Id) -eq $anchorBook})
foreach($b in $ordered){
 $id=Fld $b Id;$parts=Fld $b Parts
 for($k=0;$k -lt $parts.Count;$k++){
  $m=[WhaleChat.Message]::new($true,'');$m.ConsoleEvent=$true;$m.Owner='character';$m.When=$start.AddDays(-120+$i);$i++
  $m.DecisionId='read:'+$id+':'+$k;$m.DecisionKind='ReadingPage';$m.DecisionOutcome='committed'
  $m.Reading=[WhaleChat.ReadingPage]::new();$m.Reading.Book=$id;$m.Reading.Part=$k;$m.Reading.Quote=Fld $parts[$k] Quote;$m.Reading.Feeling=Fld $parts[$k] ClueNote;$rows.Add($m)
 }
}
$rows[-1].When=$start;$store.Save($rows);$anchor=$rows[-1];$oldIds=@($rows|% {$_.Reading.Book}|Select-Object -Unique)
Check ($oldIds.Count -eq $books.Count-1 -and $anchor.Reading.Book -eq $anchorBook) '只剩一本未读，未指定新书名'
Add-Type -ReferencedAssemblies System.Core,System.Web.Extensions -TypeDefinition @'
using System;
using System.Threading;
using System.Web.Script.Serialization;
public static class BookTestSource {
 public static int Requests; public static bool Offline,OnlyIndex;
 public static string Read(string url,CancellationToken t){
  Interlocked.Increment(ref Requests);if(Offline)throw new System.Net.WebException("offline");
  var j=new JavaScriptSerializer();
  if(url.Contains("action=query"))return j.Serialize(new {query=new {search=new[]{
   new {pageid=10,title="El ingenioso hidalgo Don Quijote de la Mancha (1608)/Capitulo IX",snippet="Sancho y el caballero"},
   new {pageid=11,title="El ingenioso hidalgo Don Quijote de la Mancha (1608)/Capitulo X",snippet="Capitulo siguiente"}}}});
  int id=url.EndsWith("=10")?10:11;
  return j.Serialize(new {parse=new {pageid=id,title="El ingenioso hidalgo Don Quijote de la Mancha (1608)/Capitulo "+(id==10?"IX":"X"),revid=550+id,text=OnlyIndex?"<table><tr><td>Index only</td></tr></table>":"<p>Sancho se pregunta por el camino que ha elegido su compañero esta mañana. El caballero vuelve a mirarle antes de hablar de su propia duda.</p><p>En un lugar apartado encuentran de nuevo palabras que habían recordado de otra manera. Al caer la tarde vuelven juntos por el camino.</p><p>Ya en casa vuelven sobre aquello que les sorprendió al partir. Los amigos narran el mismo viaje de maneras distintas al recordar sus pasos.</p>" }});
 }
 public static Func<string,CancellationToken,string> Garden(){return (url,t)=>{
  int id=url.EndsWith("=55")?55:56;string author=id==55?"样例甲":"样例乙";
  string text="<a title=\"Author:"+author+"\">作者</a><p>群山树木依水而生，水清见石，沿岸四望，只见溪流缓缓绕过桥下。</p><p>次日再来，才知雨过石面光洁，与昨日所见各有不同。</p>";
  return new JavaScriptSerializer().Serialize(new {parse=new {pageid=id,title="园记"+id,revid=800+id,categories=new[]{new {category="宋文"}},text=text}});
 };}
 public static Func<string,CancellationToken,string> Transport(){return Read;}
}
'@
function NewSession($offline){
 $ss=[WhaleChat.CompanionSession]::new($store,[G3Vectors]::new());$ss.Reload()
 if(!$LiveCatalog -or $offline){[BookTestSource]::Offline=$offline;$ss.GetType().GetField('BookRequest',$f).SetValue($ss,[BookTestSource]::Transport())}
 $ss.Touch($start.AddMinutes(-10));return $ss
}
$timeShift=0
$a=[WhaleChat.AttentionSnapshot]::new();$a.Foreground=$false
function Tick($ss,$t){$result=$ss.Tick($t,$a);if($result.Error){throw $result.Error};return $result}
function WaitState($ss,$day,$state){
 $watch=[Diagnostics.Stopwatch]::StartNew();$offset=0;$retried=$null
 do{$null=Tick $ss $start.AddDays($day+$script:timeShift).AddSeconds($offset);$offset+=3
  $m=$store.Load()|Where-Object Discovery|Select-Object -Last 1
  if($m.Discovery.State -eq $state){return $m}
  if($LiveCatalog -and $m.Discovery.State -eq 'unavailable' -and $state -ne 'unavailable' -and $script:timeShift -lt 2 -and $m.MessageId -ne $retried){
   $retried=$m.MessageId;$script:timeShift++;Start-Sleep -Seconds 12;$offset+=60;continue
  }
  if($m.Discovery.State -in @('unavailable','declined') -and $state -ne $m.Discovery.State){throw ($m.Discovery.State+' '+$m.Discovery.Detail)}
  Start-Sleep -Milliseconds 150
 }while($watch.Elapsed.TotalSeconds -lt 110)
 throw ('Timeout waiting for '+$state)
}
$ss=NewSession $false
try{
 $a.HasDraft=$true;$null=Tick $ss $start.AddDays(1);Check (@($store.Load()|Where-Object Discovery).Count -eq 0) '输入时不发起找书'
 $a.HasDraft=$false;$idea=WaitState $ss 1 'idea'
 Check ($idea.Discovery.Anchor -ceq $anchor.MessageId -and $idea.Discovery.Question.Contains($anchor.Reading.Quote)) '问题可追溯到真实读过的原句'
 $listed=WaitState $ss 1 'listed';Check ($listed.Discovery.Listings.Count -ge 2 -and !$listed.Discovery.Volume) '只查到目录时不会记录为已取得正文'
}finally{$ss.Dispose()}
if(!$LiveCatalog){
 $original=$store;$branch=Join-Path $path 'index-only';$null=New-Item -ItemType Directory -Path $branch
 Copy-Item -LiteralPath (Join-Path $path 'conversation.json') -Destination $branch
 Copy-Item -LiteralPath $original.CardPath -Destination $branch
 $store=[WhaleChat.ChatStore]::new((Join-Path $branch 'conversation.json'))
 [BookTestSource]::OnlyIndex=$true;$reader=NewSession $false;$other=NewSession $false
 try{
  $requests=[BookTestSource]::Requests;$null=Tick $reader $start.AddDays(2);$null=Tick $other $start.AddDays(2)
  $nothing=WaitState $reader 2 'declined';$null=Tick $other $start.AddDays(2).AddMinutes(10)
  Check (!$nothing.Discovery.Volume -and !($store.Load()|Where-Object {$_.Reading.Book -like 'ws-*'})) '目录、索引页和简介不能当作正文'
  Check (@($store.Load()|Where-Object {$_.Discovery.State -eq 'declined'}).Count -eq 1 -and [BookTestSource]::Requests-$requests -eq $listed.Discovery.Listings.Count) '两个会话只试读一批候选，只有一份最终回执'
 }finally{$reader.Dispose();$other.Dispose();[BookTestSource]::OnlyIndex=$false;$store=$original}
 $ss=NewSession $true
 try{$failure=WaitState $ss 1 'unavailable';$n=[BookTestSource]::Requests;$null=Tick $ss $start.AddDays(1).AddHours(1)
 Check ([BookTestSource]::Requests -eq $n -and !$failure.Discovery.Volume -and !($store.Load()|Where-Object {$_.Reading.Book -like 'ws-*'})) '断网失败不报已读，同日计时不反复下载'
 }finally{$ss.Dispose()}
}
$day=if($LiveCatalog){2}else{3}
$ss=NewSession $false
try{
 $saved=WaitState $ss $day 'shelved';$v=$saved.Discovery.Volume
 if($OpenCatalog){Check ($v.Author -ne '徐霞客' -and $v.Genre -eq '古典文学') '按主题找到预设作品集以外的作者及正文'}
 if($Continuation -or !$LiveCatalog){Check ($v.Title.EndsWith('/Capitulo IX')) '风车选段之后找到第九章'}
 Check ($v.Id -notin $oldIds -and $v.Sections.Length -ge 2 -and $v.Url -match '/w/index.php\?oldid=\d+$' -and @($saved.Discovery.Listings|Where-Object Preview).Count -ge 1) '比较试读后取得书架外的正文与固定版次'
 Check (!($store.Load()|Where-Object {$_.Reading.Book -eq $v.Id})) '入架时仍没有阅读进度'
}finally{$ss.Dispose()}
$ss=NewSession $true
try{
 $n=[BookTestSource]::Requests;$null=Tick $ss $start.AddDays(4+$timeShift);$null=Tick $ss $start.AddDays(4+$timeShift).AddMinutes(5)
 $r=@($store.Load()|Where-Object {$_.Reading.Book -eq $v.Id})
 Check ($r.Count -eq 1 -and $v.Sections[0].Contains($r[0].Reading.Quote)) '断网从已取得的正文读出第一段，重复触发只保存一次'
}finally{$ss.Dispose()}
$ss=NewSession $true
try{
 $null=Tick $ss $start.AddDays(5+$timeShift);$r=@($store.Load()|Where-Object {$_.Reading.Book -eq $v.Id})
 Check ($r.Count -eq 2 -and $r[1].Reading.Part -eq 1 -and $v.Sections[1].Contains($r[1].Reading.Quote) -and [BookTestSource]::Requests -eq $n) '隔天重启从同一版正文的第二段续读，无需联网'
}finally{$ss.Dispose()}
$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new());$w=$chat.View
try{
 $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowInTaskbar=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
 Say '最近在读什么书？' $false;$reply=$store.Load()[-1]
 Check ($reply.ReadingLink -ceq $r[1].MessageId -and $reply.Text.Contains($r[1].Reading.Quote)) '桌面聊天按书签回答真实读到的文字'
 Say '找新书进展怎么样？' $false;Check ($store.Load()[-1].Text.Contains($v.Title)) '聊天能解释找书进展'
}finally{$w.Close()}
if(!$LiveCatalog){
 $fixture=$store.Load();$receipt=($fixture|Where-Object {$_.Discovery.Volume}|Select-Object -Last 1).Discovery
 $receipt.Volume.Author='样例乙';$receipt.Listings[0].EligibleAuthor='样例乙';$receipt.Listings[1].EligibleAuthor='样例甲'
 $authorsMethod=$asm.GetType('WhaleChat.ReadingDiscovery').GetMethod('AuthorsToRevisit',$st)
 $set=$authorsMethod.Invoke($null,(,$fixture));Check (!$set.Contains('样例乙')) '入架和试读不算完整的作者偏好'
 foreach($j in 2..($receipt.Volume.Sections.Count-1)){
  $row=[WhaleChat.Message]::new($true,'');$row.ConsoleEvent=$true;$row.Scope='companion';$row.When=$start.AddDays(4+$j)
  $row.Reading=[WhaleChat.ReadingPage]::new();$row.Reading.Book=$receipt.Volume.Id;$row.Reading.Part=$j;$fixture.Add($row)
 }
 $set=$authorsMethod.Invoke($null,(,$fixture));Check ($set.Contains('样例乙')) '有其他作者可选且已读完的选段保留作者倾向'
 $receipt.Listings[1].EligibleAuthor=$null
 $empty=$authorsMethod.Invoke($null,(,$fixture));Check (!$empty.Contains('样例乙')) '相同读完记录仅去除可选的其他作者，就没有作者倾向'
 $probe=[WhaleChat.ReadingDiscovery]::new();$probe.State='listed';$probe.Route='2';$probe.Question='下一处山水是什么样？'
 $probe.Listings=@(foreach($id in @(55,56)){$candidate=[WhaleChat.BookListing]::new();$candidate.Page=$id;$candidate.Title='园记'+$id;$candidate.Description='山水';$candidate})
 $rank=$asm.GetType('WhaleChat.WikiBooks').GetMethod('Advance',$st);$seen=[Collections.Generic.HashSet[string]]::new()
 $without=$rank.Invoke($null,@($probe,$seen,$empty,$card,[BookTestSource]::Garden(),[Threading.CancellationToken]::None))
 $with=$rank.Invoke($null,@($probe,$seen,$set,$card,[BookTestSource]::Garden(),[Threading.CancellationToken]::None))
 Check ($without.Volume.Author -eq '样例甲' -and $with.Volume.Author -eq '样例乙' -and $with.Volume.Why.Contains('上次')) '同一批未读候选只改变既往阅读证据，就能改变下一次馆藏选择'
}
$label=if($OpenCatalog){'OpenCatalog'}elseif($Continuation){'Continuation'}elseif($LiveCatalog){'Live'}else{'Replay'}
[ordered]@{binary=(Get-FileHash $release).Hash;catalog=$label;retryDays=$timeShift;checks=$checks;question=$idea.Discovery.Question;listings=$saved.Discovery.Listings;title=$v.Title;source=$v.Url;first=$r[0].Reading.Quote;second=$r[1].Reading.Quote}|ConvertTo-Json -Depth 5|Set-Content -Encoding utf8 (Join-Path $root ('build/BookDiscovery-'+$label+'.json'))
Write-Host ($checks.Count.ToString()+' passed: '+$v.Title+' '+$v.Url)
