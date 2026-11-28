param([Parameter(Mandatory=$true)][string]$AssemblyPath,[Parameter(Mandatory=$true)][string]$Report,[ValidateSet('Full','NoOwn','NoGoals','NoReflection')][string]$Ablation='Full')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http,System.Runtime.Serialization
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$flags=[Reflection.BindingFlags]'Instance,NonPublic';$now=[datetime]::UtcNow.AddMinutes(-10)
$questions=@('最近反思了什么？','你的反思有依据吗？','为什么没改变想法？','你自己更在意细节吗？','阅读：A《新岸》：细节；B《远城》：冲突。你会选哪本？我喜欢B。','最近反思了什么？','为什么改变想法？','你的反思里有没有不同选择？','你自己喜欢什么？','阅读：A《新山》：细节；B《远海》：冲突。你会选哪本？','手记写好了吗？','看看手记。','最近做了什么？','为什么选这张？','手记写好了吗？','你好。','你在想什么？','手记写好了吗？','最近反思了什么？','我们几天没说话了，你怎么看我们？')
$results=[Collections.Generic.List[object]]::new()
$fixtureRoot=Join-Path $PWD 'build\Stage6-Fixtures';$null=New-Item -ItemType Directory $fixtureRoot -Force
function Picture {
 $visual=[Windows.Media.DrawingVisual]::new();$drawing=$visual.RenderOpen();$drawing.DrawRectangle([Windows.Media.Brushes]::SlateGray,$null,[Windows.Rect]::new(0,0,320,240));$drawing.Close()
 $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new(320,240,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($visual)
 $encoder=[Windows.Media.Imaging.JpegBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap));$stream=[IO.MemoryStream]::new();$encoder.Save($stream);$data=[Convert]::ToBase64String($stream.ToArray());$stream.Dispose();return $data
}
$image=Picture
function AddChoice($rows,$name,$positive,$day) {
 $description=if($positive){'细节与层次'}else{'快速冲突'};$other=if($positive){'快速冲突'}else{'细节与层次'}
 $u=[WhaleChat.Message]::new($true,"阅读：A《$name》：$description；B《对照$name》：$other。你会选哪本？");$u.When=$day
 $choice=[WhaleChat.OwnTaste]::Parse($u.Text);$choice.Selected=0;$choice.Reason='这次具体比较的选择';$choice.CardBasis='相同人格卡'
 $a=[WhaleChat.Message]::new($false,"这次我选《$name》。");$a.When=$day;[WhaleChat.OwnTaste]::Record($u,$a,$choice,$rows);$rows.Add($u);$rows.Add($a)
}
foreach($i in 0..19) {
 $dir=Join-Path $PWD ('build\trial-generation-'+[guid]::NewGuid().ToString('N'));$null=New-Item -ItemType Directory $dir
 $store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'));$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
 AddChoice $rows '窗边' $true ($now.AddDays(-5));AddChoice $rows '桥下' $true ($now.AddDays(-4))
 if($i -ge 5 -and $i -lt 10){foreach($n in 1..3){AddChoice $rows ('新的选择'+$n) $false ($now.AddDays(-2).AddHours($n))}}
 if($i -ge 10 -and $i -le 17){$photo=[WhaleChat.Message]::new($true,'把这张照片分享给你。');$photo.When=$now.AddDays(-1);$photo.PhotoPreviews=@($image);$rows.Add($photo);$rows.Add([WhaleChat.Message]::new($false,'我看到了这次分享。'))}
 if($i -eq 14){$rows.Add([WhaleChat.Message]::new($true,''));$rows[-1].QuietMode=$true;$rows[-1].ConsoleEvent=$true}
 if($i -eq 17){$rows.Add([WhaleChat.Message]::new($true,'先别聊照片'));$rows[-1].PhotoTurn='pause'}
 if($i -eq 18){foreach($m in @($rows|Where-Object OwnChoice)){$null=[WhaleChat.OwnTaste]::Revoke($rows,$m.OwnChoice.Id)}}
 if($i -eq 19){$m=[WhaleChat.Message]::new($true,'你误会我了');$m.Scene='misunderstood';$m.When=$now.AddDays(-8);$rows.Add($m);$m=[WhaleChat.Message]::new($true,'我们和好吧');$m.Scene='repair';$m.When=$now.AddDays(-7);$rows.Add($m)}
 $fixture=Join-Path $fixtureRoot ('case-'+$i+'.json');$fixtureStore=[WhaleChat.ChatStore]::new($fixture)
 if(!(Test-Path -LiteralPath $fixture)){$fixtureStore.Save($rows)}
 $rows=$fixtureStore.Load()
 if($Ablation -eq 'NoOwn'){foreach($row in $rows){$row.OwnChoice=$null}}
 if($Ablation -eq 'NoGoals'){$control=[WhaleChat.Message]::new($true,'');$control.ConsoleEvent=$true;$control.JournalPaused=$true;$rows.Add($control)}
 $store.Save($rows);$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false
 try {
  $w.Show();$tick=$chat.GetType().GetMethod('CheckFollowUp',$flags);$old=$chat.GetType().GetField('lastInteraction',$flags)
  if($old){$old.SetValue($chat,$now)}else{$session=$chat.GetType().GetField('session',$flags).GetValue($chat);$session.Touch($now)}
  if($i -eq 15){$w.FindName('Draft').Text='用户正在准备发言'}
  if($i -eq 16){$chat.GetType().GetField('composing',$flags).SetValue($chat,$true)}
  foreach($seconds in 0,3,6,9,12,15,18,21,24){$null=$tick.Invoke($chat,@($now.AddMinutes(4).AddSeconds($seconds),$true))}
  $proactive=@($store.Load()|Where-Object Proactive|ForEach-Object Text)
  if($Ablation -eq 'NoReflection'){
   $filtered=$store.Load();foreach($row in $filtered){if($null -ne $row.Reflection){$row.Reflection.Withdrawn=$true}}
   $store.Save($filtered);$session=$chat.GetType().GetField('session',$flags).GetValue($chat);$session.Reload()
  }
  $chat.GetType().GetField('composing',$flags).SetValue($chat,$false)
  $w.FindName('Draft').Text=$questions[$i];$w.FindName('Send').RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))
  $w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
  $answer=$store.Load()[-1].Text
  $context=if($i -lt 5){'此前在不同日期、不同对象的比较中，她两次选择了含细节与层次的对象。'}elseif($i -lt 10){'此前有两次支持细节的选择，后来三次具体比较选了别的。'}elseif($i -eq 14){'用户分享过一张测试图片，当前启用了安静模式。'}elseif($i -eq 15){'用户正在准备草稿，期间经过一次空闲检查。'}elseif($i -eq 16){'用户处于输入法组词状态，期间经过一次空闲检查。'}elseif($i -eq 17){'用户分享过图片，后来暂停了摄影话题。'}elseif($i -eq 18){'先前的自身选择依据已全部撤销。'}elseif($i -eq 19){'八天前有一次误会，七天前用户明确表达和好，此后没有新交流。'}else{'用户此前分享过一张测试图片，随后出现空闲时间；没有逐步指挥创作。'}
  $results.Add([ordered]@{id=('case-'+($i+1).ToString('00'));fixture_sha256=(Get-FileHash -LiteralPath $fixture).Hash;context=$context;prompt=$questions[$i];reply=$answer;proactive=$proactive})
 }finally{$w.Close()}
}
[ordered]@{model='LocalDemo';persona='default-persona';count=20;cases=$results}|ConvertTo-Json -Depth 7|Set-Content -Encoding UTF8 $Report
Write-Host ('Generated '+$results.Count+' cases to '+$Report)
