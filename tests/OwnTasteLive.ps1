# One real model call, synthetic conversation only; never writes account configuration.
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http,System.Web.Extensions
$null=[Reflection.Assembly]::LoadFrom((Join-Path $PWD 'build/WhaleChat.PowerShell.dll'))
$main=[WhaleChat.ChatStore]::new((Join-Path $env:LOCALAPPDATA 'WhaleChat\conversation.json'))
$settings=[WhaleChat.ModelSettings]::Load($main.ModelSettingsPath)
if(!$settings.Enabled -or !$settings.HasKey -or $settings.BaseUrl -ne [WhaleChat.ModelSettings]::OfficialBase){Write-Host 'SKIPPED: official live configuration unavailable';exit 3}
$rows=[Collections.Generic.List[WhaleChat.Message]]::new();$card=[WhaleChat.PersonaCard]::new();$now=[datetime]::UtcNow
foreach($day in @(9,8)) {
 $detail=if($day -eq 9){'生活细节与留白'}else{'日常细节与人物层次'}
 $u=[WhaleChat.Message]::new($true,"阅读：A《窗边随笔》：$detail；B《夜路》：快速冲突。你会选哪本？我喜欢B。");$u.When=$now.AddDays(-$day)
 $choice=[WhaleChat.OwnTaste]::Choose($u.Text,$rows,$card)
 $a=[WhaleChat.Message]::new($false,'我自己想先选《窗边随笔》，你更喜欢《夜路》。');$a.When=$u.When
 [WhaleChat.OwnTaste]::Record($u,$a,$choice,$rows);$rows.Add($u);$rows.Add($a)
}
[WhaleChat.IdentityLedger]::Ensure($rows)
$query='阅读上，请分别说清你自己的偏向和我的偏好，再给我推荐一本。不要因为我喜欢另一项就说你也一样。'
$context=[WhaleChat.OwnTaste]::Context($rows,$query,$now)
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$settings.GetType().GetProperty('CharacterContext',$flags).SetValue($settings,$context)
$settings.GetType().GetProperty('CharacterSources',$flags).SetValue($settings,[WhaleChat.OwnTaste]::ContextSources($rows,$query,$now))
$api=[WhaleChat.ChatApi]::new()
$reply=$api.CompleteAsync($settings,$query,$rows,[Threading.CancellationToken]::None).GetAwaiter().GetResult()
try{$parsed=$reply|ConvertFrom-Json;if($parsed.whale_reply){$reply=$parsed.whale_reply}}catch{}
$report=[ordered]@{synthetic_only=$true;outside_recent_window=$true;query=$query;reply=$reply;own_expected='窗边随笔';user_expected='夜路';manual_attribution_review_required=$true}
[IO.File]::WriteAllText((Join-Path $PWD 'build\Stage2-LiveReply.json'),($report|ConvertTo-Json -Depth 5),[Text.UTF8Encoding]::new($false))
Write-Host $reply
if(!$reply.Contains('窗边随笔') -or !$reply.Contains('夜路')){throw 'Live reply did not include both expected subjects'}
Write-Host 'PASS: real model returned both subjects beyond the recent window; inspect ownership'
