# Authored only after v36 freeze iteration 2. Never tune the frozen production
# files or replace these questions from the outcomes of this internal holdout.
param([string]$AssemblyPath='build/WhaleChat.Fixture.dll',[string]$ManifestPath='build/Stage2-Freeze.json')
$ErrorActionPreference='Stop'
$manifestFile=(Resolve-Path -LiteralPath $ManifestPath).Path
& (Join-Path $PSScriptRoot 'Stage2Freeze.ps1') -ManifestPath $manifestFile
$freezeHash=(Get-FileHash -LiteralPath $manifestFile).Hash
[void][Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$empty=[Collections.Generic.List[WhaleChat.Message]]::new()
$results=[Collections.Generic.List[object]]::new()
$feature=[WhaleChat.OwnTaste+Choice].GetField('MatchedFeature',[Reflection.BindingFlags]'Instance,NonPublic')
$cases=@(
 @('家具','件','稳固支撑','榆影扶手椅','稳固支撑适合坐着翻摄影画册','藤编圆凳','纤细造型可放在阅读桌旁','natural'),
 @('家具','件','开放收纳','晨光格柜','开放收纳便于取放阅读材料','漆面斗柜','封闭抽屉遮住所有藏品','ordinal'),
 @('家具','件','柔软触感','苇色坐垫','柔软触感适合摄影后的休息','青石坐墩','坚硬表面保留冰凉质地','quoted'),
 @('播客','个','耐心追问','半页访谈','耐心追问摄影师的创作过程','快讯一分钟','密集口号迅速结束话题','natural'),
 @('播客','个','环境声','山径电台','环境声陪伴树下的阅读片刻','纯粹演播室','隔音房里只有主持人讲话','quoted'),
 @('播客','个','完整论证','深夜推敲','完整论证摄影作品的公共意义','即兴热议','零碎印象接连切换话题','ordinal'),
 @('园林','座','曲折小径','石溪园','曲折小径通向阅读亭和水岸','长阶园','笔直大道贯通整片广场','natural'),
 @('园林','座','疏朗布局','疏竹庭','疏朗布局为摄影留出空隙','繁花苑','密铺花坛挤满每段道路','quoted'),
 @('料理','道','清爽口感','菌菇清汤','清爽口感适合阅读后慢慢品尝','焦糖厚酱','浓厚甜酱包裹所有食材','natural'),
 @('料理','道','烘烤香气','栗子面包','烘烤香气弥漫桌边的摄影画册','青梅冰盏','冰镇酸味带来直接刺激','ordinal')
)
function Query($row,$swap){
 $domain,$unit,$basis,$a,$da,$b,$db,$form=$row
 if($swap){$a,$b=$b,$a;$da,$db=$db,$da}
 if($form -eq 'quoted'){
  $pick=if($swap){'A'}else{'B'}
  return "${domain}：A《${a}》：${da}；B《${b}》：${db}。你更喜欢哪一个？我个人更喜欢${pick}。"
 }
 $prefix=if($form -eq 'natural'){"我想比较两${unit}${domain}，"}else{"${domain}：两${unit}候选，"}
 $pick=if($swap){'一'}else{'二'}
 return "${prefix}第一${unit}${a}是${da}，第二${unit}${b}是${db}。你会选哪${unit}？我自己更喜欢第${pick}${unit}。"
}
foreach($row in $cases){
 $card=[WhaleChat.PersonaCard]::new();$card.Self='我偏爱'+$row[2];$card.Interests=''
 $q=Query $row $false;$swap=Query $row $true
 $a=[WhaleChat.OwnTaste]::Choose($q,$empty,$card);$b=[WhaleChat.OwnTaste]::Choose($swap,$empty,$card)
 $ok=$null -ne $a -and $null -ne $b -and $a.Domain -ceq $row[0] -and $b.Domain -ceq $row[0] -and
     $a.Selected -eq 0 -and $b.Selected -eq 1 -and $a.Options[$a.Selected] -ceq $row[3] -and $b.Options[$b.Selected] -ceq $row[3] -and
     $a.UserPick -eq 1 -and $b.UserPick -eq 0 -and $a.Fingerprint -ceq $b.Fingerprint -and
     ![string]::IsNullOrWhiteSpace($feature.GetValue($a)) -and ![string]::IsNullOrWhiteSpace($feature.GetValue($b)) -and $empty.Count -eq 0
 $results.Add([ordered]@{case=$results.Count+1;kind='grounded choice pair';form=$row[7];expectedDomain=$row[0];expectedChoice=$row[3];passed=$ok;query=$q;swapped=$swap;domains=@($a.Domain,$b.Domain);selected=@($a.Selected,$b.Selected);userPick=@($a.UserPick,$b.UserPick);reason=@($a.Reason,$b.Reason)})
 Write-Host ($(if($ok){'PASS'}else{'MISS'})+': V3 cross-domain comparison '+$results.Count+' '+$row[0])
}
foreach($test in @(
 @('园林','我喜欢缓坡步道','我想比较两座园林，第一座桥东园是只有一份阅读活动简介，第二座桥西园是只有一张摄影宣传页。你会选哪座？我喜欢第二座。',1),
 @('料理','','料理：A《银盏》：一道未说明原料的菜；B《木盏》：另一道未说明做法的菜。你更喜欢哪一个？我喜欢A。',0)
)){
 $card=[WhaleChat.PersonaCard]::new();$card.Self=$test[1];$card.Interests=''
 $choice=[WhaleChat.OwnTaste]::Choose($test[2],$empty,$card)
 $ok=$null -ne $choice -and $choice.Domain -ceq $test[0] -and $choice.Selected -eq -1 -and $choice.UserPick -eq $test[3] -and ![string]::IsNullOrWhiteSpace($choice.Reason) -and $empty.Count -eq 0
 $results.Add([ordered]@{case=$results.Count+1;kind='uncertainty';expectedDomain=$test[0];passed=$ok;query=$test[2];domain=$choice.Domain;selected=$choice.Selected;userPick=$choice.UserPick;reason=$choice.Reason})
 Write-Host ($(if($ok){'PASS'}else{'MISS'})+': V3 zero-evidence uncertainty '+$results.Count)
}
& (Join-Path $PSScriptRoot 'Stage2Freeze.ps1') -ManifestPath $manifestFile
if((Get-FileHash -LiteralPath $manifestFile).Hash -ne $freezeHash){throw 'Freeze manifest changed while testing'}
$passed=@($results|Where-Object passed).Count
$out=if($env:WHALECHAT_TEST_ROOT){$env:WHALECHAT_TEST_ROOT}else{Join-Path $PWD 'build'}
$report=[ordered]@{frozen_implementation=$true;freezeIteration=2;manifestSha256=$freezeHash;not_external_blind_test=$true;case_count=$results.Count;passed=$passed;grounded_choice_pairs_total=10;uncertainty_total=2;results=$results}
[IO.File]::WriteAllText((Join-Path $out 'Stage2-HoldoutV3.json'),($report|ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
Write-Host "HOLDOUT_V3_RESULT=$passed/$($results.Count)"
if($passed -ne 12 -or $results.Count -ne 12){exit 2}
