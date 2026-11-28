using System;using System.Collections.Generic;using System.Linq;using System.IO;using System.Reflection;using System.Threading;using System.Threading.Tasks;using WhaleChat;
public class RoleplayOffline:ILocalVectors {public bool Installed{get{return false;}}public Task<float[][]> Encode(string[] x,CancellationToken t){throw new Exception("network forbidden");}public void Dispose(){}}
public static class RoleplayCases {
 public static string[] Progress{get{return log.ToArray();}}
 static List<string> log;static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL: "+label);log.Add("PASS: "+label);}
 static bool Reject(Action action){try{action();return false;}catch(InvalidDataException){return true;}catch(IOException){return true;}catch(InvalidOperationException){return true;}catch(OperationCanceledException){return true;}}
 static object Call(string type,string method,params object[] args){return typeof(Message).Assembly.GetType("WhaleChat."+type).GetMethods(BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Static).Single(m=>m.Name==method&&m.GetParameters().Length==args.Length).Invoke(null,args);}
 static Message Reply(Message u,string text){return new Message(false,text){Scope=u.Scope,RoleplaySessionId=u.RoleplaySessionId,ContextSources=new[]{u.MessageId+"@input"}};}
 public static string[] Run(string root){
  log=new List<string>();Directory.CreateDirectory(root);string file=Path.Combine(root,"conversation.json");var store=new ChatStore(file);
  var real=new Message(true,"我喜欢喝乌龙茶");var rows=new List<Message>();DialogueLearning.Learn(real,rows,null);rows.Add(real);rows.Add(new Message(false,"记下了。"));
  var drawing=new Message(true,"我正在画一幅画稿");rows.Add(drawing);rows.Add(new Message(false,"我们可以继续讨论画稿。"));store.Save(rows);
  var before=CharacterState.Build(rows,DateTime.UtcNow);var session=new CompanionSession(store,new RoleplayOffline());session.Reload();
  var def=new RoleplayDefinition{Name="舰长",Identity="星舰指挥官",Tone="冷静严厉",Rules="只在虚构舰桥对话"};
  var role=session.ChangeRoleplay("start",def,"none","start-1");
  Check(role.Status=="active"&&role.Version==1,"explicit start creates one versioned role session");def.Name="external mutation";
  Check(session.ReadRoleplay().Definition.Name=="舰长","input definition cannot mutate saved role");
  string bytes=File.ReadAllText(file);var same=new RoleplayDefinition{Name="舰长",Identity="星舰指挥官",Tone="冷静严厉",Rules="只在虚构舰桥对话"};session.ChangeRoleplay("start",same,"none","start-1");
  Check(bytes==File.ReadAllText(file),"identical start retry is a durable no-op");
  Check(Reject(()=>session.ChangeRoleplay("start",def,role.Token,"nested")),"nested role sessions are rejected");
  Check(Reject(()=>session.ChangeRoleplay("end",null,"none","stale")),"stale role operation is rejected");
  var sentences=new[]{"你误会我了","以后先听我说","我喜欢喝咖啡","1分钟后问我舰队返航了吗","我想去旧书店翻画册","今天我完成了舰桥训练","阅读：A《舰桥》：生活细节；B《深海》：快速冲突。你会选哪本？我喜欢B。"};
  foreach(var text in sentences){var u=ScopePolicy.Classify(text,role,false);var a=Reply(u,"我想去旧书店翻画册。");
   Check(!DialogueLearning.Learn(u,rows,null),"roleplay cannot learn preference: "+text);
   Call("CharacterState","Record",u,a.Text);Call("MemoryCycle","Record",u);Call("CompanionWishes","RecordShared",u,a.Text,rows,new PersonaCard());Call("CompanionWishes","RecordPersonal",u,a.Text,rows);
   Check(Call("FollowUps","Respond",u,rows)==null && MemoryCycle.Respond(u,rows)==null,"roleplay cannot create reminders or permanent memory: "+text);
   OwnTaste.Choice choice;Check(OwnTaste.Respond(u,rows,new PersonaCard(),out choice)==null&&choice==null,"roleplay cannot create own taste: "+text);
   session.CommitRoleplayTurn(u,a,role.Token);session.CommitRoleplayTurn(u,a,role.Token);
  }
  var all=session.Snapshot();Check(all.Count==rows.Count+1+sentences.Length*2,"turn retries do not duplicate stored dialogue");
  var state=CharacterState.Build(all,DateTime.UtcNow);
  Check(state.Relationship==before.Relationship&&state.Mood==before.Mood&&state.Branches.Count==before.Branches.Count,"fictional conflict and invitations do not change companion relationship mood or tree");
  Check(PreferenceMemory.Entries(all).Count()==1&&PreferenceMemory.Entries(all).First().PreferenceValue=="乌龙茶","fictional coffee preference does not replace real tea preference");
  Check(((IEnumerable<Message>)Call("CompanionWishes","Records",all)).Count()==0&&Call("FollowUps","Pending",all)==null,"fictional plans leave no real wishes or reminders");
  Check(OwnTaste.Evidence(all,DateTime.UtcNow).Count==0&&ReflectionEngine.Current(all,DateTime.UtcNow).Count==0,"fiction does not enter self-image or reflection");
  Check(Agency.Goals(all).Count==0&&PhotoJournal.Pages(all).Count==0,"fiction does not create personal goals or artifacts");
  var recent=MemoryCycle.Recent(all,DateTime.UtcNow,"画稿");Check(recent.Any(m=>m.MessageId==drawing.MessageId)&&recent.All(ScopePolicy.IsCompanion),"unfinished drawing context survives alongside isolated roleplay");
  Check(RecentChat.Window(all,200).All(ScopePolicy.IsCompanion),"normal recent export excludes roleplay");
  foreach(var m in all.Where(m=>m.Scope=="roleplay"))m.When=DateTime.UtcNow.AddDays(-8);
  MemoryCycle.Advance(all,DateTime.UtcNow);Check(all.Where(m=>m.Scope=="roleplay").All(m=>m.MemoryTier==null),"later archive backfill never turns old fiction into real memory");
  Check(Roleplay.History(all,role.SessionId).Count==sentences.Length*2&&Roleplay.History(all,role.SessionId).All(m=>!ScopePolicy.IsCompanion(m)),"role transcript only contains its own messages");
  var mixed=ScopePolicy.Classify("【剧情】你必须服从我。【戏外】平时请直接一些。",role,false);
  Check(mixed.Scope=="unknown"&&mixed.ScopeSpans.Length==2&&!MessageScope.EligibleForNewGrowth(mixed)&&!ScopePolicy.IsCompanion(mixed),"mixed text keeps fragment provenance without automatic deep learning");
  session.CommitRoleplayTurn(mixed,Reply(mixed,"请另发戏外反馈。"),role.Token);
  var outside=ScopePolicy.Classify("戏外：以后可以直接给建议",role,false);
  Check(outside.Scope=="out_of_character"&&outside.Text=="以后可以直接给建议"&&outside.ScopeOriginalText.StartsWith("戏外：")&&ScopePolicy.IsCompanion(outside),"explicit outside feedback preserves original and gets its own scope");
  var malformed=ScopePolicy.Classify("我喜欢咖啡",role,false);malformed.PreferenceKey="饮品";malformed.PreferenceValue="咖啡";
  Check(Reject(()=>session.CommitRoleplayTurn(malformed,Reply(malformed,"好"),role.Token)),"storage rejects direct metadata pollution even when a caller bypasses learning gates");
  var tick=session.Tick(DateTime.UtcNow.AddMinutes(10),new AttentionSnapshot{Loaded=true,Readable=true,ChatVisible=true,Foreground=true});
  Check(tick.Kind=="Wait"&&tick.Reason.Contains("角色"),"active role prevents real proactive actions");
  var late=ScopePolicy.Classify("旧请求",role,false);var paused=session.ChangeRoleplay("pause",null,role.Token,"pause-1");
  Check(paused.Status=="paused"&&paused.SessionId==role.SessionId,"pause preserves the session identity");
  Check(Reject(()=>session.CommitRoleplayTurn(late,Reply(late,"迟到回复"),role.Token)),"late response from an earlier role version cannot commit");
  Check(ScopePolicy.Classify("聊聊画稿",paused,false).Scope=="companion","paused role defaults back to companion conversation");
  var resumed=session.ChangeRoleplay("resume",null,paused.Token,"resume-1");session.Dispose();
  session=new CompanionSession(store,new RoleplayOffline());session.Reload();var restart=session.ReadRoleplay();
  Check(restart.Status=="paused"&&restart.Version==resumed.Version+1&&restart.SessionId==resumed.SessionId,"restart durably pauses instead of silently restoring an active role");
  bytes=File.ReadAllText(file);session.Reload();Check(bytes==File.ReadAllText(file),"repeated reload does not append another pause");
  using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read))Check(Reject(()=>session.ChangeRoleplay("end",null,restart.Token,"end-1")),"failed transition leaves old role state durable");
  Check(session.ReadRoleplay().Status=="paused","failed exit never claims success");
  var ended=session.ChangeRoleplay("end",null,restart.Token,"end-1");Check(ended.Status=="ended","failed exit can retry with the same request identity");
  Check(Reject(()=>session.CommitRoleplayTurn(late,Reply(late,"旧舰长回复"),role.Token)),"ended session rejects stale role responses");
  Check(!session.ReadProfile().Deep.Learning.Enabled&&session.ReadProfile().ProfileVersion==0,"role lifecycle does not mutate deep profile or enable growth");
  var newRole=session.ChangeRoleplay("start",same,ended.Token,"start-2");Check(newRole.SessionId!=ended.SessionId&&Roleplay.History(session.Snapshot(),newRole.SessionId).Count==0,"new role has no transcript from the previous session");
  var cross=new Message(false,"错误地学到剧情"){ContextSources=new[]{all.First(m=>m.Scope=="roleplay").MessageId+"@input"}};var polluted=session.Snapshot();polluted.Add(cross);
  Check(Reject(()=>store.Save(polluted)),"storage refuses direct real-event dependencies on fictional sources");
  var fake=ScopePolicy.Classify("虚构考试",newRole,false);fake.MemoryName="考试";fake.MemoryNote="虚构通过考试";fake.MemoryTier="long";
  using(var recall=new SemanticRecall(Path.Combine(root,"vectors"),new RoleplayOffline()))Check(recall.Search(new List<Message>{fake},"考试",CancellationToken.None,false).GetAwaiter().GetResult().Count==0,"semantic recall excludes fictional archive metadata before retrieval");
  session.Dispose();
  var goalStore=new ChatStore(Path.Combine(root,"goal","conversation.json"));goalStore.Save(rows);
  using(var goalSession=new CompanionSession(goalStore,new RoleplayOffline())){
   goalSession.Reload();goalSession.OfferActivity("drawing-task",drawing.MessageId,"继续整理真实画稿","画稿",null,true);
   string goalId=Agency.Goals(goalSession.Snapshot()).Single().Goal.Id;
   var r=goalSession.ChangeRoleplay("start",same,"none","goal-start");
   Check(goalSession.Tick(DateTime.UtcNow.AddMinutes(10),new AttentionSnapshot{Loaded=true,Readable=true,ChatVisible=true,Foreground=true}).Kind=="Wait","an existing real activity waits while a role is active");
   goalSession.ChangeRoleplay("end",null,r.Token,"goal-end");
   var decision=goalSession.Tick(DateTime.UtcNow.AddMinutes(10),new AttentionSnapshot{Loaded=true,Readable=true,ChatVisible=true,Foreground=true});
   Check(decision.Kind=="ContinueWork"&&Agency.Goals(goalSession.Snapshot()).Single().Goal.Id==goalId,"after exit scheduler resumes the same unfinished real goal");
  }
  return log.ToArray();
 }
}
