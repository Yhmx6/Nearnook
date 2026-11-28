using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WhaleChat;

public static class DecisionLoopCases
{
    sealed class Offline : ILocalVectors {
        public int Calls;
        public bool Installed {get{return false;}}
        public Task<float[][]> Encode(string[] text,CancellationToken token){Calls++;throw new Exception("Unexpected model call");}
        public void Dispose(){}
    }
    sealed class Case : IDisposable {
        public ChatStore Store;public CompanionSession Session;public Offline Vectors=new Offline();
        public Case(string root,params Message[] rows) {
            string dir=Path.Combine(root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
            Store=new ChatStore(Path.Combine(dir,"conversation.json"));Store.Save(rows.ToList());
            // This suite isolates appointments, wishes and registered work from autonomous reading.
            var card=CompanionProfiles.Read(Store.CardPath);card.Interests="不想读书";
            CompanionProfiles.SaveUser(Store.CardPath,card,card.ProfileRevisionId,"decision-fixture");
            Session=new CompanionSession(Store,Vectors);Session.Reload();
        }
        public void Reopen(){Session.Dispose();Session=new CompanionSession(Store,Vectors);Session.Reload();}
        public void Dispose(){Session.Dispose();}
    }
    static List<string> output;
    static DateTime now;
    static void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);output.Add("PASS: "+name);}
    static Message Source(){return new Message(true,"一起整理已分享的照片"){When=now.AddMinutes(-5)};}
    static Message Due(){return new Message(true,"请来问画稿进度"){When=now.AddMinutes(-5),FollowUpTopic="画稿进度",FollowUpDue=now.AddMinutes(-1),FollowUpState="pending"};}
    static Message Wish(){return new Message(true,"我们一起聊聊摄影吧"){When=now.AddDays(-2),Branch="摄影",WishTopic="摄影",WishQuote="想选一张有层次的照片",WishState="open"};}
    static AttentionSnapshot Ready(){return new AttentionSnapshot();}
    static SessionDecision Tick(Case c){return c.Session.Tick(now,Ready());}
    static int Public(Case c){return c.Session.Snapshot().Count(m=>m.Proactive);}
    public static string[] Run(string root) {
        output=new List<string>();now=DateTime.UtcNow;
        var blocked=new Dictionary<string,AttentionSnapshot>{
            {"draft",new AttentionSnapshot{HasDraft=true}}, {"IME",new AttentionSnapshot{Composing=true}},
            {"photos",new AttentionSnapshot{HasPhotos=true}},{"request",new AttentionSnapshot{RequestActive=true}},
            {"connection",new AttentionSnapshot{ConnectionActive=true}},{"save",new AttentionSnapshot{SavePending=true}},
            {"settings",new AttentionSnapshot{ChatVisible=false}},{"search",new AttentionSnapshot{Searching=true}},
            {"loading",new AttentionSnapshot{Loaded=false}},{"unreadable",new AttentionSnapshot{Readable=false}},
            {"closed",new AttentionSnapshot{Closed=true}}
        };
        foreach(var pair in blocked)using(var c=new Case(root,Due())) {
            Check(c.Session.Tick(now,pair.Value).Kind=="Wait" && Public(c)==0,pair.Key+" defers due appointment");
            Check(Tick(c).Kind=="FollowUp" && Public(c)==1,pair.Key+" release delivers exactly once");
        }
        using(var c=new Case(root,Due(),Source())) {
            var source=c.Session.Snapshot().Last();c.Session.OfferActivity("a",source.MessageId,"整理照片","雾景",null,false);
            var decision=Tick(c);
            Check(decision.Kind=="FollowUp" && decision.Candidates.Count==2,"appointment outranks registered activity");
            Check(decision.Changed && decision.ActionId!=null && Public(c)==1,"publish and durable receipt commit together");
            Check(!Tick(c).Changed && Public(c)==1,"repeated tick does not republish");
            c.Reopen();c.Session.Tick(now.AddSeconds(3),Ready());
            Check(Public(c)==1,"restart preserves appointment receipt");
            Check(c.Session.Snapshot().Count(m=>m.DecisionKind=="FollowUp")==1,"one durable appointment receipt");
        }
        using(var c=new Case(root,Due())) {
            Parallel.For(0,20,i=>c.Session.Tick(now,Ready()));
            Check(Public(c)==1 && c.Session.Snapshot().Count(m=>m.DecisionId!=null)==1,"twenty concurrent ticks commit one action in one session");
        }
        var expired=Due();expired.FollowUpDue=now.AddDays(-2);
        using(var c=new Case(root,expired)) {
            Check(Tick(c).Kind=="Expire" && Public(c)==0 && c.Session.Snapshot()[0].FollowUpState=="expired","overdue by a day expires without offline catchup story");
            c.Reopen();Check(Tick(c).Kind!="Expire","expiry is durable and not repeated after restart");
        }
        using(var c=new Case(root,Due(),new Message(true,""){QuietMode=true,ConsoleEvent=true})) {
            Check(Tick(c).Kind=="Wait" && Public(c)==0,"quiet mode defers a valid appointment");
            var rows=c.Store.Load();rows.Add(new Message(true,""){QuietMode=false,ConsoleEvent=true});c.Store.Save(rows);c.Session.Reload();
            Check(Tick(c).Kind=="FollowUp" && Public(c)==1,"leaving quiet mode delivers one pending appointment");
            Check(!Tick(c).Changed,"quiet release does not flush duplicates");
        }
        using(var c=new Case(root,Wish(),new Message(false,"我也想看看"){When=now.AddDays(-2)},Due())) {
            c.Session.Touch(now.AddMinutes(-4));Tick(c);
            Check(c.Session.Tick(now.AddSeconds(3),Ready()).Kind=="Wait" && Public(c)==1,"appointment is followed by a sharing cooldown");
            c.Reopen();c.Session.Touch(now.AddMinutes(-4));
            Check(c.Session.Tick(now.AddSeconds(4),Ready()).Kind=="Wait" && Public(c)==1,"sharing cooldown survives reopen");
            Check(c.Session.Tick(now.AddMinutes(4),Ready()).Kind=="Share" && Public(c)==2,"eligible wish shares after cooldown");
            c.Reopen();c.Session.Touch(now.AddMinutes(-4));c.Session.Tick(now.AddMinutes(10),Ready());
            Check(Public(c)==2,"wish share does not repeat on reopen");
        }
        using(var c=new Case(root,Wish(),new Message(false,"我想看看"){When=now.AddDays(-2)})) {
            Check(Tick(c).Kind=="Wait" && Public(c)==0,"recent interaction suppresses idle sharing");
            c.Session.Touch(now.AddMinutes(-4));
            Check(c.Session.Tick(now,new AttentionSnapshot{Foreground=false}).Kind=="Wait" && Public(c)==0,"background suppresses idle sharing");
            Check(Tick(c).Kind=="Share" && Public(c)==1,"foreground and sufficient idle time permit a grounded share");
        }
        using(var c=new Case(root,Due())) {
            var file=Directory.GetFiles(c.Store.DataDirectory,"conversation.json")[0];
            using(var locked=File.Open(file,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                var failed=Tick(c);Check(failed.Kind=="Wait" && failed.Error!=null && !failed.Changed,"save failure returns an unpublished decision");
                Check(Public(c)==0 && c.Store.Load()[0].FollowUpState=="pending","save failure keeps both runtime and disk pending");
                Check(c.Session.Tick(now.AddSeconds(2),Ready()).Kind=="Wait" && Public(c)==0,"retry cooldown suppresses repeated attempts");
            }
            var retried=c.Session.Tick(now.AddSeconds(31),Ready());
            Check(retried.Kind=="FollowUp" && Public(c)==1,"retry after releasing file commits exactly once");
        }
        using(var c=new Case(root,Source())) {
            var source=c.Session.Snapshot()[0];c.Session.OfferActivity("work",source.MessageId,"整理一张照片","雾景",null,false);
            int count=c.Session.Snapshot().Count;c.Session.OfferActivity("work",source.MessageId,"整理一张照片","雾景",null,false);
            Check(c.Session.Snapshot().Count==count,"same registered activity is idempotent");
            bool conflict=false;try{c.Session.OfferActivity("work",source.MessageId,"不同任务","雾景",null,false);}catch(InvalidOperationException){conflict=true;}
            Check(conflict,"reused activity id with different arguments is rejected");
            bool missing=false;try{c.Session.OfferActivity("bad","missing","任务","雾景",null,false);}catch(InvalidOperationException){missing=true;}
            Check(missing,"activity without real source is rejected");
            var selected=Tick(c);Check(selected.Kind=="ContinueWork" && selected.Outcome=="selected" && Public(c)==0,"selection is not a fabricated completion or public message");
            c.Session.OfferActivity("second",source.MessageId,"第二件","",null,false);
            Check(c.Session.Tick(now.AddSeconds(3),Ready()).Kind=="Wait" && c.Session.Snapshot().Count(m=>m.ActivityState=="running")==1,"one running activity waits for receipt before selecting another");
            Check(c.Session.CompleteActivity(selected.ActionId,"succeeded"),"matching success receipt completes activity");
            Check(c.Session.Snapshot().Single(m=>m.ActivityId=="work").ActivityState=="done","success is durable activity state");
            count=c.Session.Snapshot().Count;Check(c.Session.CompleteActivity(selected.ActionId,"succeeded") && c.Session.Snapshot().Count==count,"duplicate success receipt has no extra effect");
            Check(!c.Session.CompleteActivity(selected.ActionId,"failed"),"conflicting late receipt cannot overwrite success");
        }
        using(var c=new Case(root,Source())) {
            var id=c.Session.Snapshot()[0].MessageId;c.Session.OfferActivity("a",id,"较晚","",now.AddHours(10),false);c.Session.OfferActivity("b",id,"较近","",now.AddHours(1),false);
            Check(Tick(c).SourceId==c.Session.Snapshot().Single(m=>m.ActivityId=="b").MessageId,"nearer valid deadline wins activity selection");
        }
        foreach(string state in new[]{"paused","cancelled","removed","blocked","expired"})using(var c=new Case(root,Source())) {
            var rows=c.Store.Load();var source=rows[0];
            if(state=="removed")source.MemoryTier="removed";else if(state=="blocked")source.ContextBlocked=true;else if(state!="expired")source.WishState=state;
            c.Store.Save(rows);c.Session.Reload();c.Session.OfferActivity("a",source.MessageId,"不可执行","",state=="expired"?(DateTime?)now.AddMinutes(-1):null,false);
            Check(Tick(c).Kind!="ContinueWork",state+" source or deadline excludes activity");
        }
        var ownRows=new List<Message>();var card=new PersonaCard{Self="喜欢细节、层次和留白",Interests="观察日常"};
        var ownUser=new Message(true,"阅读：A《窗边随笔》：生活细节与留白；B《夜路》：快速冲突。你会选哪本？我喜欢B。"){When=now.AddDays(-1)};
        var ownReply=new Message(false,"我更想选窗边随笔"){When=ownUser.When};
        var ownChoice=OwnTaste.Choose(ownUser.Text,ownRows,card);OwnTaste.Record(ownUser,ownReply,ownChoice,ownRows);ownRows.Add(ownUser);ownRows.Add(ownReply);
        using(var c=new Case(root,ownRows.ToArray())) {
            c.Session.OfferActivity("own",ownUser.MessageId,"自己的选择","窗边随笔",null,false);
            c.Session.OfferActivity("user",ownUser.MessageId,"用户的选择","夜路",null,false);
            var picked=Tick(c);
            Check(picked.SourceId==c.Session.Snapshot().Single(m=>m.ActivityId=="own").MessageId,"own evidence affects activity choice independently of opposing user preference");
            Check(picked.Candidates.Count==2 && picked.Reason.Contains("窗边随笔"),"decision records alternatives and actual preference basis");
        }
        using(var c=new Case(root,Source(),new Message(true,""){QuietMode=true,ConsoleEvent=true})) {
            var id=c.Session.Snapshot()[0].MessageId;c.Session.OfferActivity("a",id,"需开口的活动","",null,false);
            Check(Tick(c).Kind=="Wait","quiet mode excludes speaking activity");
            c.Session.OfferActivity("b",id,"允许安静整理","",null,true);
            Check(Tick(c).Kind=="ContinueWork" && Public(c)==0,"explicit private activity can proceed quietly");
        }
        foreach(string interrupt in new[]{"touch","draft","IME","turn","cancel"})using(var c=new Case(root,Source())) {
            c.Session.OfferActivity("a",c.Session.Snapshot()[0].MessageId,"可续做","",null,false);string run=Tick(c).ActionId;
            if(interrupt=="touch")c.Session.Touch(now);
            else if(interrupt=="draft")c.Session.Tick(now,new AttentionSnapshot{HasDraft=true});
            else if(interrupt=="IME")c.Session.Tick(now,new AttentionSnapshot{Composing=true});
            else if(interrupt=="turn")using(c.Session.BeginTurn())Check(Tick(c).Kind=="Wait","current input outranks autonomous action");
            else c.Session.Interrupt("取消",now);
            Check(c.Session.Snapshot().Single(m=>m.ActivityId=="a").ActivityState=="paused",interrupt+" pauses running activity");
            Check(!c.Session.CompleteActivity(run,"succeeded"),interrupt+" rejects late success");
            Check(c.Session.ResumeActivity("a"),interrupt+" can explicitly resume unfinished activity");
            var resumed=Tick(c);Check(resumed.Kind=="ContinueWork" && resumed.ActionId!=run,interrupt+" resume receives a new attempt id");
            Check(!c.Session.CompleteActivity(run,"succeeded") && c.Session.CompleteActivity(resumed.ActionId,"failed"),interrupt+" old attempt cannot overwrite current failed outcome");
            c.Reopen();Check(c.Session.Snapshot().Single(m=>m.ActivityId=="a").ActivityState=="failed",interrupt+" failure survives restart without claiming success");
        }
        using(var c=new Case(root,Source())) {
            c.Session.OfferActivity("a",c.Session.Snapshot()[0].MessageId,"版本绑定","",null,false);string run=Tick(c).ActionId;
            var rows=c.Store.Load();rows[0].WishState="paused";c.Store.Save(rows);c.Session.Reload();
            Check(!c.Session.CompleteActivity(run,"succeeded"),"changed source invalidates late activity receipt");
        }
        using(var c=new Case(root,Source())) {
            c.Session.OfferActivity("a",c.Session.Snapshot()[0].MessageId,"取消失败","",null,false);string run=Tick(c).ActionId;
            using(var locked=File.Open(Path.Combine(c.Store.DataDirectory,"conversation.json"),FileMode.Open,FileAccess.Read,FileShare.Read)) {
                c.Session.Interrupt("取消",now);
                Check(c.Session.LastDecision.Error!=null && !c.Session.CompleteActivity(run,"succeeded"),"failed cancellation save still rejects late result in current process");
            }
            c.Session.Interrupt("重试取消",now);c.Reopen();
            Check(!c.Session.CompleteActivity(run,"succeeded"),"persisted cancellation rejects late result after restart");
        }
        using(var c=new Case(root,Source())) {
            c.Session.Touch(now.AddMinutes(-4));var decision=Tick(c);
            string path=Path.Combine(c.Store.DataDirectory,"conversation.json");var content=File.ReadAllText(path);var write=File.GetLastWriteTimeUtc(path);
            for(int i=0;i<20;i++)c.Session.Tick(now.AddSeconds(i),Ready());
            Check(File.ReadAllText(path)==content && File.GetLastWriteTimeUtc(path)==write,"no new event causes no repeated disk writes");
            Check(c.Vectors.Calls==0,"idle and selection never invoke a model");
            Check(c.Session.Trace().Length==1,"unchanged tick does not flood decision trace");
            var snapshot=c.Session.Snapshot();snapshot[0].Text="外部篡改";Check(c.Session.Snapshot()[0].Text!="外部篡改","message snapshot is isolated from caller mutation");
            decision.Reason="外部篡改";c.Session.LastDecision.Reason="外部篡改";c.Session.Trace()[0].Reason="外部篡改";
            Check(c.Session.LastDecision.Reason!="外部篡改" && c.Session.Trace()[0].Reason!="外部篡改","returned decisions and trace are isolated copies");
            for(int i=0;i<80;i++)c.Session.Interrupt("事件"+i,now.AddSeconds(i));Check(c.Session.Trace().Length==64,"decision trace is bounded");
        }
        using(var c=new Case(root,Due())) {
            int notifications=0;var signaled=new ManualResetEvent(false);
            c.Session.StartClock(new SynchronizationContext(),()=>Ready(),d=>{Interlocked.Increment(ref notifications);signaled.Set();});
            Check(signaled.WaitOne(6000) && Public(c)==1,"session clock runs without a WPF window");
            c.Session.Dispose();int before=notifications;Thread.Sleep(2200);
            Check(notifications==before && c.Session.Tick(now,Ready()).Reason.Contains("关闭"),"disposed clock stops notifications and actions");
            bool rejected=false;try{c.Session.OfferActivity("a","none","关闭后","",null,false);}catch(ObjectDisposedException){rejected=true;}
            Check(rejected && !c.Session.ResumeActivity("a"),"disposed session rejects new activities");signaled.Dispose();
        }
        return output.ToArray();
    }
}
