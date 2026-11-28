using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Threading;

namespace WhaleChat
{
    public sealed partial class CompanionSession : IDisposable
    {
        static readonly Dictionary<string,int> attachedStores=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        bool attached;
        readonly ChatStore store;
        readonly object gate=new object();
        readonly List<SessionDecision> trace=new List<SessionDecision>();
        readonly HashSet<string> interruptedRuns=new HashSet<string>();
        sealed class PendingFailure {internal string Id, WorkId;internal DateTime When;}
        readonly List<PendingFailure> pendingFailures=new List<PendingFailure>();
        Timer clock;
        int posted;
        bool disposed, responding;
        CancellationTokenSource activeRequest;
        DateTime lastInteraction=DateTime.UtcNow, nextShare, retryAfter;
        string lastSignature;
        long version, evaluatedVersion=-1;
        internal List<Message> Messages {get;private set;}
        internal PersonaCard Card {get;private set;}
        internal SemanticRecall Recall {get;private set;}
        internal DateTime OrganizedDay {get;private set;}
        SessionDecision lastDecision;
        public SessionDecision LastDecision {get {lock(gate)return lastDecision.Copy();}}
        public bool IsResponding {get {lock(gate)return responding;}}
        public CompanionSession(ChatStore store) : this(store,new LocalQwen()) {}
        public CompanionSession(ChatStore store,ILocalVectors vectors)
        {
            this.store=store;Messages=new List<Message>();Card=new PersonaCard();Recall=new SemanticRecall(store.DataDirectory,vectors);
            lastDecision=new SessionDecision{Kind="Silence",Reason="等待客户端事件",When=DateTime.UtcNow};
        }
        internal List<Message> BeginChange(){lock(gate)return new List<Message>(Messages);}
        public List<Message> Snapshot() {
            lock(gate)using(var stream=new MemoryStream()) {
                var serializer=new DataContractJsonSerializer(typeof(List<Message>));serializer.WriteObject(stream,Messages);stream.Position=0;
                var snapshot=(List<Message>)serializer.ReadObject(stream);
                for(int i=0;i<snapshot.Count;i++){
                    snapshot[i].ReadGeneration=Messages[i].ReadGeneration;
                    snapshot[i].ReadPath=Messages[i].ReadPath;
                }
                return snapshot;
            }
        }
        public SessionDecision[] Trace(){lock(gate)return trace.Select(d=>d.Repeated()).ToArray();}
        internal CharacterState ReadState(DateTime now){lock(gate)return CharacterState.Build(Messages,now);}
        internal IEnumerable<Message> ReadArchive(){lock(gate)return MemoryCycle.Facts(Messages).ToArray();}
        internal void ExportRecent(string path){lock(gate)store.ExportRecent(path,Messages);}
        public void Reload(){lock(gate){lock(attachedStores){
            if(disposed)throw new ObjectDisposedException("CompanionSession");
            Messages=store.Load();Card=PersonaCard.Load(store.CardPath);
            if(!attached){
                int clients;attachedStores.TryGetValue(store.StorePath,out clients);
                if(clients==0){
                    var role=ReadRoleplay();
                    if(role!=null && role.Status=="active")ChangeRoleplay("pause",null,role.Token,"restart:"+role.Token);
                }
                attachedStores[store.StorePath]=clients+1;attached=true;
            }
            }Recall.Prune(Messages);version++;
            var last=Messages.LastOrDefault(m=>m.Proactive);nextShare=last==null?default(DateTime):last.When.AddMinutes(3);}}
        internal bool RefreshConversation()
        {
            lock(gate){
                var disk=store.Load();
                if(disk.Count==Messages.Count && (disk.Count==0 || disk[0].ReadGeneration==Messages[0].ReadGeneration))return false;
                Messages=disk;Recall.Prune(Messages);version++;
                var last=Messages.LastOrDefault(m=>m.Proactive);
                nextShare=last==null?default(DateTime):last.When.AddMinutes(3);
                return true;
            }
        }
        internal void Commit(List<Message> messages){CommitAt(messages,DateTime.UtcNow);}
        internal void CommitAt(List<Message> messages,DateTime utc){lock(gate){store.SaveAt(messages,utc);Messages=messages;Recall.Prune(Messages);version++;}}
        internal void CommitExchange(List<Message> messages,string userId)
        {
            lock(gate){store.SaveExchange(messages,userId);Messages=messages;Recall.Prune(Messages);version++;}
        }
        internal void SaveCard(PersonaCard card){lock(gate){var saved=CompanionProfiles.SaveUser(store.CardPath,card,card.ProfileRevisionId,Guid.NewGuid().ToString("N"));Card=saved;version++;}}
        public PersonaCard ReadProfile(){lock(gate)return CompanionProfiles.Copy(Card);}
        internal void ReloadProfile(){lock(gate){var current=CompanionProfiles.Read(store.CardPath);Card=current;version++;}}
        internal void Organize(DateTime now){lock(gate){var next=BeginChange();if(MemoryCycle.Advance(next,now))Commit(next);OrganizedDay=now.ToLocalTime().Date;}}
        public void Touch(DateTime now){lock(gate){lastInteraction=now;lastSignature=null;
            try{PauseActivities("用户开始交互",now);}catch(Exception e){Remember(new SessionDecision{Kind="Wait",Reason="活动已请求让开，但状态尚未保存",Error=e.GetBaseException().Message,When=now});}}}
        void Remember(SessionDecision decision)
        {
            lastDecision=decision.Copy();
            if(trace.Count==0 || trace.Last().Kind!=decision.Kind || trace.Last().Reason!=decision.Reason || trace.Last().ActionId!=decision.ActionId) {
                trace.Add(decision.Copy());if(trace.Count>64)trace.RemoveAt(0);
            }
        }
        sealed class Turn : IDisposable
        {
            CompanionSession owner;
            internal Turn(CompanionSession owner){this.owner=owner;}
            public void Dispose(){var current=Interlocked.Exchange(ref owner,null);if(current!=null)lock(current.gate){current.responding=false;current.lastSignature=null;}}
        }
        public IDisposable BeginTurn()
        {
            lock(gate){if(disposed || responding)throw new InvalidOperationException("会话当前不可接受新发言。");
                SettleProfileChanges();
                PauseActivities("用户开始发言",DateTime.UtcNow);responding=true;
                Remember(new SessionDecision{Kind="Respond",Reason="优先回应用户当前输入",When=DateTime.UtcNow});return new Turn(this);}
        }
        internal CancellationTokenSource BeginRequest(){lock(gate){if(activeRequest!=null)throw new InvalidOperationException("已有在途请求。");activeRequest=new CancellationTokenSource();return activeRequest;}}
        internal void EndRequest(CancellationTokenSource owner){lock(gate){if(activeRequest==owner)activeRequest=null;owner.Dispose();}}
        public void Interrupt(string reason,DateTime now)
        {
            lock(gate){if(activeRequest!=null)activeRequest.Cancel();
                var decision=new SessionDecision{Kind="Cancel",Reason=reason,When=now,NextEvaluation=now.AddSeconds(2)};
                try{PauseActivities(reason,now);}catch(Exception e){decision.Error=e.GetBaseException().Message;decision.Reason+="；状态保存失败，旧结果仍不接受";}
                Remember(decision);lastSignature=null;}
        }
        void PauseActivities(string reason,DateTime now)
        {
            var next=BeginChange();bool changed=false;
            for(int i=0;i<next.Count;i++)if(next[i].ActivityState=="running") {
                interruptedRuns.Add(next[i].ActivityRunId);
                var copy=next[i].Copy();copy.ActivityState="paused";next[i]=copy;changed=true;
                var receipt=next.FirstOrDefault(m=>m.DecisionId==copy.ActivityRunId);
                if(receipt!=null){var updated=receipt.Copy();updated.DecisionOutcome="interrupted";updated.DecisionReason+="；"+reason;next[next.IndexOf(receipt)]=updated;}
                Agency.Record(next,copy,"interrupted","活动让开："+reason+"；未完成目标仍保留。",now,"experience:"+copy.ActivityRunId+":interrupted");
            }
            if(changed)Commit(next);
        }
        // A host registers only a real pending local activity. No activity is invented from a wish.
        public void OfferActivity(string id,string sourceId,string description,string subject,DateTime? due,bool quietAllowed)
        {
            lock(gate){if(disposed)throw new ObjectDisposedException("CompanionSession");if(string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(description) || description.Length>240)throw new ArgumentException("活动标识和说明无效。");
                var existing=Messages.FirstOrDefault(m=>m.ActivityId==id);
                if(existing!=null){if(existing.ActivitySourceId!=sourceId || existing.ActivityDescription!=description || existing.ActivitySubject!=subject || existing.ActivityDue!=due || existing.ActivityQuietAllowed!=quietAllowed)throw new InvalidOperationException("活动 ID 已用于不同内容。");return;}
                if(!Messages.Any(m=>m.MessageId==sourceId && ScopePolicy.IsCompanion(m)))throw new InvalidOperationException("活动缺少真实来源。");
                var next=BeginChange();var work=new Message(true,""){ConsoleEvent=true,Owner="character",ActivityId=id,ActivitySourceId=sourceId,
                    ActivityDescription=description,ActivitySubject=subject,ActivityState="ready",ActivityDue=due,ActivityQuietAllowed=quietAllowed};
                work.Goal=Agency.Create(work,next,Card,DateTime.UtcNow);next.Add(work);Commit(next);}
        }
        public bool ResumeActivity(string id)
        {
            lock(gate){if(disposed)return false;var item=Messages.FirstOrDefault(m=>m.ActivityId==id && m.ActivityState=="paused");if(item==null)return false;
                var next=BeginChange();var copy=item.Copy();copy.ActivityState="ready";next[next.IndexOf(item)]=copy;Commit(next);return true;}
        }
        public bool CompleteActivity(string actionId,string outcome)
        {
            if(outcome!="succeeded" && outcome!="failed" && outcome!="cancelled")throw new ArgumentException("回执状态无效。");
            lock(gate){if(disposed || interruptedRuns.Contains(actionId))return false;var receipt=Messages.FirstOrDefault(m=>m.DecisionId==actionId);if(receipt==null)return false;
                if(receipt.DecisionOutcome==outcome)return true;
                var item=Messages.FirstOrDefault(m=>m.ActivityRunId==actionId && m.ActivityState=="running");if(item==null || receipt.DecisionOutcome!="selected")return false;
                if(item.Journal!=null || item.Practice!=null)return false; // A successful page requires its local writer.
                var source=Messages.FirstOrDefault(m=>m.MessageId==item.ActivitySourceId);
                if(source==null || source.Revision!=item.ActivitySourceRevision || source.ContextBlocked || source.WishState=="paused" || source.WishState=="cancelled" || source.MemoryTier=="removed" || (item.ActivityDue.HasValue && item.ActivityDue.Value<DateTime.UtcNow))return false;
                var next=BeginChange();var copy=item.Copy();copy.ActivityState=outcome=="succeeded"?"done":outcome=="cancelled"?"paused":"failed";next[next.IndexOf(item)]=copy;
                var ack=receipt.Copy();ack.DecisionOutcome=outcome;next[next.IndexOf(receipt)]=ack;
                Agency.Record(next,copy,outcome=="cancelled"?"interrupted":outcome,"执行器回执："+(outcome=="succeeded"?"完成已登记事项":outcome=="failed"?"尚未完成事项":"已取消本次执行"),DateTime.UtcNow,"experience:"+actionId+":"+outcome);
                Commit(next);
                Remember(new SessionDecision{Kind="ContinueWork",Reason="已收到活动执行回执："+(outcome=="succeeded"?"成功":outcome=="failed"?"失败":"取消"),Outcome=outcome,ActionId=actionId,SourceId=item.MessageId,When=DateTime.UtcNow});return true;}
        }
        public SessionDecision Tick(DateTime now,AttentionSnapshot attention)
        {
            if(attention==null)throw new ArgumentNullException("attention");
            lock(gate) {
                if(disposed)return new SessionDecision{Kind="Silence",Reason="会话已关闭",When=now};
                string signature=attention.Signature;
                if(evaluatedVersion==version && signature==lastSignature && now<LastDecision.NextEvaluation)return LastDecision.Repeated();
                var decision=new SessionDecision{When=now};
                bool refreshed=false;
                try {
                    if(!responding && attention.Blocker==null && now>=retryAfter)refreshed=RefreshConversation();
                    var role=ReadRoleplay();
                    if(role!=null && role.Status!="ended"){
                        var wait=new SessionDecision{Kind="Wait",Reason="临时角色尚未退出，现实主动活动暂缓",When=now,NextEvaluation=now.AddMinutes(1),Changed=refreshed};
                        evaluatedVersion=version;lastSignature=signature;Remember(wait);return wait;
                    }
                    decision=DecisionLoop.Choose(Messages,now,attention,lastInteraction,nextShare,retryAfter,responding);
                    if(Messages.Any(m=>m.Growth!=null)){
                        var current=CompanionProfiles.Read(store.CardPath);
                        if(Card.ProfileRevisionId!=current.ProfileRevisionId){Card=current;version++;}
                        long beforeReconcile=version;
                        SettleProfileChanges();
                        if(version!=beforeReconcile){
                            decision=DecisionLoop.Choose(Messages,now,attention,lastInteraction,nextShare,retryAfter,responding);
                            decision.Changed=true;
                        }
                        if(Messages.Any(m=>m.Practice!=null && m.ActivityState!="withdrawn")){
                            var active=new HashSet<string>(GrowthEngine.Active(Messages,Card).Select(r=>r.Series));
                            if(Messages.Any(m=>m.Practice!=null && m.ActivityState!="withdrawn" && !active.Contains(m.Practice.Series))){
                                Commit(BeginChange());
                                decision=DecisionLoop.Choose(Messages,now,attention,lastInteraction,nextShare,retryAfter,responding);
                                decision.Changed=true;
                            }
                        }
                    }
                    if(attention.Composing || attention.HasDraft || attention.HasPhotos)PauseActivities("用户正在准备输入",now);
                    if(!responding && attention.Blocker==null && now>=retryAfter && OrganizedDay!=now.ToLocalTime().Date) {
                        long before=version;Organize(now);
                        decision=DecisionLoop.Choose(Messages,now,attention,lastInteraction,nextShare,retryAfter,responding);
                        decision.Changed=version!=before;
                    }
                    if(!responding && attention.Blocker==null && now>=retryAfter && pendingFailures.Count>0) {
                        var next=BeginChange();
                        foreach(var failure in pendingFailures) {
                            var item=next.FirstOrDefault(m=>m.MessageId==failure.WorkId);if(item==null || !Agency.ValidGoal(next,item))continue;
                            var copy=item.Copy();next[next.IndexOf(item)]=copy;
                            Agency.Record(next,copy,"failed",copy.Practice==null?"保存没有成功，尚未完成照片页；原草稿仍在。":"未能写入练习页，等待重试。",failure.When,failure.Id);
                        }
                        Commit(next);pendingFailures.Clear();
                        decision=DecisionLoop.Choose(Messages,now,attention,lastInteraction,nextShare,retryAfter,responding);
                    }
                    if(!responding && attention.Blocker==null && now>=retryAfter && decision.Kind!="FollowUp" && decision.Kind!="Expire" && decision.Kind!="ContinueWork") {
                        var life=AdvanceLife(now,attention);
                        if(life==null && (decision.Kind=="Wait" || decision.Kind=="Silence"))life=AdvanceReading(now,attention);
                        if(life!=null)decision=life;
                    }
                    if(decision.Kind=="FollowUp" || decision.Kind=="Expire" || decision.Kind=="Share" || decision.Kind=="ContinueWork") {
                        var next=BeginChange();var source=next.First(m=>m.MessageId==decision.SourceId);
                        string scope=decision.Kind=="Share"?now.ToLocalTime().ToString("yyyy-MM-dd"):decision.Kind=="ContinueWork"?(source.ActivityAttempt+1).ToString():"once";
                        decision.ActionId=decision.Kind+":"+source.MessageId+":"+scope;
                        if(next.Any(m=>m.DecisionId==decision.ActionId)) {decision.Kind="Silence";decision.Reason="这次行动已有回执，不重复执行";}
                        else {
                            int before=next.Count;
                            if(decision.Kind=="FollowUp" || decision.Kind=="Expire")FollowUps.Settle(next,source,now);
                            else if(decision.Kind=="Share") {if(!CompanionWishes.Share(next,now))throw new InvalidOperationException("心愿候选已失效。");}
                            else {var copy=source.Copy();copy.ActivityState="running";copy.ActivityRunId=decision.ActionId;copy.ActivityAttempt++;copy.ActivitySourceRevision=next.First(m=>m.MessageId==source.ActivitySourceId).Revision;Agency.Select(next,copy,Card,now);next[next.IndexOf(source)]=copy;}
                            var receipt=next.Count>before?next.Last():new Message(true,""){When=now,ConsoleEvent=true};
                            receipt.DecisionId=decision.ActionId;receipt.DecisionKind=decision.Kind;receipt.DecisionReason=decision.Reason;receipt.DecisionSourceId=source.MessageId;
                            receipt.DecisionOutcome=decision.Kind=="ContinueWork"?"selected":"committed";
                            if(next.Count==before)next.Add(receipt);
                            Commit(next);if(decision.Kind=="Share" || decision.Kind=="FollowUp")nextShare=now.AddMinutes(3);decision.Changed=true;decision.Outcome=receipt.DecisionOutcome;retryAfter=default(DateTime);
                        }
                    }
                }catch(Exception e){
                    if(e is InvalidOperationException && Messages.Any(m=>m.Growth!=null)){
                        // Another session may have committed the same practice while this tick was pending.
                        Messages=store.Load();Card=CompanionProfiles.Read(store.CardPath);version++;
                    }
                    retryAfter=now.AddSeconds(30);decision.Kind="Wait";decision.Reason="保存失败，未发布行动，稍后重试";decision.Error=e.GetBaseException().Message;decision.NextEvaluation=retryAfter;decision.Changed=false;
                }
                decision.Changed|=refreshed;
                lastSignature=signature;evaluatedVersion=version;Remember(decision);return decision.Copy();
            }
        }
        public void StartClock(SynchronizationContext context,Func<AttentionSnapshot> attention,Action<SessionDecision> notify)
        {
            if(context==null || attention==null || notify==null)throw new ArgumentNullException();
            lock(gate){if(clock!=null || disposed)return;
                clock=new Timer(delegate {
                    if(Interlocked.Exchange(ref posted,1)!=0)return;
                    try{context.Post(delegate {
                        try {lock(gate){if(!disposed)notify(Tick(DateTime.UtcNow,attention()));}}
                        finally{Interlocked.Exchange(ref posted,0);}
                    },null);}catch(InvalidOperationException){Interlocked.Exchange(ref posted,0);}
                },null,TimeSpan.FromSeconds(2),TimeSpan.FromSeconds(2));}
        }
        public void Dispose(){lock(gate){if(disposed)return;disposed=true;
            lock(attachedStores){if(attached){int clients=attachedStores[store.StorePath]-1;
                if(clients==0)attachedStores.Remove(store.StorePath);else attachedStores[store.StorePath]=clients;attached=false;}}
            StopBookSearch();if(clock!=null)clock.Dispose();if(activeRequest!=null)activeRequest.Cancel();Recall.Dispose();}}
    }
}
