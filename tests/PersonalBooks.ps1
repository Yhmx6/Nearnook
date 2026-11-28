param([switch]$Capture,[string]$Report="PersonalBooks-Acceptance.json")
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$release=Join-Path $root 'build/WhaleChat.PowerShell.dll'
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $release
$dir=Join-Path $root ('build/books-'+[guid]::NewGuid().ToString('N'));$file=Join-Path $dir 'conversation.json'
$s=[WhaleChat.ChatStore]::new($file);$checks=[Collections.Generic.List[string]]::new()
function Check($ok,$msg){if(!$ok){throw $msg};$checks.Add($msg)}
function OpenChat {
 $script:chat=[WhaleChat.ChatWindow]::new($s,[WhaleChat.LocalDemo]::new(),[G3Api]::new(),[G3Vectors]::new())
 $script:w=$chat.View;$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show();Pump
}
function Books {Click $w PersonalBooksOpen;Pump;return ($w.OwnedWindows|Where-Object {$_.Title -eq '鲸鱼娘的相册与日记'}|select -First 1)}
function Body($v){return (($v.FindName('DiaryBody').Children|Where-Object {$_ -is [Windows.Controls.TextBlock]}|% Text) -join ' ')}
function Tap($btn){$btn.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump}
function Shot($v,$name){
 if(!$Capture){return};$v.UpdateLayout()
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$v.ActualWidth,[int]$v.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($v)
 $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap));$out=[IO.File]::Create((Join-Path $dir $name));try{$encoder.Save($out)}finally{$out.Dispose()}
}
OpenChat
try{
 $v=Books;Check ($v.FindName('AlbumImage').Source -eq $null -and !$v.FindName('PageIndex').IsEnabled) '新相册为空'
 $v.FindName('DiaryTab').IsSelected=$true;Pump;Check ((Body $v) -match '有了读书短笺') '没有经历时不会编日记';$v.Close()
}finally{$w.Close()}
$start=[DateTime]::UtcNow.Date.AddDays(-2).AddHours(8)
$paths=@(Get-ChildItem -LiteralPath (Join-Path $root 'build/real-scenes-data/coco128/images/train2017') -Filter '*.jpg'|Sort-Object Name|Select-Object -First 2 -ExpandProperty FullName)
if($paths.Count -ne 2){throw 'missing existing real-scenes fixtures'}
$read=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.PhotoAttachments').GetMethod('Read',[Reflection.BindingFlags]'NonPublic,Static')
$pre=$read.Invoke($null,(,[string[]]$paths))
$src=[WhaleChat.Message]::new($true,'第一张我叫它小船，第二张我叫它星港。');$src.When=$start.AddMinutes(-20);$src.PhotoPreviews=$pre
$rows=$s.Load();$rows.Add($src);$s.Save($rows)
$ss=[WhaleChat.CompanionSession]::new($s,[G3Vectors]::new());$ss.Reload();$ss.Touch($start.AddMinutes(-5))
try{foreach($i in @(0,3,6,9)){$result=$ss.Tick($start.AddSeconds($i),[WhaleChat.AttentionSnapshot]::new());if($result.Error){throw $result.Error}}}finally{$ss.Dispose()}
$rows=$s.Load();$saved=@($rows|Where-Object {$_.Journal.State -eq 'saved'})
Check ($saved.Count -eq 1 -and $saved[0].DiaryDay -ceq $start.ToLocalTime().ToString('yyyy-MM-dd')) '自行选图、定稿后才入册，日记日期取保存日'
# An actual pre-feature archive has no diary-date field. Import only public reading notes, without rewriting the store.
$m=[WhaleChat.Message]::new($true,'');$m.ConsoleEvent=$true;$m.Owner='character';$m.When=$start.AddDays(-3)
$m.Reading=[WhaleChat.ReadingPage]::new();$m.Reading.Book='bell-classic-v1';$m.Reading.Part=0;$m.Reading.Quote='一钟独鸣';$m.Reading.Feeling='我还想知道声音到底从哪里来。';$rows.Add($m);$s.Save($rows)
$json=[IO.File]::ReadAllText($file);$json=$json -replace ('"DiaryDay":"'+$m.When.ToLocalTime().ToString('yyyy-MM-dd')+'",'),''
[IO.File]::WriteAllText($file,$json,[Text.UTF8Encoding]::new($false))
$before=(Get-FileHash $file).Hash
OpenChat
try{
 $w.Width=1060;Pump
 $idx=$w.FindName('IndexQuery');$items=$w.FindName('IndexRows')
 $idx.Text=$saved[0].Journal.Title;Pump
 $photoRow=$items.Children | Where-Object {$_ -is [Windows.Controls.Button] -and [Windows.Automation.AutomationProperties]::GetName($_) -ceq $saved[0].Journal.Title} | Select-Object -First 1
 Check ($null -ne $photoRow) '中栏从已入册的记录生成照片索引'
 Tap $photoRow;$detail=$w.OwnedWindows|Select-Object -First 1
 Check ($null -ne $detail -and $detail.IsVisible) '点击中栏相片可打开真实作品'
 $detail.Close();$idx.Text=$m.Reading.Feeling;Pump
 $dayButton=$items.Children | Where-Object {$_ -is [Windows.Controls.Button]} | Select-Object -First 1
 Check ($null -ne $dayButton) '中栏可按阅读短笺正文搜索'
 Tap $dayButton;$bookWindow=$w.OwnedWindows|Where-Object Title -eq '鲸鱼娘的相册与日记' | Select-Object -First 1
 Check ($bookWindow.FindName('DiaryDate').Text -eq $m.When.ToLocalTime().ToString('yyyy-MM-dd') -and (Body $bookWindow).Contains($m.Reading.Feeling)) '中栏选择旧短笺定位到正确日期'
 $bookWindow.Close();$idx.Clear();Pump
 $v=Books;Check ($v.FindName('AlbumImage').Source.PixelWidth -gt 0 -and $v.FindName('PageIndex').Items.Count -eq 1 -and $v.FindName('AlbumCaption').Text -ceq $saved[0].Journal.Caption) '实际相册展示选中的预览和已保存题注'
 Shot $v 'album.png';Click $v FromAlbumToDiary;Pump
 Check ($v.FindName('DiaryDate').Text -ceq $saved[0].DiaryDay -and (Body $v).Contains($saved[0].Journal.Caption)) '相册能跳到同一天的日记'
 $link=($v.FindName('DiaryBody').Children|Where-Object {$_ -is [Windows.Controls.WrapPanel]}|select -First 1).Children[0];Tap $link
 Check ($v.FindName('AlbumTab').IsSelected -and $v.FindName('AlbumImage').Source) '日记能回到原照片'
 $v.FindName('DiaryTab').IsSelected=$true;Pump;Click $v OlderPage;Pump
 Check ((Body $v).Contains('旧读书短笺') -and (Body $v).Contains($m.Reading.Feeling)) '旧短笺按原日期可翻阅，标明来处'
 Check ((Get-FileHash $file).Hash -eq $before) '翻阅旧资料不写回存档'
 $v.Close()
 Say '今天我终于学会了打结，别记在日记里。' $false
 $decline=@($s.Load()|Where-Object {$_.Mine -and $_.Text -match '学会了打结'})
 Check ($decline.Count -eq 1 -and !$decline[0].DiaryDay) '当天尚未选记时也尊重明确拒绝'
 $roleSession=$chat.GetType().GetField('session',[Reflection.BindingFlags]'Instance,NonPublic').GetValue($chat)
 $def=[WhaleChat.RoleplayDefinition]::new();$def.Name='领航员';$def.Identity='星舰领航员';$def.Tone='温和';$def.Rules='只在舰桥对话'
 $role=$roleSession.ChangeRoleplay('start',$def,'none','books-role-start')
 Say '记进日记：今天找到了虚构的星港。' $false
 $fiction=@($s.Load()|Where-Object {$_.Mine -and $_.Text -match '虚构的星港'})
 Check ($fiction.Count -eq 1 -and $fiction[0].Scope -eq 'roleplay' -and !$fiction[0].DiaryDay) '扮演中的委托只留在剧情记录'
 $null=$roleSession.ChangeRoleplay('end',$null,$role.Token,'books-role-end')
 Say '今天我终于把画稿收尾了。' $false
 Say '记进日记：今天一起想好了小船的名字。' $false
 Check ($s.Load()[-1].Text.Contains('今天的日记')) '自然说法通过真实聊天入口保存'
 $v=Books;$v.FindName('DiaryTab').IsSelected=$true;Pump
 Check ((Body $v).Contains('画稿收尾') -and (Body $v).Contains('小船的名字') -and (Body $v).Contains('你托我记下的')) '同一天同时展示她主动选记和用户委托的内容'
 Shot $v 'diary.png';$v.Width=365;$v.Height=470;$v.UpdateLayout();Shot $v 'diary-narrow.png'
 $actions=@($v.FindName('DiaryBody').Children|Where-Object {$_ -is [Windows.Controls.WrapPanel]});$remove=$actions[-1].Children[0]
 Tap $remove;Check ((Body $v).Contains('小船的名字')) '移除前先确认';Tap $remove
 Check (!(Body $v).Contains('小船的名字') -and (Body $v).Contains('画稿收尾') -and @($s.Load()|Where-Object {$_.Text -match '小船的名字'}).Count -eq 1) '仅移除一段日记，保留原对话和同日其他内容'
 $v.Close()
 $v=Books;$v.FindName('DiaryTab').IsSelected=$true;Pump;Check (!(Body $v).Contains('学会了打结')) '没有把明确拒绝的谈话写进日记'
 $v.FindName('AlbumTab').IsSelected=$true;Pump
 $names=@('小船','星港');$slot=$saved[0].Journal.PhotoIndex;$picked=$names[$slot];$other=$names[1-$slot]
 Say ($other+'那张先别点评。') $false
 Start-Sleep -Milliseconds 1100;Pump
 $pause=@($s.Load()|Where-Object {$_.PhotoChange.Action -eq 'pause'}|select -Last 1)
 Check ($pause.Count -eq 1 -and $v.FindName('AlbumImage').Source) '暂停同批另一张照片，已入册的这一张仍可翻'
 Say ($picked+'那张先别点评。') $false
 Start-Sleep -Milliseconds 1100;Pump
 Check (!$v.FindName('AlbumImage').Source) '已打开的相册隐藏被点名暂停的照片'
 $v.FindName('DiaryTab').IsSelected=$true;Pump
 Check ($v.FindName('PageIndex').Items -notcontains $saved[0].DiaryDay) '暂停期间日记也不透露该照片'
 Say ('我改主意了，'+$picked+'那张现在可以聊了。') $false
 Start-Sleep -Milliseconds 1100;Pump
 $v.FindName('AlbumTab').IsSelected=$true;Pump
 Check ($v.FindName('AlbumImage').Source -and $v.FindName('PageIndex').Items.Count -eq 1) '恢复后回到原来的一页，没有重复入册'
 $another=[WhaleChat.CompanionSession]::new($s,[G3Vectors]::new());try{$another.Reload();$another.WithdrawPhoto($src.MessageId)}finally{$another.Dispose()}
 Start-Sleep -Milliseconds 1350;Pump
 Check (!$v.FindName('AlbumImage').Source -and !$v.FindName('PageIndex').IsEnabled) '另一会话撤回来源，已打开的相册同步清除'
 $v.FindName('DiaryTab').IsSelected=$true;Pump;Check ($v.FindName('PageIndex').Items -notcontains $saved[0].DiaryDay) '撤回来源也移除关联的照片日记'
}finally{$w.Close()}
OpenChat
try{
 Click $w CharacterName;Pump;$near=$w.OwnedWindows|Where-Object {$_.Title -match '近况'}|select -First 1;Click $near OpenDiary;Pump
 $v=$w.OwnedWindows|Where-Object {$_.Title -eq '鲸鱼娘的相册与日记'}|select -First 1
 Check ($v.FindName('DiaryTab').IsSelected -and (Body $v).Contains('画稿收尾') -and !(Body $v).Contains('小船的名字')) '重启后可从近况直接打开，保留与移除状态都有效'
}finally{$w.Close()}
[ordered]@{binary=(Get-FileHash $release).Hash;checks=$checks;fixtures=$dir}|ConvertTo-Json|Set-Content -Encoding utf8 (Join-Path (Join-Path $root 'build') $Report)
Write-Host ($checks.Count.ToString()+' checks passed '+$dir)
