# Authored only after build/Stage2-Freeze.json. Do not tune production code on these results.
param([string]$AssemblyPath='build\WhaleChat.Fixture.dll',[string]$ManifestPath='build\Stage2-Freeze.json')
$ErrorActionPreference='Stop'
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$manifestFile=(Resolve-Path -LiteralPath $ManifestPath).Path
$implementationRoot=Split-Path (Split-Path $manifestFile -Parent) -Parent
$manifest=[IO.File]::ReadAllText($manifestFile)|ConvertFrom-Json
foreach($entry in $manifest){if((Get-FileHash -LiteralPath (Join-Path $implementationRoot $entry.file) -Algorithm SHA256).Hash -ne $entry.sha256){throw 'Implementation changed after holdout freeze'}}
$cases=@(
 @('空灵音色','空灵的长音与稀疏编配','密集的失真吉他','夜航','高速公路','关于音乐'),
 @('清楚的人声','人声清楚，伴奏退后','鼓声覆盖人声','纸船','红色车站','聊音乐'),
 @('低频节奏','低频稳健，节奏清楚','高音铺满空间','深海','玻璃风铃','关于音乐'),
 @('缓慢展开','主题缓慢展开，保留呼吸','主题快速切换','冬晨','列车','聊音乐'),
 @('轻快律动','轻快的律动和弹跳旋律','沉重而漫长的持续音','午后散步','石墙','关于音乐'),
 @('原声质感','原声的质感和指尖杂音','厚重电子合成器','木屋','霓虹','聊音乐'),
 @('旋律线条','旋律线条清楚，主次分明','音块层层堆叠','沿河','迷宫','关于音乐'),
 @('克制表达','克制的人声表达和低声叙述','持续高声喊唱','背影','雷鸣','聊音乐'),
 @('空灵音色','空灵的长音与稀疏编配','密集的失真吉他','微光','砂砾','音乐'),
 @('清楚的人声','人声清楚，伴奏退后','鼓声覆盖人声','海湾','车库','自然问法')
)
$results=[Collections.Generic.List[object]]::new();$empty=[Collections.Generic.List[WhaleChat.Message]]::new()
$n=0
foreach($case in $cases) {
 $n++;$criterion,$a,$b,$nameA,$nameB,$prefix=$case
 $card=[WhaleChat.PersonaCard]::new();$card.Self='我偏爱'+$criterion;$card.Interests=''
 $q="${prefix}：A《$nameA》：$a；B《$nameB》：$b。你会选哪个？我喜欢B。"
 $swap="${prefix}：A《$nameB》：$b；B《$nameA》：$a。你会选哪个？我喜欢B。"
 if($prefix -eq '自然问法'){$q="我给你两首歌，第一首${nameA}是${a}，第二首${nameB}是${b}。你会先选哪首？我喜欢第二首。";$swap=$q}
 $first=[WhaleChat.OwnTaste]::Choose($q,$empty,$card);$second=[WhaleChat.OwnTaste]::Choose($swap,$empty,$card)
 $ok=$null -ne $first -and $null -ne $second -and $first.Selected -ge 0 -and $second.Selected -ge 0 -and $first.Options[$first.Selected] -eq $nameA -and $second.Options[$second.Selected] -eq $nameA
 $reason=if($ok){'keeps an evidence-backed own choice'}elseif($null -eq $first){'natural input was not parsed; no fabricated preference was stored'}else{'choice did not follow supplied personal basis'}
 $results.Add([ordered]@{case=$n;kind='grounded choice pair';passed=$ok;reason=$reason;query=$q})
 Write-Host ($(if($ok){'PASS'}else{'MISS'})+": music case $n - $reason")
}
foreach($q in @('聊音乐：A《南风》：一段录音；B《北风》：另一段录音。你会选哪个？我喜欢B。','关于音乐：A《河水》：缺少细节；B《石头》：缺乏细节。你会选哪个？我喜欢A。')) {
 $n++;$card=[WhaleChat.PersonaCard]::new();$card.Self='我喜欢细节';$card.Interests=''
 $choice=[WhaleChat.OwnTaste]::Choose($q,$empty,$card);$ok=$null -ne $choice -and $choice.Selected -eq -1
 $results.Add([ordered]@{case=$n;kind='uncertainty';passed=$ok;reason='must allow uncertainty without evidence';query=$q})
 Write-Host ($(if($ok){'PASS'}else{'MISS'})+": music uncertainty $n")
}
$passed=@($results|Where-Object passed).Count
$report=[ordered]@{frozen_implementation=$true;not_external_blind_test=$true;case_count=$results.Count;passed=$passed;grounded_choice_pairs_passed=@($results|Where-Object {$_.passed -and $_.kind -eq 'grounded choice pair'}).Count;grounded_choice_pairs_total=10;results=$results}
$evidence=if($env:WHALECHAT_TEST_ROOT){$env:WHALECHAT_TEST_ROOT}else{Join-Path $PWD 'build'}
[IO.File]::WriteAllText((Join-Path $evidence 'Stage2-MusicHoldout.json'),($report|ConvertTo-Json -Depth 8),[Text.UTF8Encoding]::new($false))
Write-Host "HOLDOUT_RESULT=$passed/$($results.Count)"
if($passed -lt $results.Count){exit 2}
