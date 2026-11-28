from pathlib import Path
import re
root=Path(__file__).resolve().parent.parent
if 'RoleplayChat.cs' in (root/'Build.cmd').read_text(encoding='utf-8-sig'):
 print('G2 gate edits already installed; do not reapply this one-time source transformation.')
 raise SystemExit(0)
def change(file,old,new):
 p=root/file;s=p.read_text(encoding='utf-8-sig');assert old in s,(file,old);p.write_text(s.replace(old,new,1),encoding='utf-8')
def inject(file,signature,code):
 p=root/file;s=p.read_text(encoding='utf-8-sig');start=s.index(signature);pos=s.index('{',start)+1;s=s[:pos]+'\n            '+code+'\n'+s[pos:];p.write_text(s,encoding='utf-8')
readers={
 'ConversationMemory.cs':[('Window(List<Message> history, int rounds)','history'),('Entries(List<Message> history)','history')],
 'MemoryCycle.cs':[('Recent(List<Message> history,DateTime now,string query)','history'),('Facts(List<Message> h)','h')],
 'Character.cs':[('Build(List<Message> history, DateTime now)','history')],
 'OwnTaste.cs':[('Evidence(List<Message> rows,DateTime now)','rows'),('Choose(string text,List<Message> rows,PersonaCard card)','rows')],
 'ReflectionEngine.cs':[('Current(List<Message> rows,DateTime now)','rows'),('Propose(List<Message> rows,DateTime now)','rows'),('EvidenceValid(List<Message> rows,string id)','rows')],
 'FollowUps.cs':[('Pending(List<Message> history)','history'),('Quiet(List<Message> history)','history')],
 'CompanionWishes.cs':[('Records(List<Message> rows)','rows'),('Context(List<Message> rows,string text,DateTime now)','rows')],
 'PhotoJournal.cs':[('Paused(List<Message> rows)','rows'),('TopicPaused(List<Message> rows)','rows'),('Valid(List<Message> rows,JournalPage page)','rows'),('Pages(List<Message> rows)','rows'),('Candidate(List<Message> rows,PersonaCard card,DateTime now)','rows')],
 'Agency.cs':[('Experiences(List<Message> rows,DateTime now)','rows'),('DeferSharing(List<Message> rows,DateTime now)','rows')],
 'SemanticRecall.cs':[('TurnQuery(List<Message> history,string text)','history')],
 'IdentityLedger.cs':[('Recent(List<Message> rows,DateTime now)','rows')],
 'DecisionLoop.cs':[('Choose(List<Message> rows,DateTime now,AttentionSnapshot attention,','rows')],
 'DialogueLearning.cs':[('Immediate(string text, List<Message> history)','history')]
}
for file,items in readers.items():
 for signature,param in items:inject(file,signature,f'{param}=ScopePolicy.Companion({param});')
guards={
 'PreferenceLearning.cs':[('Learn(Message user, List<Message> next)','user','false'),('Store(Message user, List<Message> next,','user','false')],
 'DialogueLearning.cs':[('Observe(Message user, string answer, MemoryCandidate c)','user',''),('Learn(Message user, List<Message> next, MemoryCandidate candidate)','user','false')],
 'ConversationMemory.cs':[('LocalResponse(Message user, List<Message> next,','user','null')],
 'MemoryCycle.cs':[('Record(Message user)','user',''),('Respond(Message u,List<Message> h,List<Message> selected)','u','null'),('Capture(Message m)','m','false')],
 'Character.cs':[('ForgetBranch(Message user, List<Message> history)','user','null'),('Record(Message user, string answer)','user','')],
 'FollowUps.cs':[('Respond(Message user, List<Message> next)','user','null')],
 'CompanionWishes.cs':[('RecordShared(Message user,','user',''),('RecordPersonal(Message user,','user',''),('Respond(Message user,','user','null')],
 'PhotoTaste.cs':[('Respond(Message user,','user','null'),('RecordVisualChoice(Message user,','user','')],
 'OwnTaste.cs':[('Record(Message user,Message answer,','user',''),('RecordPhotoChoice(Message user,','user','')],
}
for file,items in guards.items():
 for signature,param,ret in items:inject(file,signature,f'if(!ScopePolicy.IsCompanion({param}))return {ret};')
inject('OwnTaste.cs','Respond(Message user,List<Message> rows,PersonaCard card,out Choice decision)','decision=null;if(!ScopePolicy.IsCompanion(user))return null;')
inject('Agency.cs','ValidGoal(List<Message> rows,Message work)','if(work==null || !ScopePolicy.IsCompanion(work))return false;rows=ScopePolicy.Companion(rows);')
change('SemanticRecall.cs','return m.Mine && m.MemoryTier=="long"','return ScopePolicy.IsCompanion(m) && m.Mine && m.MemoryTier=="long"')
change('MemoryCycle.cs','if(!m.Mine || m.When.ToUniversalTime()>now.ToUniversalTime()) continue;','if(!ScopePolicy.IsCompanion(m) || !m.Mine || m.When.ToUniversalTime()>now.ToUniversalTime()) continue;')
change('IdentityLedger.cs','        public static string Reference(Message m)', '        public static string Reference(Message m)')
change('IdentityLedger.cs','        public static string Reference(Message m)', '        public static string Reference(Message m)')
inject('IdentityLedger.cs','Ensure(List<Message> rows)','Roleplay.Validate(rows);')
change('IdentityLedger.cs','if(p.Scope!=m.Scope || p.RoleplaySessionId!=m.RoleplaySessionId || ScopeSignature(p)!=ScopeSignature(m))','if(p.Scope!=m.Scope || p.RoleplaySessionId!=m.RoleplaySessionId || p.ScopeOriginalText!=m.ScopeOriginalText || Roleplay.Json(p.RoleplayEvent)!=Roleplay.Json(m.RoleplayEvent) || ScopeSignature(p)!=ScopeSignature(m))')
change('CompanionSession.cs','Card=PersonaCard.Load(store.CardPath);Recall.Prune(Messages);version++;','Card=PersonaCard.Load(store.CardPath);var role=ReadRoleplay();if(role!=null&&role.Status=="active")ChangeRoleplay("pause",null,role.Token,"restart:"+role.Token);Recall.Prune(Messages);version++;')
change('CompanionSession.cs','if(!Messages.Any(m=>m.MessageId==sourceId))','if(!Messages.Any(m=>m.MessageId==sourceId && ScopePolicy.IsCompanion(m)))')
change('CompanionSession.cs','if(disposed)return new SessionDecision{Kind="Silence",Reason="会话已关闭",When=now};','if(disposed)return new SessionDecision{Kind="Silence",Reason="会话已关闭",When=now};\n                var role=ReadRoleplay();if(role!=null&&role.Status!="ended"){var wait=new SessionDecision{Kind="Wait",Reason="临时角色尚未退出，现实主动活动暂缓",When=now,NextEvaluation=now.AddMinutes(1)};Remember(wait);return wait;}')
change('Build.cmd','CompanionProfile.cs LearningPolicy.cs','CompanionProfile.cs LearningPolicy.cs ScopePolicy.cs RoleplaySession.cs RoleplayChat.cs')
print('Installed scope readers, learning guards and storage/session boundary')
