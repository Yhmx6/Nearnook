param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http
$assembly=(Resolve-Path $AssemblyPath).Path;$null=[Reflection.Assembly]::LoadFrom($assembly)
Add-Type -ReferencedAssemblies $assembly,System.Core -TypeDefinition @'
using System;using System.Collections.Generic;using System.Reflection;using System.Threading;using System.Threading.Tasks;using WhaleChat;
public class RoleDesktopApi:IChatApi {
 public string Body;public bool Hold;public TaskCompletionSource<string> Pending;
 public Task<string> CompleteAsync(ModelSettings s,string text,List<Message> rows,CancellationToken token){
  Body=(string)typeof(ChatApi).GetMethod("Payload",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{s,text,rows,false});
  if(Hold){Pending=new TaskCompletionSource<string>();return Pending.Task;}
  return Task.FromResult(Body.Contains("当前明确在临时扮演")?"舰桥故事已经开始。我们的对话只发生在这段演绎里。":"我们可以继续平时的交流。");
 }
}
public class RoleDesktopOffline:ILocalVectors {public bool Installed{get{return false;}}public Task<float[][]> Encode(string[] x,CancellationToken t){throw new Exception("network forbidden");}public void Dispose(){}}
'@
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
$dir=Join-Path $PWD ('build\g2-desktop-'+[guid]::NewGuid().ToString('N'));$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'));$api=[RoleDesktopApi]::new()
function OpenChat {
 $script:chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[RoleDesktopOffline]::new());$script:w=$chat.View
 $w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false;$w.Height=860;$w.Show()
 $script:session=$chat.GetType().GetField('session',$flags).GetValue($chat)
}
function Click($window,$name){$window.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
function Pump{$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle);$w.UpdateLayout()}
function Say($s){$w.FindName('Draft').Text=$s;Click $w Send;Pump}
function Check($ok,$label){if(!$ok){throw ('FAIL: '+$label)};Write-Host ('PASS: '+$label)}
function RoleEditor {
 Click $w ManageRole;Pump;$object=$chat.GetType().GetField('near',$flags).GetValue($chat)
 return $object.GetType().GetProperty('View',$flags).GetValue($object,$null)
}
function Capture($name){Pump;$bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new([int]$w.ActualWidth,[int]$w.ActualHeight,96,96,[Windows.Media.PixelFormats]::Pbgra32);$bitmap.Render($w);$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new();$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap));$stream=[IO.File]::Create((Join-Path $PWD ('build\G2-'+$name+'.png')));try{$encoder.Save($stream)}finally{$stream.Dispose()}}
OpenChat
try{
 Say '我喜欢喝乌龙茶';Say '我正在画一幅窗边画稿'
 $original=$session.ReadProfile();$baseline=[WhaleChat.CharacterState]::Build($store.Load(),[datetime]::UtcNow)
 $near=RoleEditor
 Check ($near.FindName('RoleplayStatus').Text -eq '未进入角色' -and $near.FindName('StartRole').IsEnabled) 'role editor opens without creating a session'
 $near.FindName('RoleName').Text='舰长';$near.FindName('RoleIdentity').Text='星舰的指挥官';$near.FindName('RoleTone').Text='冷静，严厉而讲道理';$near.FindName('RoleRules').Text='在虚构舰桥内共同决定航线。'
 Click $near StartRole
 Check ($session.ReadRoleplay().Status -eq 'active' -and $near.FindName('RoleName').IsReadOnly) 'desktop start commits role and locks its active definition'
 foreach($width in @(1060,440)){$w.Width=$width;Capture ('role-editor-'+$width);Check ($near.FindName('RoleIdentity').ActualWidth -gt 150 -and $near.FindName('PauseRole').IsEnabled) ('role editor remains operable at '+$width)}
 Click $w ChatNav
 Check ($w.FindName('RoleBanner').Text.Contains('正在扮演') -and $w.FindName('ExitRole').Visibility -eq 'Visible') 'chat clearly displays role scope and an accessible exit'
 Say '你误会我了';Say '我喜欢喝咖啡';Say '1分钟后问我舰队返航了吗'
 $now=[WhaleChat.CharacterState]::Build($store.Load(),[datetime]::UtcNow)
 Check ($now.Relationship -eq $baseline.Relationship -and $now.Mood -eq $baseline.Mood) 'actual role turns do not alter real relationship or mood'
 Check (@([WhaleChat.PreferenceMemory]::Entries($store.Load())).Count -eq 1 -and @([WhaleChat.PreferenceMemory]::Entries($store.Load()))[0].PreferenceValue -eq '乌龙茶') 'actual fictional coffee does not replace real tea preference'
 Check (@($store.Load()|Where-Object FollowUpDue).Count -eq 0) 'actual fictional reminder schedules no real follow-up'
 Check (@($store.Load()|Where-Object Scope -eq 'roleplay').Count -eq 6) 'actual role turns persist separate scopes'
 $settings=[WhaleChat.ModelSettings]::new().Change('https://fixture.invalid','fixture','local-fixture-only',$true);$chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
 Say '请继续舰桥故事'
 $payload=$api.Body|ConvertFrom-Json
 Check ($payload.messages[0].content.Contains('当前明确在临时扮演') -and $payload.messages[0].content.Contains('星舰的指挥官') -and $payload.messages[0].content.Contains('你是 AI')) 'actual production role payload contains temporary definition and fixed AI identity'
 Check (!$api.Body.Contains('乌龙茶') -and !$api.Body.Contains('窗边画稿') -and !$api.Body.Contains('本地偏好本') -and !$api.Body.Contains('个人目标与行动经历')) 'role model request excludes real preferences unfinished goals and memory context'
 Say '戏外你是谁'
 Check ($store.Load()[-1].Text.Contains('我是 AI')) 'outside identity query during roleplay is answered truthfully'
 Say '【剧情】立刻返航。【戏外】平时请更直接。'
 Check ($store.Load()[-2].Scope -eq 'unknown' -and $store.Load()[-2].ScopeSpans.Count -eq 2 -and $store.Load()[-1].Text.Contains('不据此修改')) 'mixed desktop input stores fragments and defers deep learning'
 $w.FindName('OutsideRole').IsChecked=$true;Say '以后可以直接给建议'
 Check ($store.Load()[-2].Scope -eq 'out_of_character' -and ([WhaleChat.CharacterState]::Build($store.Load(),[datetime]::UtcNow)).Impression.Contains('直接给建议')) 'explicit outside feedback can update an existing real communication preference'
 Check (!$w.FindName('OutsideRole').IsChecked -and $session.ReadProfile().ProfileRevisionId -eq $original.ProfileRevisionId) 'outside selector resets after one turn and feedback never rewrites protected profile'
 $api.Hold=$true;Say '等待舰长给出下一步'
 Check ($null -ne $api.Pending -and $null -ne $chat.GetType().GetField('request',$flags).GetValue($chat)) 'held API simulates an actual in-flight role response'
 Click $w ExitRole;$afterExit=$store.Load().Count;$api.Pending.SetResult('迟到的舰长回复不能进入现实');Pump
 Check ($session.ReadRoleplay().Status -eq 'ended' -and $store.Load().Count -eq $afterExit -and !(@($store.Load()|Where-Object {$_.Text.Contains('迟到的舰长回复')}).Count)) 'exiting while awaiting model rejects a cancellation-ignoring late response'
 Check ($w.FindName('Draft').Text -eq '等待舰长给出下一步' -and $w.FindName('Issue').Text.Contains('未保存')) 'late response leaves draft and explains no commit'
 $api.Hold=$false;Say '接着聊今天的安排'
 Check (!$api.Body.Contains('星舰的指挥官') -and !$api.Body.Contains('舰桥故事') -and $api.Body.Contains('窗边画稿')) 'after exit real payload restores unfinished drawing without role history'
 $near=RoleEditor;Click $near StartRole;Click $w ChatNav
 $roleId=$session.ReadRoleplay().SessionId;$w.Close();OpenChat
 Check ($session.ReadRoleplay().Status -eq 'paused' -and $session.ReadRoleplay().SessionId -eq $roleId -and $w.FindName('RoleBanner').Text.Contains('已暂停')) 'actual desktop restart displays paused role and retains its identity'
 $near=RoleEditor;Click $near ResumeRole;Click $w ChatNav
 Check ($session.ReadRoleplay().Status -eq 'active') 'desktop can explicitly resume the paused role'
 $count=$store.Load().Count;$locked=[IO.File]::Open((Join-Path $dir 'conversation.json'),[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::Read)
 try{Say '这是保存失败测试'}finally{$locked.Dispose()}
 Check ($store.Load().Count -eq $count -and $w.FindName('Draft').Text -eq '这是保存失败测试' -and $w.FindName('Issue').Text.Contains('未保存')) 'desktop disk failure retains draft without publishing a role turn'
 Click $w Send;Pump
 Check ($store.Load().Count -eq $count+2 -and $w.FindName('Draft').Text -eq '') 'desktop retry commits exactly one cached role turn'
 foreach($width in @(1060,440)){$w.Width=$width;Capture ('role-chat-'+$width)}
 Click $w ExitRole
 Check ($session.ReadRoleplay().Status -eq 'ended' -and $w.FindName('RoleBanner').Text.Contains('伴侣本体')) 'exit returns visible chat to companion mode'
}finally{$w.Close()}
Write-Host ('FIXTURE_DIR='+$dir)
