$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -HelpersOnly
$folder=Join-Path $project ('build/whale-persona-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $folder 'conversation.json'))
$api=[G3Api]::new();$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new());$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
try{
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
 Click $w ConsoleOpen;Click $w NearToggle;Pump
 $flags=[Reflection.BindingFlags]'Instance,NonPublic';$editor=$chat.GetType().GetField('near',$flags).GetValue($chat)
 $near=$editor.GetType().GetProperty('View',$flags).GetValue($editor,$null);$near.FindName('CharacterTabs').SelectedIndex=5
 $near.FindName('LockExploration').IsChecked=$false;Click $near WhalePreset
 Check ($near.FindName('ProfileAge').Text -eq '20' -and !$near.FindName('LockExploration').IsChecked -and !(Test-Path $store.CardPath)) 'loading preset fills fields without saving or disturbing unsaved locks'
 $near.FindName('LockExploration').IsChecked=$true;Click $near SaveCard;Pump
 $card=[WhaleChat.CompanionProfiles]::Read($store.CardPath);Check ($card.Deep.Name -eq 'DeepSeek娘' -and $card.ProfileVersion -eq 1 -and $card.Deep.Age -eq 20 -and $card.Interests.Contains('Lo-Fi') -and $card.Deep.Appearance.Contains('鲸尾')) 'desktop save persists the authored card with revision history'
 Check (!$card.Deep.Learning.Enabled -and $card.Deep.Learning.LockedDimensions.Count -eq 4 -and $store.Load().Count -eq 0) 'persona produces neither conversation nor growth'
 Click $w ChatNav;Say '你是谁' $false;Check ($store.Load()[-1].Text.Contains('AI') -and $store.Load()[-1].Text.Contains('DeepSeek娘')) 'chat explains AI identity and active persona'
 Say '蓝色大肥鱼' $false;Check ($store.Load()[-1].Text.Contains('流线型')) 'offline companion treats the authored nickname as teasing'
 Say '你叫什么名字' $false;Check ($store.Load()[-1].Text -eq '我叫DeepSeek娘。') 'name query uses user-configured card'
 foreach($pick in 'A','B'){
  $line='阅读：A《巷口》：生活细节；B《急转》：高速追逐。你会选哪本？我喜欢'+$pick+'。'
  $choice=[WhaleChat.OwnTaste]::Choose($line,$store.Load(),$card)
  Check ($choice.Selected -eq 0 -and $choice.UserPick -eq $(if($pick -eq 'A'){0}else{1})) ('personal taste can agree or differ: user '+$pick)
 }
 Say '你的设定年龄' $false;Check ($store.Load()[-1].Text.Contains('20')) 'chat returns configured age'
 Say '你的外貌' $false;Check ($store.Load()[-1].Text.Contains('鲸尾')) 'chat describes configured appearance'
 Say '你可以不同意我' $false;Check (!$store.Load()[-1].Proposal -and $store.Load()[-1].Text.Contains('不同看法')) 'locked persona acknowledges permission without collecting evidence'
 Say '我不希望你这样做' $false;Check (!$store.Load()[-1].Proposal -and $store.Load()[-1].Text.Contains('停下')) 'local refusal acknowledges stopping'
 Click $w ManageRole;Pump;Click $near DinerPreset
 $session=$chat.GetType().GetField('session',$flags).GetValue($chat)
 Check (!$session.ReadRoleplay() -and $near.FindName('RoleName').Text.Contains('深海算力食堂')) 'role preset is a draft until explicitly entered'
 Click $near StartRole;Pump;Check ($session.ReadRoleplay().Status -eq 'active' -and !$near.FindName('DinerPreset').IsEnabled) 'role starts only on demand and its editor locks'
 Click $w ChatNav;Say '你可以不同意我' $false;Check ($store.Load()[-1].Scope -eq 'roleplay' -and !$store.Load()[-1].Proposal) 'diner dialogue stays in role scope'
 Click $w ManageRole;Pump;Click $near EndRole;Pump
 Check ($session.ReadRoleplay().Status -eq 'ended' -and [WhaleChat.CompanionProfiles]::Read($store.CardPath).Deep.Name -eq 'DeepSeek娘') 'leaving diner restores the same companion'
}finally{$w.Close()}

