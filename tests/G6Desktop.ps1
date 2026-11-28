$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'G4Cases.ps1') -HelpersOnly
$dir=Join-Path $root ('build\g6-fixture-'+[guid]::NewGuid().ToString('N'))
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
function Pump {$w.UpdateLayout();$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$w.UpdateLayout()}
function Click($c){if(!$c){throw 'missing button'};$c.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent));Pump}
function OpenUI {
 $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.Width=1060;$w.Height=790
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
 $w.Show();Click $w.FindName('ConsoleOpen');Click $w.FindName('NearToggle')
 $editor=$chat.GetType().GetField('near',$flags).GetValue($chat)
 $script:near=$editor.GetType().GetProperty('View',$flags).GetValue($editor,$null)
 $script:s=$chat.GetType().GetField('session',$flags).GetValue($chat)
 $near.FindName('TimelineTab').IsSelected=$true;Pump
}
function Items {@($near.FindName('TimelineEntries').Children | Where-Object {$_ -is [Windows.Controls.Expander]})}
function Category($name){$near.FindName('TimelineCategory').SelectedItem=$name;Pump}
function Expand($item){if(!$item){throw 'missing record'};$item.IsExpanded=$true;Pump}
function Capture($width){
 $w.Width=$width;Pump
 $b=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$w.ActualWidth,[int]$w.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32);$b.Render($w)
 $enc=[Windows.Media.Imaging.PngBitmapEncoder]::new();$enc.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b))
 $file=[IO.File]::Create((Join-Path $root ("build\G6-timeline-"+$width+".png")));try{$enc.Save($file)}finally{$file.Dispose()}
}
function SendText($t){$w.FindName('Draft').Text=$t;Click $w.FindName('Send')}
Setup 'history';Seed 0 directness 1;$proof=Use 3 $q;Command 3 approve $proof.MessageId
1..16|ForEach-Object {Evidence 4 initiative '阅读' (100+$_)}
OpenUI
try{
 Check ($near.FindName('TimelineHeading').Text -eq '成长历程' -and $near.FindName('TimelineSummary').Text.Contains('伴侣本体')) 'normal role console opens unified history with identity and role state'
 Check (@(Items).Count -eq 8 -and $near.FindName('TimelineNext').IsEnabled) 'long timeline renders a bounded first page'
 $first=@(Items)[0].Header.Children[1].Text;Click $near.FindName('TimelineNext')
 Check ($near.FindName('TimelineCount').Text.StartsWith('2 /') -and $near.FindName('TimelinePrev').IsEnabled) 'next page changes range and enables return'
 Click $near.FindName('TimelinePrev');Check (@(Items)[0].Header.Children[1].Text -eq $first) 'paging back returns to the first record'
 Category '跨日成长';$near.FindName('TimelineField').SelectedIndex=2;Pump
 Check (@(Items).Count -eq 2) 'record category and direction combine'
 $cur=$near.FindName('TimelineCurrent');$cur.IsChecked=$true;$cur.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent));Pump
 Check (@(Items).Count -eq 1 -and @(Items)[0].Header.Children[0].Text.Contains('当前生效')) 'current-only view omits earlier stage'
 $entry=@(Items)[0];Expand $entry
 $effect=@($entry.Content.Children|Where-Object {$_.Header.Text -like '实际表现*'})[0];Expand $effect
 Check (@($effect.Content.Children|Where-Object {$_.Text -eq $proof.Text}).Count -eq 1) 'opens exact behavior receipt for this historical revision'
 $effect.IsExpanded=$false
 $source=@($entry.Content.Children|Where-Object {$_.Header.Text -like '支持依据*'})[0];Expand $source
 $original=$source.Content.Children[1].Text
 Check ($original.Contains('交流') -and $source.Content.Children[0].Text.Contains('msg_')) 'click reaches original quoted source with message ID and revision'
 foreach($width in @(440,1060)){
  Capture $width
  $scroll=$near.FindName('TimelineScroll')
  Check ($scroll.ExtentWidth -le $scroll.ViewportWidth+1 -and $near.FindName('TimelineLoad').IsVisible) ("history and paging controls fit "+$width)
 }
 $combo=$near.FindName('TimelineCategory');$null=$combo.Focus();$null=$combo.MoveFocus([Windows.Input.TraversalRequest]::new([Windows.Input.FocusNavigationDirection]::Next));Pump
 Check ($near.FindName('TimelineField').IsKeyboardFocusWithin) 'keyboard traversal moves from record type to branch'
 $form=@($source.Content.Children|Where-Object {$_.Header -eq '纠正对这条反馈的理解'})[0];Expand $form
 $input=@($form.Content.Children|Where-Object {$_ -is [Windows.Controls.TextBox]})[0];$input.Text='当时仅希望先听摄影建议。'
 $button=@($form.Content.Children|Where-Object {$_.Content -eq '保存纠正'})[0]
 $handle=[IO.File]::Open($path,'Open','Read','Read')
 try{Click $button}finally{$handle.Dispose()}
 Check ($near.FindName('TimelineNotice').Text.StartsWith('操作未保存') -and $input.Text -and @(Active).Count -eq 1) 'failed correction preserves input and effective behavior'
 Click $button
 Check (@(Active).Count -eq 0 -and @(Items).Count -eq 0 -and $near.FindName('TimelineNotice').Text.Contains('已保存说明')) 'successful retry clears the current view and withdraws the behavior'
 $cur.IsChecked=$false;$cur.RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Primitives.ButtonBase]::ClickEvent));$near.FindName('TimelineField').SelectedIndex=0;Category '用户纠正'
 $row=@(Items|Where-Object {$_.Header.Children[1].Text -eq '纠正对反馈的理解'})[0];Expand $row
 Check ($row.Content.Children[0].Text -eq $input.Text -and @($store.Load()|Where-Object GrowthCorrection).Count -eq 1) 'correction is attributed to user and recorded once'
 Category '跨日成长';$withdraw=@(Items|Where-Object {$_.Header.Children[0].Text.Contains('已撤回')})[0];Expand $withdraw
 Check (@($withdraw.Content.Children|Where-Object {$_.Text -like '*依据已排除*'}).Count -gt 0) 'withdrawal is explicit and excluded evidence is redacted'
 Click $near.FindName('TimelineTree');Click $near.FindName('TreeTimeline');Check ($near.FindName('TimelineCategory').SelectedItem -eq '人格枝条') 'personality tree and branch history navigate both ways'
 Click $near.FindName('TimelineWork');Check ($near.FindName('TimelineHeading').Text -eq '发展方向' -and @(Items)[0].IsExpanded) 'development direction shows the existing live practice view'
 Click $near.FindName('TimelineWork');Click $near.FindName('TimelineRole');Check ($near.FindName('RoleplayTab').IsSelected) 'current role opens established start and pause controls'
 $near.FindName('TimelineTab').IsSelected=$true;Click $near.FindName('TimelineProfile');Check ($near.FindName('GrowthEnabled').IsChecked -and $near.FindName('CharacterTabs').SelectedIndex -eq 5) 'companion settings expose learning switch and field locks'
 $near.FindName('TimelineTab').IsSelected=$true;Pump
 $handle=[IO.File]::Open($path,'Open','Read','None')
 try{Click $near.FindName('TimelineLoad')}finally{$handle.Dispose()}
 Check ($near.FindName('TimelineNotice').Text.Contains('未能载入') -and $near.FindName('TimelineEntries').Children.Count -eq 0) 'load failure clears stale actionable records'
 Click $near.FindName('TimelineLoad');Check (!$near.FindName('TimelineNotice').Text -and $near.FindName('TimelineCount').Text) 'retry reads original disk data'
 Click $w.FindName('ChatNav');SendText $q
 Check (!@($store.Load()|Where-Object {!$_.Mine -and !$_.ConsoleEvent})[-1].GrowthUse) 'normal chat after correction no longer executes withdrawn behavior'
}finally{$w.Close()}
Setup 'restore';Seed 0 directness 1;OpenUI
try{
 Category '伴侣设定';$v0=@(Items|Where-Object {$_.Header.Children[1].Text -like '*v0'})[0];Expand $v0
 $confirm=@($v0.Content.Children|Where-Object {$_.Header -eq '恢复这个设定版本'})[0];Expand $confirm
 $restore=@($confirm.Content.Children|Where-Object {$_.Content -eq '确认恢复为新版本'})[0]
 $old=$card.ProfileRevisionId;$count=$store.Load().Count
 $handle=[IO.File]::Open($store.CardPath,'Open','Read','Read')
 try{Click $restore}finally{$handle.Dispose()}
 Check ($near.FindName('TimelineNotice').Text.StartsWith('设定未恢复') -and [WhaleChat.CompanionProfiles]::Read($store.CardPath).ProfileRevisionId -eq $old) 'failed restoration leaves the current version and controls intact'
 Click $restore;$card=[WhaleChat.CompanionProfiles]::Read($store.CardPath)
 Check (@(Revisions)[-1].Stage -eq 'withdrawn') 'restore persists a withdrawal receipt for the retired growth hypothesis'
 Check ($card.ProfileHistory.Count -eq 3 -and $card.ProfileHistory[-1].ParentId -eq $old -and $card.ProfileHistory[-1].RestoredFrom -eq $card.ProfileHistory[0].Id) 'restore appends a user revision linked to both parent and target'
 Check (!$card.Deep.Learning.Enabled -and @(Active).Count -eq 0 -and @([WhaleChat.SemanticLearning]::Current($store.Load(),$card)).Count -eq 0 -and $store.Load().Count -ge $count) 'restored settings invalidate prior candidates and keep actual events'
 $s.Reload();Click $near.FindName('TimelineLoad');Check (@(Items)[0].Header.Children[1].Text.StartsWith('恢复伴侣设定')) 'restored version survives reopening the data'
}finally{$w.Close()}
Setup 'partial';Seed 0 directness 1;OpenUI
try{
 Category '伴侣设定';$v0=@(Items|Where-Object {$_.Header.Children[1].Text -like '*v0'})[0];Expand $v0
 $confirm=@($v0.Content.Children|Where-Object {$_.Header -eq '恢复这个设定版本'})[0];Expand $confirm
 $handle=[IO.File]::Open($path,'Open','Read','Read')
 try{Click (@($confirm.Content.Children|Where-Object {$_.Content -eq '确认恢复为新版本'})[0])}finally{$handle.Dispose()}
 Check ($near.FindName('TimelineNotice').Text.Contains('回执稍后重试') -and !$s.ReadProfile().Deep.Learning.Enabled) 'separate file failure reports the saved profile and pending withdrawal precisely'
 Click $w.FindName('ChatNav');SendText $q
 Check (@(Revisions)[-1].Stage -eq 'withdrawn' -and !@($store.Load()|Where-Object {!$_.Mine -and !$_.ConsoleEvent})[-1].GrowthUse) 'next chat settles interrupted restoration before choosing a reply'
}finally{$w.Close()}
Setup 'practice';Seed 0 initiative 1;OpenUI
try{
 $attention=[WhaleChat.AttentionSnapshot]::new();$t=[datetime]::UtcNow.AddMinutes(4)
 foreach($i in 1..3){$null=$s.Tick($t.AddSeconds($i*3),$attention)}
 $saved=@($store.Load()|Where-Object {$_.Practice.Saved})[0]
 Click $near.FindName('TimelineLoad');Category '自我练习'
 $result=@(Items|Where-Object {$_.Header.Children[1].Text.EndsWith('结果')})[0];Expand $result
 Check (@($result.Content.Children|Where-Object {$_.Text -eq $saved.Practice.Note}).Count -eq 1) 'practice history opens the real saved page'
 Click $near.FindName('TimelineWork');$item=@(@(Items)[0].Content.Children|Where-Object {$_.Header -like '*待反馈'})[0];Expand $item
 Click (@($item.Content.Children|Where-Object {$_.Content -eq '这次做法合适'})[0]);Click $near.FindName('TimelineWork');Category '用户纠正'
 Check (@(Items|Where-Object {$_.Header.Children[1].Text -eq '练习反馈 · 保留'}).Count -eq 1) 'feedback from development view appears as a separate user action in history'
}finally{$w.Close()}
Setup 'branches';Seed 0 directness 1;OpenUI
try{
 Click $w.FindName('ChatNav');SendText '阅读：A《午后》：生活细节；B《末班车》：快速冲突。你会选哪本？'
 Click $w.FindName('ConsoleOpen');Click $w.FindName('NearToggle');$near.FindName('TimelineTab').IsSelected=$true;Pump;Category '人格枝条'
 $branch=@(Items|Where-Object {$_.Header.Children[1].Text -like '*选了《*'})[0];Expand $branch
 Check (@($branch.Content.Children|Where-Object {$_.Text -like '当前枝条*'}).Count -eq 1) 'timeline uses the actual reading choice and personality tree stance'
 Click $near.FindName('TimelineProfile');$near.FindName('GrowthEnabled').IsChecked=$false;Click $near.FindName('SaveCard')
 $near.FindName('TimelineTab').IsSelected=$true;Pump
 Check ($near.FindName('TimelineSummary').Text.Contains('跨日学习已关闭') -and [WhaleChat.GrowthEngine]::Active($store.Load(),$s.ReadProfile()).Count -eq 0) 'pausing learning in companion settings immediately removes effective growth'
}finally{$w.Close()}
Setup 'empty';OpenUI
try{Check (@($near.FindName('TimelineEntries').Children|Where-Object {$_.Text -like '还没有自主成长记录*'}).Count -eq 1) 'new companion has an explicit waiting state'}finally{$w.Close()}

