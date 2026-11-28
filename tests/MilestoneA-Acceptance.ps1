param([string]$AssemblyPath,[switch]$Baseline)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if(!$AssemblyPath){$AssemblyPath=Join-Path $root 'build/milestone-a/WhaleChat.exe'}
$tested=(Resolve-Path -LiteralPath $AssemblyPath).Path
$scratch=Join-Path ([IO.Path]::GetTempPath()) ('whale-milestone-a-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch)|Out-Null
$copy=Join-Path $scratch 'WhaleChat.dll'
Copy-Item -LiteralPath $tested -Destination $copy
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -HelpersOnly -ReleaseAssembly $copy
Add-Type -Path (Join-Path $PSScriptRoot 'MilestoneA-Wire.cs') -ReferencedAssemblies @($copy,[Net.Http.HttpClient].Assembly.Location,[Web.Script.Serialization.JavaScriptSerializer].Assembly.Location)
$checks=[Collections.Generic.List[object]]::new()
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$static=[Reflection.BindingFlags]'Static,NonPublic'
function Check($case,$label,$ok,$detail='') {
    $checks.Add([ordered]@{case=$case;label=$label;passed=[bool]$ok;detail=$detail})
    if(!$ok){Write-Host "FAIL $case $label $detail"}
}
function Open-Chat($api=$null) {
    if(!$api){$api=[G3Api]::new()}
    $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new())
    $script:w=$chat.View
    [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
}
function New-Chat {
    $script:store=[WhaleChat.ChatStore]::new((Join-Path $scratch ([guid]::NewGuid().ToString('N')+'/conversation.json')))
    Open-Chat
}
function Speak($line) {
    Say $line $false
    $rows=$store.Load()
    $u=$rows|Where-Object {$_.Mine -and !$_.ConsoleEvent}|Select-Object -Last 1
    if($u.Text -cne $line){throw ("消息未保存 $line 目录 "+$scratch+" 界面 "+$w.FindName('Issue').Text)}
    $a=$rows|Where-Object {!$_.Mine -and !$_.ConsoleEvent}|Select-Object -Last 1
    [pscustomobject]@{u=$u;a=$a}
}
function Reopen { $w.Close();Open-Chat }
function Age-Days($days) {
    $w.Close()
    $rows=$store.Load()
    foreach($m in $rows){$m.When=$m.When.AddDays(-$days);if($m.MemoryLastUsed){$m.MemoryLastUsed=$m.MemoryLastUsed.Value.AddDays(-$days)}}
    $script:store=[WhaleChat.ChatStore]::new((Join-Path $scratch ([guid]::NewGuid().ToString('N')+'/conversation.json')))
    $store.Save($rows)
    Open-Chat
}

try{foreach($label in [MilestoneWire]::Run()){Check '协议' $label $true}}
catch{Check '协议' '三协议网络桩契约' $false $_.Exception.GetBaseException().Message}
$oldConfig=Join-Path $scratch 'old-settings.json'
[IO.File]::WriteAllText($oldConfig,'{"BaseUrl":"https://api.openai.com","Model":"gpt-4o","Enabled":false}')
$settings=[WhaleChat.ModelSettings]::Load($oldConfig)
Check '协议' '旧配置缺省推断视觉能力' ([MilestoneWire]::Get($settings,'SupportsFlashImages') -eq $true)
if($settings.GetType().GetProperty('Protocol')){
    Check '协议' '旧配置协议默认为 auto' ($settings.Protocol -eq 'auto')
    foreach($case in @(@('https://gateway.example/v1/messages','anthropic'),@('https://generativelanguage.googleapis.com/v1beta/openai','openai'),@('https://generativelanguage.googleapis.com','gemini'),@('https://api.deepseek.com','openai'))){
        $s=[WhaleChat.ModelSettings]::new().Change($case[0],'gpt-4o','mock-key',$true)
        Check '协议' ('自动识别 '+$case[0]) ([MilestoneWire]::Get($s,'ResolvedProtocol') -eq $case[1])
    }
    $settings.VisionEnabled=$false
    Check '协议' '显式关闭覆盖模型默认' (![MilestoneWire]::Get($settings,'SupportsFlashImages'))
    $settings.Save($oldConfig)
    Check '协议' '协议与视觉开关保存重开' ([WhaleChat.ModelSettings]::Load($oldConfig).VisionEnabled -eq $false)
}

New-Chat
try{
    $chat.OpenApiSettings()
    $w.FindName('ApiUrl').Text='https://gateway.example/v1'
    $w.FindName('ApiModel').Text='custom-model'
    $w.FindName('ApiEnabled').IsChecked=$false
    $w.FindName('ApiProtocol').SelectedIndex=3
    $w.FindName('ApiVision').IsChecked=$true
    Click $w 'ApiApply';Reopen
    $saved=[WhaleChat.ModelSettings]::Load($store.ModelSettingsPath)
    Check '协议' '实际设置界面保存 Claude 协议和自定义模型视觉开关' ($saved.Protocol -eq 'anthropic' -and $saved.VisionEnabled -eq $true -and [MilestoneWire]::Get($saved,'SupportsFlashImages'))
}finally{$w.Close()}

New-Chat
try {
    $t=Speak '今天先别点评这张照片，另外我今天顺利通过了科目三考试！'
    Check '复合句' '暂停照片时仍记录独立考试事件' ($t.u.MemoryName -eq '科目三考试' -and $t.u.MemoryNote -match '通过') $t.a.Text
    $t=Speak '今天先别点评这张照片，另外我一直喜欢乌龙茶。'
    Check '复合句' '暂停照片时仍学习独立偏好' ($t.u.PreferenceValue -eq '乌龙茶') $t.a.Text
    $t=Speak '今天先别点评这张照片，另外我通过了潜水考试，这事别记住。'
    Check '复合句' '禁止记录的考试子句不入记忆' (!$t.u.MemoryName -and !$t.u.PreferenceValue) $t.a.Text
    $t=Speak '不要记住我喜欢红茶，另外我今天通过了绘画考试。'
    Check '复合句' '隐私子句与可记录子句分别处理' (!$t.u.PreferenceValue -and $t.u.MemoryName -eq '绘画考试')
    $t=Speak '朋友说，我今天通过了航海考试。'
    Check '复合句' '转述切句不能伪造用户里程碑' (!$t.u.MemoryName)
    $t=Speak '如果我今天通过了驾驶考试，我会很开心。'
    Check '复合句' '假设不能因切句变为既成事实' (!$t.u.MemoryName)
    Reopen
    $rows=$store.Load()
    Check '复合句' '重启后独立偏好和考试均落盘' (@($rows|Where-Object MemoryName -eq '科目三考试').Count -eq 1 -and @($rows|Where-Object PreferenceValue -eq '乌龙茶').Count -eq 1)
}finally{$w.Close()}

New-Chat
try{
    $lamp=Speak '书房的台灯底座老是歪，先把工具收好，明天再弄。'
    $drawer=Speak '玄关的抽屉轨道还有一小截没装好，今天先搁着。'
    Age-Days 1
    $null=Speak '上次那个台灯，我把底座的凹槽擦干净了，先做到这里。'
    $moved=Speak '那盏台灯，我后来换了片毛毡，现在终于不晃了。'
    $null=Speak '刚才说换了毛毡的不是台灯，是玄关的抽屉。'
    Age-Days 10
    $rows=$store.Load();$null=[WhaleChat.MemoryCycle]::Advance($rows,[datetime]::UtcNow);$store.Save($rows);Reopen
    $t=Speak '上礼拜修的那个抽屉后来到哪一步了？'
    Check '跨周' 'Day 12 抽屉接到毛毡进展' ($t.a.Text -match '毛毡' -and $t.a.Text -notmatch '台灯.{0,8}换') $t.a.Text
    $t=Speak '书房的台灯，上次弄到哪一步？'
    Check '跨周' 'Day 12 台灯保留凹槽，未混入毛毡' ($t.a.Text -match '凹槽' -and $t.a.Text -notmatch '毛毡') $t.a.Text
    $rows=$store.Load();$archives=@($rows|Where-Object {$_.MemoryTier -eq 'long' -and $_.MemoryNote -match '事项起始'})
    Check '跨周' '两项分别晋升 long 并带来源与稳定 ID' ($archives.Count -eq 2 -and @($archives|Where-Object {$_.MemoryId -and $_.ContextSources.Count -ge 1}).Count -eq 2)
    $lampMemory=$archives|Where-Object MemoryName -match '台灯'|Select-Object -First 1
    $context=[WhaleChat.ModelSettings]::new().Change('https://gateway.example/v1','test-model','mock-key',$true)
    $selected=[Collections.Generic.List[WhaleChat.Message]]::new();$selected.Add($lampMemory)
    [MilestoneWire]::Set($context,'SemanticHits',$selected)
    $payload=[WhaleChat.ChatApi].GetMethod('Payload',$static).Invoke($null,@($context,'还记得书房那盏台灯当时做到哪一步吗？',$rows,$false))
    $wire=$payload|ConvertFrom-Json
    $archiveText=($wire.messages|Where-Object {$_.content -is [string] -and $_.content.StartsWith('相关往事（记忆资料）')}).content
    Check '跨周' '在线上下文注入更正后的跨周事实和来源' ($archiveText -match '凹槽' -and $archiveText -notmatch '毛毡' -and @([MilestoneWire]::Get($context,'SentArchive')).Count -eq 1)
    $before=@($archives|ForEach-Object {$_.MemoryId+'@'+$_.Revision}) -join '|'
    $changed=[WhaleChat.MemoryCycle]::Advance($rows,[datetime]::UtcNow);$store.Save($rows)
    $after=@($store.Load()|Where-Object {$_.MemoryTier -eq 'long' -and $_.MemoryNote -match '事项起始'}|ForEach-Object {$_.MemoryId+'@'+$_.Revision}) -join '|'
    Check '跨周' '重复整理保持 ID 和修订版本' (!$changed -and $before -ceq $after)
    $rows=$store.Load();($rows|Where-Object MessageId -eq $moved.u.MessageId).ContextBlocked=$true;$store.Save($rows);Reopen
    $t=Speak '玄关的抽屉，上次弄到哪一步？'
    Check '跨周' '撤回来源后归档不复活毛毡' ($t.a.Text -notmatch '毛毡') $t.a.Text
}finally{$w.Close()}

New-Chat
try{
    $null=Speak '天文馆的旧门票我还没整理好，背面那层胶总粘着，先收在桌上。'
    $null=Speak '植物园的旧门票我还没装好，先收在文件夹里。'
    Age-Days 1
    $null=Speak '天文馆那叠旧门票，我换成透明卡套了。'
    $null=Speak '植物园那叠旧门票，我换成透明卡套了。'
    $null=Speak '我刚才说错了，天文馆那一叠旧门票其实放进牛皮纸袋了。'
    Age-Days 10
    $t=Speak '之前天文馆那叠门票放哪了？'
    Check '跨周' 'Day 12 更正后的门票位置' ($t.a.Text -match '牛皮纸' -and $t.a.Text -notmatch '透明卡套') $t.a.Text
    $t=Speak '植物园那叠旧门票，上次最后弄到哪一步？'
    Check '跨周' 'Day 12 另一叠门票保留原位置' ($t.a.Text -match '透明卡套' -and $t.a.Text -notmatch '牛皮纸') $t.a.Text
    $old=$store.Load()|Where-Object {$_.MemoryTier -eq 'long' -and $_.MemoryName -like '天文馆*'}|Select-Object -First 1
    $null=Speak '天文馆那叠旧门票，我今天重新装进了红色封套。'
    $fresh=$store.Load()|Where-Object {$_.MemoryTier -eq 'long' -and $_.MemoryName -like '天文馆*'}|Select-Object -First 1
    Check '跨周' '跨周后新进展同步归档且稳定 MemoryId' ($fresh.MemoryId -eq $old.MemoryId -and $fresh.MemoryNote -match '红色封套' -and $fresh.Revision -gt $old.Revision)
    $w.Close()
    $rows=$store.Load()
    $null=[WhaleChat.IdentityLedger]::Revise($rows,('test-forget-'+[guid]::NewGuid().ToString('N')),$fresh.MemoryId,$fresh.Revision,'',$true,$false)
    $store.Save($rows);Open-Chat
    $rows=$store.Load();$null=[WhaleChat.MemoryCycle]::Advance($rows,[datetime]::UtcNow.AddDays(1));$store.Save($rows);Reopen
    $t=Speak '之前天文馆那叠门票放哪了？'
    Check '跨周' '删除归档后重复整理和近期追问不复活内容' ($t.a.Text -notmatch '红色封套|牛皮纸|透明卡套') $t.a.Text
}finally{$w.Close()}

$vectors=[MilestoneVectors]::new()
$search=[WhaleChat.SemanticRecall]::new((Join-Path $scratch 'permanent-index'),$vectors)
try{
    $rows=[Collections.Generic.List[WhaleChat.Message]]::new()
    $m=[WhaleChat.Message]::new($true,'我在山坡种下了一棵槐树。');$m.MemoryTier='permanent';$m.MemoryName='槐树';$m.MemoryNote='在山坡留下绿色纪念';$m.MemoryDate=[datetime]::Now.ToString('yyyy-MM-dd');$rows.Add($m);[WhaleChat.IdentityLedger]::Ensure($rows)
    $hits=$search.Search($rows,'那回植树活动',[Threading.CancellationToken]::None).GetAwaiter().GetResult()
    Check '语义' '永久记忆可经语义向量召回' ($hits.Count -eq 1 -and $hits[0].MessageId -eq $m.MessageId -and @($vectors.Seen|Where-Object {$_ -match '绿色纪念'}).Count -gt 0)
    $m.ContextBlocked=$true;$search.Prune($rows)
    $hits=$search.Search($rows,'那回植树活动',[Threading.CancellationToken]::None).GetAwaiter().GetResult()
    Check '语义' '永久来源撤回后不能再次召回' ($hits.Count -eq 0)
}finally{$search.Dispose()}

New-Chat
try{
    $null=Speak '书房的台灯底座还没拧紧，先收工。'
    $w.Close();$natural=[MilestoneNatural]::new();Open-Chat $natural
    $online=[WhaleChat.ModelSettings]::new().Change('https://gateway.example/v1','sample-vision','mock-key',$true)
    $chat.GetType().GetField('settings',$flags).SetValue($chat,$online)
    $t=Speak '上次那盏台灯，我换了个垫片，底座还是在晃，还没修好。'
    Check '自然表达' '在线使用非模板的自然口语' ($natural.Calls -eq 1 -and $t.a.Text -ceq $natural.Raw) $t.a.Text
    Check '自然表达' '请求包含动作和两段事实' ($natural.Body -match 'earlier' -and $natural.Body -match 'current' -and $natural.Body -match 'action')
    $natural.Raw='台灯已经修好了，终于大功告成啦！'
    $t=Speak '上次那盏台灯，我又换了个垫片，还是卡住，还没弄好。'
    Check '自然表达' '否定进展拦截虚假完成并回退' ($t.a.Text -notmatch '大功告成|已经修好' -and $t.a.Text -match '卡住|还没弄好') $t.a.Text
    $natural.Fail=$true
    $t=Speak '上次那盏台灯，我重新拧了一遍，底座还是不稳。'
    Check '自然表达' 'API 故障回退到有效进展' ($t.a.Text -match '底座|不稳' -and $t.a.Text -notmatch '已经修好')
    $natural.Fail=$false
    $calls=$natural.Calls
    $null=Speak '玄关的抽屉滑轨还没装好，先搁着。'
    $calls=$natural.Calls
    $t=Speak '那件事有进展了。'
    Check '自然表达' '指代不清继续确定性澄清' ($t.u.Everyday.Action -match 'clarify|unresolved' -and $natural.Calls -eq $calls) $t.a.Text
}finally{$w.Close()}
$passed=@($checks|Where-Object passed).Count
$report=[ordered]@{binary=(Get-FileHash $tested).Hash;mode='isolated WPF and mock HTTP; no cloud calls';passed=$passed;total=$checks.Count;scratch=$scratch;checks=$checks.ToArray()}
$name=if($Baseline){'MilestoneA-Baseline.json'}else{'MilestoneA-Acceptance.json'}
$dest=Join-Path $root ('build/milestone-a/'+$name)
if($Baseline -and (Test-Path $dest)){throw '首测记录已存在'}
$report|ConvertTo-Json -Depth 6|Set-Content -Encoding UTF8 -LiteralPath $dest
Write-Host "$passed/$($checks.Count) Milestone A"
if(!$Baseline -and $passed -ne $checks.Count){throw '阶段 A 验收存在失败项'}
