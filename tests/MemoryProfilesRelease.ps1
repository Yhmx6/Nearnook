param([string]$Binary='build/WhaleChat.PowerShell.dll',[string]$Tag='Release',[switch]$Online)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$bin=(Resolve-Path (Join-Path $root $Binary)).Path
Add-Type -AssemblyName PresentationFramework,System.Runtime.Serialization,System.Web.Extensions,System.Net.Http
$null=[Reflection.Assembly]::LoadFrom($bin)
$checks=[Collections.Generic.List[object]]::new();$queries=[Collections.Generic.List[object]]::new()
function Check($label,$pass){$checks.Add([ordered]@{name=$label;pass=[bool]$pass})}
function ListRows {return ,([Collections.Generic.List[WhaleChat.Message]]::new())}
$now=[datetime]::UtcNow
function Row($mine,$text,$days){$m=[WhaleChat.Message]::new($mine,$text);$m.When=$now.AddDays(-$days);return $m}
$rows=ListRows
$u=Row $true ('我们还在画旧码头的剖面图。'+('结构草图'*220)) 4;$rows.Add($u);$rows.Add((Row $false '西侧楼梯还缺一截。' 4))
foreach($i in 1..38){$rows.Add((Row $true ("周报第$i 轮"+('甲乙'*110)) 1));$rows.Add((Row $false ("继续"+('丙丁'*115)) 1))}
$retired=Row $true '撤回的薄荷糖' 1;$retired.ContextBlocked=$true;$rows.Add($retired)
$r=[WhaleChat.MemoryCycle]::Recent($rows,$now,'旧码头的剖面图画到哪了')
Check '在有定向遗忘的大档中优先找回七日内相关整轮' ($r.Contains($u) -and @($r|Where-Object Text -eq '西侧楼梯还缺一截。').Count -eq 1 -and !$r.Contains($retired))
$rows=ListRows
$repair=Row $true '我们和好吧' 3;$repair.Scene='repair';$rows.Add($repair)
$s=[WhaleChat.CharacterState]::Build($rows,$now);Check '单独示好不会虚构此前误会' (!$s.Relationship.Contains('谈开过一次误会'))
$mis=Row $true '你误会我了' 5;$mis.Scene='misunderstood';$rows.Insert(0,$mis)
$s=[WhaleChat.CharacterState]::Build($rows,$now);Check '有误会和修复两条独立证据才确认修复' ($s.Relationship.Contains('谈开'))
$mis.ContextBlocked=$true;$s=[WhaleChat.CharacterState]::Build($rows,$now)
Check '撤回矛盾起因后不继续推断曾经和解' (!$s.Relationship.Contains('谈开过一次误会'))
$future=Row $true '以后还是先听我说。' -2;$future.Scene='listen-always';$rows.Add($future)
$s=[WhaleChat.CharacterState]::Build($rows,$now);Check '未来日期不能改变今天的用户画像' (!$s.Impression.Contains('希望我先听'))
$rows=ListRows
foreach($item in @(@('收音机','那台收音机最后换了陶瓷电容'),@('旧钟','旧钟送去了红榆工坊'),@('海报','那张海报印在棉纸上'),@('排字架','排字架是朋友送来的'))){
 $m=Row $true ('合成记忆：'+$item[1]) 32;$m.MemoryName=$item[0];$m.MemoryNote=$item[1];$m.MemoryTier='long';$m.MemoryDate=$m.When.ToString('yyyy-MM-dd');$rows.Add($m)
}
$dir=Join-Path $root ('build/memory-profiles-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'));$store.Save($rows);$rows=$store.Load()
$index=[WhaleChat.SemanticRecall]::new($dir,[WhaleChat.LocalQwen]::new())
$settings=[WhaleChat.ModelSettings]::new();$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$hits=[WhaleChat.ModelSettings].GetProperty('SemanticHits',$flags)
$payload=[WhaleChat.ChatApi].GetMethod('Payload',[Reflection.BindingFlags]'Static,NonPublic')
if($Online){$settings=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat/model-settings.json'));if(!$settings.Enabled -or !$settings.HasKey -or $settings.BaseUrl.TrimEnd('/') -notin @('https://api.deepseek.com','https://api.deepseek.com/v1')){throw '合成材料线上验收配置不可用'};$api=[WhaleChat.ChatApi]::new()}
function Query($q,$want,$word,$forbid,$live){
 $watch=[Diagnostics.Stopwatch]::StartNew();$turn=[WhaleChat.SemanticRecall]::TurnQuery($rows,$q)
 $found=ListRows;if($turn){$found=$index.Search($rows,$turn,[Threading.CancellationToken]::None).GetAwaiter().GetResult()}
 $watch.Stop();$hits.SetValue($settings,$found,$null)
 $content=$payload.Invoke($null,@($settings,$q,$rows,$false));$json=$content|ConvertFrom-Json
 $archive=@($json.messages|Where-Object {$_.content -like "相关往事（记忆资料）*"}|ForEach-Object {($_.content -split "`n",2)[1]|ConvertFrom-Json|ForEach-Object {$_}})
 $names=@($archive|ForEach-Object {$_.name})
 $ok=if($want){$found.Count -gt 0 -and $found[0].MemoryName -eq $want -and $names.Count -gt 0 -and $names[0] -eq $want -and $archive[0].summary.Contains($word)}else{$found.Count -eq 0 -and $archive.Count -eq 0}
 if($forbid -and $content.Contains($forbid)){$ok=$false}
 $answer=$null
 if($Online -and $live){$answer=$api.CompleteAsync($settings,$q,$rows,[Threading.CancellationToken]::None).GetAwaiter().GetResult()}
 $localAbstention=$false
 if($Online -and $live){
    $localAbstention=[WhaleChat.ModelSettings].GetProperty('MissingRecallEvidence',$flags).GetValue($settings,$null)
    $replyOk=if($want){$answer.Contains($word) -and (!$forbid -or !$answer.Contains($forbid))}elseif($forbid){$localAbstention -and $answer.Contains('没有能确认') -and !$answer.Contains($forbid)}else{$answer.Contains('豆腐') -and $answer -notmatch '收音机|云母电容|陶瓷电容|旧钟'}
    Check ('用户实际看到的回答：'+$q) $replyOk
 }
 $queries.Add([ordered]@{localAbstention=$localAbstention;query=$q;expected=$want;candidateNames=@($found|ForEach-Object {$_.MemoryName});sentNames=$names;modelInputCharacters=$content.Length;retrievalMs=$watch.ElapsedMilliseconds;pass=$ok;onlineReply=$answer})
 Check $q $ok
}
try{
 Query '我的收音机最后换的是什么零件？' '收音机' '陶瓷电容' '' $true
 Query '我的旧钟当时送到了哪里？' '旧钟' '红榆工坊' '' $false
 Query '还记得那张海报用的是什么纸吗？' '海报' '棉纸' '' $false
 Query '我想买台收音机，该怎么选？' '' '' '' $false
 Query '我同事的旧钟当时送到了哪里？' '' '' '' $false
 Query '晚饭的豆腐怎么煎才不碎？' '' '' '' $true
 $m=$rows|Where-Object MemoryName -eq '收音机'
 $store.ReviseMemory('correct-radio',$m.MemoryId,$m.Revision,'收音机最后换的是云母电容',$false,$false);$rows=$store.Load();$index.Prune($rows)
 Query '我的收音机最后换的是什么零件？' '收音机' '云母电容' '陶瓷电容' $true
 $m=$rows|Where-Object MemoryName -eq '收音机'
 $store.ReviseMemory('forget-radio',$m.MemoryId,$m.Revision,'',$true,$false);$rows=$store.Load();$index.Prune($rows)
 Query '我的收音机最后换的是什么零件？' '' '' '云母电容' $true
 Query '我的旧钟当时送到了哪里？' '旧钟' '红榆工坊' '云母电容' $false
}finally{$index.Dispose()}
$report=Join-Path $root ("build/MemoryProfiles-"+$Tag+".json")
[ordered]@{binary=(Get-FileHash $bin).Hash;online=[bool]$Online;scope='synthetic records only';checks=$checks.ToArray();queries=$queries.ToArray()}|ConvertTo-Json -Depth 8|Set-Content -Encoding UTF8 $report
$failed=@($checks|Where-Object {!$_.pass});$failed|ForEach-Object {Write-Host ('FAIL '+$_.name)}
Write-Host ("{0}/{1}" -f ($checks.Count-$failed.Count),$checks.Count)
if($failed.Count){exit 1}
