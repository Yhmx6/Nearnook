param(
    [string]$ProjectRoot=(Split-Path $PSScriptRoot -Parent),
    [string]$AssemblyPath,
    [ValidateSet('First','Replay')][string]$Mode='Replay'
)
$ErrorActionPreference='Stop'
if(!$AssemblyPath){$AssemblyPath=Join-Path $ProjectRoot 'build/WhaleChat.PowerShell.dll'}
$release=(Resolve-Path -LiteralPath $AssemblyPath).Path
$report=Join-Path $ProjectRoot ("build/EverydaySimilarDays-"+$Mode+".json")
if($Mode -eq 'First' -and (Test-Path -LiteralPath $report)){throw '首次报告已经存在。'}
$sandbox=Join-Path ([IO.Path]::GetTempPath()) ('whale-similar-days-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($sandbox)|Out-Null
$binary=Join-Path $sandbox 'WhaleChat.dll'
Copy-Item -LiteralPath $release -Destination $binary
. (Join-Path $ProjectRoot 'tests/G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $binary
$checks=[Collections.Generic.List[object]]::new()

function Open-Chat {
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function Start-Case($name){
    $script:caseName=$name
    $script:folder=Join-Path $sandbox $name
    $script:store=[WhaleChat.ChatStore]::new((Join-Path $folder 'conversation.json'))
    Open-Chat
}
function Speak([string]$line){
    $count=$store.Load().Count
    Say $line $false
    $rows=$store.Load()
    if($rows.Count -lt $count+2 -or $rows[-2].Text -cne $line -or $rows[-1].Mine){throw "桌面输入未保存：$line"}
    $src=$rows[-2];$answer=$rows[-1]
    [pscustomobject]@{text=$line;id=$src.MessageId;action=$src.Everyday.Action;
        selected=@($src.Everyday.Sources|Where-Object {$_}|ForEach-Object {($_ -split '@')[0]});
        cited=@($answer.ContextSources|ForEach-Object {($_ -split '@')[0]});answer=$answer.Text}
}
function Change-Day {
    $w.Close()
    $rows=$store.Load()
    foreach($m in $rows){
        $m.When=$m.When.ToLocalTime().AddDays(-1).ToUniversalTime()
        if($m.DiaryDay){$m.DiaryDay=([datetime]::ParseExact($m.DiaryDay,'yyyy-MM-dd',$null)).AddDays(-1).ToString('yyyy-MM-dd')}
    }
    $script:folder=Join-Path $folder 'next'
    $script:store=[WhaleChat.ChatStore]::new((Join-Path $folder 'conversation.json'))
    $store.Save($rows)
    Open-Chat
    $null=Speak '午后雨停了，我刚去楼下走了一圈。'
}
function Bound($t,$required,$excluded){
    return $t.selected.Count -eq 1 -and $t.selected -contains $required -and $t.cited -contains $required -and $t.cited -notcontains $excluded
}
function Check-Turn($t,[string]$label,[bool]$pass){
    $checks.Add([pscustomobject]@{scenario=$caseName;expectation=$label;passed=$pass;input=$t.text;answer=$t.answer;
        action=$t.action;selected=$t.selected;cited=$t.cited})
}

# The four permutations are intentional. Recency and first-mentioned target
# must not accidentally agree with the ground truth throughout a scenario.
$pairs=@(
    @{
        name='旧物集市';amb='昨天摊位上挂的那个号，我先用便签写了个临时的。';delta='便签|临时';marks=@('文化站','操场')
        root=@('文化站的旧物集市我还没排好，摊位号牌空着两块，桌子先摆进去了。','学校操场的旧物集市还差两个摊位号牌，我先把入口的棚子支起来了。')
        identify=@('我指的是社区文化站门口办的那场。','是放在学校操场办的那一场。')
        update=@('文化站那场的号牌，我今天给它扣上了绿夹子。','操场那场的号牌，我今天给它扣上了绿夹子。')
        correct=@('我刚说错了，文化站那场的号牌其实还用着红磁贴。','我刚说错了，操场那场的号牌其实还用着红磁贴。')
        ask=@('文化站那场的摊位号牌，上次最后弄到哪一步？','操场那场的摊位号牌，上次最后弄到哪一步？')
        latest='红磁贴|红色.{0,2}磁';other='绿夹|绿色.{0,2}夹'
    },
    @{
        name='旧门票';amb='昨天那一叠票根，我先找了个信封套上了。';delta='信封';marks=@('天文馆','植物园')
        root=@('我在整理天文馆的旧门票，那一叠还没按日期排好，先拿玻璃镇纸压着。','植物园的旧门票我也只排到一半，那一叠先压在台历下面。')
        identify=@('我说的是从天文馆带回来的那一叠。','我说从植物园带回来那叠。')
        update=@('天文馆那一叠旧门票，我换成透明卡套了。','植物园那叠旧门票，我换成透明卡套了。')
        correct=@('我刚才说错了，天文馆那一叠旧门票其实放进牛皮纸袋了。','我刚才说错了，植物园那一叠旧门票其实放进牛皮纸袋了。')
        ask=@('天文馆那叠旧门票，上次最后弄到哪一步？','植物园那叠旧门票，上次最后弄到哪一步？')
        latest='牛皮纸';other='透明卡套|透明.{0,3}套'
    },
    @{
        name='报名材料';amb='昨天表后面该附的那一页，我先塞了一张复印件。';delta='复印';marks=@('合唱班','书法班')
        root=@('合唱班的报名表还差一页附件，我把填到一半的材料放进了书包。','书法班的报名表我还没交，后面也空着一页附件，先收在文件夹里。')
        identify=@('是要练合唱的那个班，合唱班交的那份。','我指书法班交的那张，练字的那个。')
        update=@('合唱班那份报名材料，我在附件上贴了蓝色页签。','书法班那份报名材料，我在附件上贴了蓝色页签。')
        correct=@('我刚说错了，合唱班那份附件其实还用燕尾夹夹着。','我刚说错了，书法班那份附件其实还用燕尾夹夹着。')
        ask=@('合唱班的报名材料，上次最后弄到哪一步？','书法班的报名材料，上次最后弄到哪一步？')
        latest='燕尾夹';other='蓝色页签|蓝.{0,3}页签'
    }
)
foreach($pair in $pairs){
    foreach($first in @(0,1)){
        foreach($target in @(0,1)){
            $other=1-$target
            Start-Case ("{0}-order{1}-target{2}" -f $pair.name,$first,$target)
            try{
                $roots=@{}
                $roots[$first]=Speak $pair.root[$first]
                $roots[(1-$first)]=Speak $pair.root[(1-$first)]
                $otherId=$roots[$other].id;$chosenId=$roots[$target].id
                $second=$roots[(1-$first)]
                Check-Turn $second '第一天两个事项保留独立来源' ($second.id -ne $roots[$first].id -and $roots[$first].selected.Count -eq 0 -and $second.selected.Count -eq 0)
                Change-Day
                $amb=Speak $pair.amb
                Check-Turn $amb '线索指向两个事项时保留两个候选ID' ($amb.selected.Count -eq 2 -and $amb.selected -contains $otherId -and $amb.selected -contains $chosenId)
                Check-Turn $amb '可见澄清明确区分两件事' ($amb.answer -match $pair.marks[0] -and $amb.answer -match $pair.marks[1] -and $amb.answer -match '哪|还是|[？?]')
                $dismiss=Speak '都不是，我刚才把几件事说混了。'
                Check-Turn $dismiss '否认候选不把进展提交给任一事项' ($dismiss.selected.Count -eq 0 -and $dismiss.action -notin @('update','finish','correct'))
                $neutral=Speak '楼下橘猫刚从门口跑过去了。'
                Check-Turn $neutral '无关对话不牵出两个旧事项' ($neutral.selected.Count -eq 0 -and $neutral.answer -notmatch $pair.marks[0] -and $neutral.answer -notmatch $pair.marks[1])
                $null=Speak $pair.amb
                $confirm=Speak $pair.identify[$target]
                Check-Turn $confirm '补充可辨识线索后只绑定指定事项' (Bound $confirm $chosenId $otherId)
                Check-Turn $confirm '确认后回应刚才的新进展' ($confirm.answer -match $pair.delta -and $confirm.answer -match $pair.marks[$target] -and $confirm.answer -notmatch $pair.marks[$other])
                $otherUpdate=Speak $pair.update[$other]
                Check-Turn $otherUpdate '明确报告另一件进展时单独更新' (Bound $otherUpdate $otherId $chosenId)
                $null=Speak '我刚给自己倒了杯水。'
                $amend=Speak $pair.correct[$target]
                Check-Turn $amend '隔轮改口只更正点名的事项' ((Bound $amend $chosenId $otherId) -and $amend.answer -match $pair.latest)
                Change-Day
                $latest=Speak $pair.ask[$target]
                Check-Turn $latest '再次重开只回忆被更正事项的最新状态' ((Bound $latest $chosenId $otherId) -and $latest.answer -match $pair.latest -and $latest.answer -notmatch $pair.other)
                $unaffected=Speak $pair.ask[$other]
                Check-Turn $unaffected '再次重开另一事项保持自己的进展' ((Bound $unaffected $otherId $chosenId) -and $unaffected.answer -match $pair.other -and $unaffected.answer -notmatch $pair.latest)
            }finally{$w.Close()}
        }
    }
}
$passed=@($checks | Where-Object passed).Count
$summary=[ordered]@{mode=$Mode;binary=(Get-FileHash $release).Hash;test=(Get-FileHash $PSCommandPath).Hash;
    environment='offline WPF desktop; isolated stores and local dates; reversed input order and target';
    passed=$passed;total=$checks.Count;checks=$checks.ToArray()}
$json=$summary|ConvertTo-Json -Depth 6
$fileMode=if($Mode -eq 'First'){[IO.FileMode]::CreateNew}else{[IO.FileMode]::Create}
$stream=[IO.File]::Open($report,$fileMode,[IO.FileAccess]::Write,[IO.FileShare]::None)
try{$writer=[IO.StreamWriter]::new($stream,[Text.UTF8Encoding]::new($true));try{$writer.Write($json)}finally{$writer.Dispose()}}finally{$stream.Dispose()}
Write-Output ("$Mode $passed/$($checks.Count)")
if($Mode -eq 'Replay' -and $passed -ne $checks.Count){throw '相近事务回放有未通过项目。'}
