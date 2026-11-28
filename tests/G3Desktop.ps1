param([switch]$Live,[switch]$HelpersOnly,[string]$ReleaseAssembly)
$ErrorActionPreference='Stop'
$project=Split-Path $PSScriptRoot -Parent
$binary=if($Live){'build/WhaleChat.PowerShell.dll'}else{'build\WhaleChat.Fixture.dll'}
$dll=if($ReleaseAssembly){(Resolve-Path -LiteralPath $ReleaseAssembly).Path}else{Join-Path $project $binary}
Add-Type -AssemblyName PresentationFramework,System.Net.Http,System.Web.Extensions
if($Live){$reference=Join-Path $project 'build\WhaleChat.G3Live.dll';Copy-Item -LiteralPath $dll -Destination $reference -Force;$dll=$reference}
$null=[Reflection.Assembly]::LoadFrom($dll)
Add-Type -ReferencedAssemblies $dll,System.Core,System.Web.Extensions,System.Net.Http -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using WhaleChat;
public class G3Api:IChatApi {
 public string Fault="",Body,LiveContent;
 public int Calls,InputTokens,OutputTokens;public bool Live;
 public TaskCompletionSource<string> Delayed;
 class Meter:DelegatingHandler {
  G3Api owner;
  public Meter(G3Api owner):base(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){this.owner=owner;}
  protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct){
   var r=await base.SendAsync(request,ct);
   if(r.IsSuccessStatusCode){
    var json=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(await r.Content.ReadAsStringAsync());
    if(json.ContainsKey("usage")){var u=(Dictionary<string,object>)json["usage"];owner.InputTokens+=Convert.ToInt32(u["prompt_tokens"]);owner.OutputTokens+=Convert.ToInt32(u["completion_tokens"]);}
   }
   return r;
  }
 }
 public async Task<string> CompleteAsync(ModelSettings s,string text,List<Message> rows,CancellationToken token){
  Calls++;Body=(string)typeof(ChatApi).GetMethod("Payload",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{s,text,rows,false});
  if(Live){using(var client=new HttpClient(new Meter(this)))return LiveContent=await new ChatApi(client).CompleteAsync(s,text,rows,token);}
  if(Fault=="timeout")throw new OperationCanceledException();
  var data=new Dictionary<string,string>{{"field","directness"},{"direction","increase"},{"quote",text},{"sourceId",Regex.Match(Body,@"sourceId=(msg_[a-z0-9]+)").Groups[1].Value},{"profileId",Regex.Match(Body,@"profileId=(profile_[a-zA-Z0-9_]+)").Groups[1].Value}};
  if(Fault=="delay"){Delayed=new TaskCompletionSource<string>();await Delayed.Task;}
  if(data.ContainsKey(Fault))data[Fault]="bad";
  return new JavaScriptSerializer().Serialize(new { whale_reply="我记得你这次的反馈。", growth=Fault=="format"?(object)new[]{1,2}:data });
 }
}
public class G3Vectors:ILocalVectors{public bool Installed{get{return false;}}public Task<float[][]> Encode(string[] x,CancellationToken t){throw new InvalidOperationException();}public void Dispose(){}}
'@
function Check($ok,$s){if(!$ok){throw "FAIL $s"};Write-Host "PASS $s"}
function Click($win,$name){$win.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
function Pump{$w.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)}
function Say($s,$outside){$w.FindName('OutsideRole').IsChecked=$outside;$w.FindName('Draft').Text=$s;Click $w Send;Pump}
function Candidates {@([WhaleChat.SemanticLearning]::Current($store.Load(),[WhaleChat.CompanionProfiles]::Read($store.CardPath)))}
if($HelpersOnly){return}
$dir=Join-Path $project ('build\g3-fixture-'+[guid]::NewGuid().ToString('N'))
$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
$profile=[WhaleChat.CompanionProfiles]::Read($store.CardPath);$profile.Deep.Learning.LockedDimensions=@()
$profile=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$profile,$profile.ProfileRevisionId,'test-unlock')
$api=[G3Api]::new();$api.Live=$Live.IsPresent
$chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new());$w=$chat.View
$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowInTaskbar=$false;$w.ShowActivated=$false
$flags=[Reflection.BindingFlags]'Instance,NonPublic'
try{
 [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher))
 $w.Show()
 if($Live){$settings=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat\model-settings.json'));if(!$settings.Enabled){throw 'Model disabled'}}
 else{$settings=[WhaleChat.ModelSettings]::new().Change('https://fixture.invalid','fixture','local-fixture-only',$true)}
 $chat.GetType().GetField('settings',$flags).SetValue($chat,$settings)
 if($Live){
  $results=@()
  foreach($case in @(@('以后聊摄影时，希望你直接说出意见。','directness'),@('平时选书时，请你先开口。','initiative'),@('朋友说以后你可以更主动。','none'),@('今天可以直接一点。','none'))){
   $watch=[Diagnostics.Stopwatch]::StartNew();$n=$store.Load().Count;$calls=$api.Calls
   Say $case[0] $true
   while($null -ne $chat.GetType().GetField('request',$flags).GetValue($chat) -and $watch.Elapsed.TotalSeconds -lt 75){Start-Sleep -Milliseconds 40;Pump}
   $rows=$store.Load();$field=if($rows.Count -eq $n+2){if($rows[-1].Proposal){$rows[-1].Proposal.Field}else{'none'}}else{'request-failed'}
   $results+=[ordered]@{input=$case[0];expected=$case[1];observed=$field;matched=($field -eq $case[1]);elapsedMs=$watch.ElapsedMilliseconds;calls=$api.Calls-$calls}
   if($field -eq 'request-failed'){Write-Host $w.FindName('Issue').Text;break}
  }
  [ordered]@{model=$settings.Model;inputTokens=$api.InputTokens;outputTokens=$api.OutputTokens;requests=$api.Calls;results=$results}|ConvertTo-Json -Depth 5|Set-Content (Join-Path $project 'build\G3-Live.json') -Encoding UTF8
  $results|ForEach-Object {Write-Host ($_.observed+' / '+$_.expected)};return
 }
 $sentence='以后聊摄影时，请你开门见山。'
 Say $sentence $true
 Check (@(Candidates).Count -eq 1 -and $store.Load()[-1].Proposal.Origin -eq 'model-feedback') 'normal desktop submit validates and persists model envelope'
 Say $sentence $true;Check (@(Candidates).Count -eq 1) 'repetition counts as one observation'
 foreach($fault in @('sourceId','profileId','field','direction','quote','format')){
  $api.Fault=$fault;Say $sentence $true;Check (!$store.Load()[-1].Proposal) ("reject invalid "+$fault)
 }
 $n=$store.Load().Count;$api.Fault='timeout';Say $sentence $true
 Check ($store.Load().Count -eq $n) 'timeout publishes no conversation or candidate'
 $api.Fault='delay';Say $sentence $true
 $profile.Deep.Values='测试中的新基线';$profile=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$profile,$profile.ProfileRevisionId,'changed')
 $api.Delayed.SetResult('ready');Pump
 Check (!$store.Load()[-1].Proposal -and @(Candidates).Count -eq 0) 'late proposal discarded and old profile observations retired'
 $q='阅读：A《海边》：生活细节；B《追逐》：快速冲突。你会选哪本？'
 $session=$chat.GetType().GetField('session',$flags).GetValue($chat);$session.Reload()
 Say $q $false
 Check ($store.Load()[-1].Proposal.Field -eq 'situated-choice') 'local independent comparison has concrete source'
 $data=$store.Load();$id=$data[-1].OwnChoice.Id;$null=[WhaleChat.OwnTaste]::Revoke($data,$id);$store.Save($data)
 Check (@(Candidates).Count -eq 0) 'revoked choice disappears on reload'
 $api.Fault='';$session.Reload()
 $profile.Deep.Learning.LockedDimensions=@('directness');$profile=[WhaleChat.CompanionProfiles]::SaveUser($store.CardPath,$profile,$profile.ProfileRevisionId,'locked');$session.Reload()
 Say $sentence $true;Check (!$store.Load()[-1].Proposal) 'locked dimension rejects otherwise valid proposal'
 Check (![WhaleChat.CompanionProfiles]::Read($store.CardPath).Deep.Learning.Enabled) 'observations do not enable automatic personality changes'
 $session.Reload()
 foreach($lead in @('为了陪我','因为要交作业','仅这次')){
  $question='摄影：A《码头》：生活细节；B《列车》：快速冲突。'+$lead+'，你偏向哪张？我喜欢B。'
  Say $question $false
  $last=$store.Load()[-1]
  Check (!$last.OwnChoice -and !$last.Proposal) ("situated request cannot become self preference "+$lead)
 }
 Say '阅读：A《午后》：生活细节；B《末班车》：快速冲突。不用陪我，你更中意哪本？' $false
 Check ($store.Load()[-1].Proposal.Direction -eq '午后') 'paraphrase and freedom to disagree retain independent selection'
 Click $w ConsoleOpen;Click $w NearToggle
 $editor=$chat.GetType().GetField('near',$flags).GetValue($chat);$near=$editor.GetType().GetProperty('View',$flags).GetValue($editor,$null)
 $near.FindName('CharacterTabs').SelectedIndex=8;Pump
 $panel=@($near.FindName('ReflectionNotes').Children|Where-Object {$_.Header -like '成长候选*'})[0]
 Check ($panel.Content.Children[0].Text.Contains('午后') -and $panel.Content.Children[0].Text.Contains('msg_')) 'reflection panel exposes candidate choice and original evidence'
 $role=[WhaleChat.RoleplayState]::new();$role.SessionId='test-ship';$role.Status='active'
 foreach($line in @('戏外：以后请你直接一点。回到剧情：现在返航。','现在返航。戏外说一下，以后请你直接一点。')){
  $mixed=[WhaleChat.ScopePolicy]::Classify($line,$role,$true)
  Check ($mixed.Scope -eq 'unknown' -and $mixed.ScopeSpans.Count -eq 2 -and ![WhaleChat.SemanticLearning]::FeedbackField($mixed)) 'mixed natural scope markers isolate both clauses'
 }
 $i=0
 foreach($row in Import-Csv (Join-Path $PSScriptRoot 'G3-holdout.tsv') -Delimiter ([char]9) -Encoding UTF8){
  $i++;$m=[WhaleChat.Message]::new($true,$row.input);$m.Scope=$row.scope
  if($row.scope -eq 'companion'){$value=[WhaleChat.SemanticLearning]::Motive($row.input)}
  else{$value=[WhaleChat.SemanticLearning]::FeedbackField($m);if(!$value){$value='none'}}
  Check ($row.expected -eq $value) ("held-out example "+$i)
 }
}finally{$w.Close()}

