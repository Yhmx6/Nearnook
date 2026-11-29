# Authored after v36 freeze iteration 1. Explicitly promoted to regression for
# iteration 2; all twelve questions and expectations are preserved unchanged.
param([string]$AssemblyPath='build/WhaleChat.Fixture.dll',[string]$ManifestPath='build/Stage2-Freeze.json')
$ErrorActionPreference='Stop'
$manifestFile=(Resolve-Path -LiteralPath $ManifestPath).Path
& (Join-Path $PSScriptRoot 'Stage2Freeze.ps1') -ManifestPath $manifestFile
$freezeHash=(Get-FileHash -LiteralPath $manifestFile -Algorithm SHA256).Hash
[void][Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$empty=[Collections.Generic.List[WhaleChat.Message]]::new()
$results=[Collections.Generic.List[object]]::new()
$matchedFeature=[WhaleChat.OwnTaste+Choice].GetField('MatchedFeature',[Reflection.BindingFlags]'Instance,NonPublic')
# Ten new cross-domain comparisons, each exercised in both orders with an
# opposing user preference. These are introduced here, not used for development.
$cases=@(
 @('电影','部','细腻对白','雨巷回信','细腻对白串联普通人的日常','霓城追逐','爆破和追逐贯穿全片','quoted'),
 @('电影','部','长镜头','渡口之春','长镜头观察河畔生活','极速警报','碎片剪辑不断切换场景','natural'),
 @('电影','部','安静叙事','雪后邮差','安静叙事留出人物沉默的时间','烈焰竞速','连续冲突和大声争吵推动剧情','ordinal'),
 @('建筑','座','自然采光','晨庭书屋','自然采光照亮公共阅读空间','封闭展馆','厚重外墙遮住日光','natural'),
 @('建筑','座','庭院','石径居','庭院连接房间与树荫','高空公寓','玻璃塔楼围绕电梯组织房间','ordinal'),
 @('建筑','座','木材','杉影馆','木材保留温润纹理和触感','银壳馆','抛光金属构成光滑外壳','quoted'),
 @('茶饮','杯','焙火香','炭焙岩茶','焙火香缓缓展开并留在杯底','青柚冷萃','清新果酸与冰块交织','natural'),
 @('茶饮','杯','清淡花香','白兰小盏','清淡花香之后是柔和回甘','深焙浓盏','浓重苦味持续到最后','ordinal'),
 @('展览','个','手工痕迹','线与泥','手工痕迹呈现每件器物的差别','镜面阵列','整齐的工业复制品铺满展厅','quoted'),
 @('展览','个','历史脉络','城河档案','历史脉络串起居民口述和老地图','闪光现场','短促的声光刺激循环播放','ordinal')
)
function Query($case,$swap){
 $domain,$unit,$criterion,$a,$da,$b,$db,$form=$case
 if($swap){$a,$b=$b,$a;$da,$db=$db,$da}
 $pick=if($swap){'一'}else{'二'}
 if($form -eq 'quoted'){
  $letter=if($swap){'A'}else{'B'}
  return "${domain}：A《${a}》：${da}；B《${b}》：${db}。你更喜欢哪一个？我个人更喜欢${letter}。"
 }
 $prefix=if($form -eq 'natural'){"我带来两${unit}${domain}，"}else{"${domain}：两${unit}候选，"}
 return "${prefix}第一${unit}${a}是${da}，第二${unit}${b}是${db}。你会先选哪${unit}？我自己更喜欢第${pick}${unit}。"
}
foreach($case in $cases){
 $card=[WhaleChat.PersonaCard]::new();$card.Self='我偏爱'+$case[2];$card.Interests=''
 $q=Query $case $false;$swap=Query $case $true
 $a=[WhaleChat.OwnTaste]::Choose($q,$empty,$card);$b=[WhaleChat.OwnTaste]::Choose($swap,$empty,$card)
 $ok=$null -ne $a -and $null -ne $b -and $a.Selected -eq 0 -and $b.Selected -eq 1 -and
     $a.Options[$a.Selected] -ceq $case[3] -and $b.Options[$b.Selected] -ceq $case[3] -and
     $a.UserPick -eq 1 -and $b.UserPick -eq 0 -and $a.Domain -ceq $case[0] -and $b.Domain -ceq $case[0] -and
     $a.Fingerprint -ceq $b.Fingerprint -and ![string]::IsNullOrWhiteSpace($matchedFeature.GetValue($a)) -and $empty.Count -eq 0
 $results.Add([ordered]@{case=$results.Count+1;kind='grounded choice pair';domain=$case[0];form=$case[7];passed=$ok;expected=$case[3];query=$q;swapped=$swap;selected=@($a.Selected,$b.Selected);userPick=@($a.UserPick,$b.UserPick);reason=@($a.Reason,$b.Reason)})
 Write-Host ($(if($ok){'PASS'}else{'MISS'})+': V2 grounded comparison '+$results.Count+' '+$case[0])
}
foreach($test in @(
 @('电影','我喜欢叙事层次','电影：两部候选，第一部向北是作品信息尚未提供，第二部向南是只有标题可参考。你会选哪部？我更喜欢第二部。'),
 @('茶饮','','茶饮：A《初叶》：杯中是一种茶；B《末叶》：杯中是另一种茶。你更喜欢哪一个？我喜欢A。')
)){
 $card=[WhaleChat.PersonaCard]::new();$card.Self=$test[1];$card.Interests=''
 $choice=[WhaleChat.OwnTaste]::Choose($test[2],$empty,$card)
 $ok=$null -ne $choice -and $choice.Domain -ceq $test[0] -and $choice.Selected -eq -1 -and ![string]::IsNullOrWhiteSpace($choice.Reason) -and $empty.Count -eq 0
 $results.Add([ordered]@{case=$results.Count+1;kind='uncertainty';domain=$test[0];passed=$ok;query=$test[2];selected=$choice.Selected;reason=$choice.Reason})
 Write-Host ($(if($ok){'PASS'}else{'MISS'})+': V2 evidence-free uncertainty '+$results.Count)
}
& (Join-Path $PSScriptRoot 'Stage2Freeze.ps1') -ManifestPath $manifestFile
if((Get-FileHash -LiteralPath $manifestFile).Hash -ne $freezeHash){throw 'Freeze manifest changed while testing'}
$passed=@($results|Where-Object passed).Count
$out=if($env:WHALECHAT_TEST_ROOT){$env:WHALECHAT_TEST_ROOT}else{Join-Path $PWD 'build'}
$report=[ordered]@{frozen_implementation=$true;manifestSha256=$freezeHash;not_external_blind_test=$true;case_count=$results.Count;passed=$passed;grounded_choice_pairs_total=10;uncertainty_total=2;results=$results}
[IO.File]::WriteAllText((Join-Path $out 'Stage2-HoldoutV2.json'),($report|ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
Write-Host "HOLDOUT_V2_RESULT=$passed/$($results.Count)"
if($passed -ne 12 -or $results.Count -ne 12){exit 2}
