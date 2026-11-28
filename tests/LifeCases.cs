using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WhaleChat;
public static class LifeCases
{
    sealed class Offline:ILocalVectors{public bool Installed{get{return false;}}public Task<float[][]> Encode(string[] s,CancellationToken t){throw new Exception("network forbidden");}public void Dispose(){}}
    sealed class Case:IDisposable {
        public ChatStore Store;public CompanionSession S;public string File;
        public Case(string root,params Message[] rows){var dir=Path.Combine(root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);File=Path.Combine(dir,"conversation.json");Store=new ChatStore(File);Store.Save(rows.ToList());Open();}
        public void Open(){if(S!=null)S.Dispose();S=new CompanionSession(Store,new Offline());S.Reload();S.Touch(now.AddMinutes(-4));}
        public void Dispose(){S.Dispose();}
        public SessionDecision Tick(int seconds){return S.Tick(now.AddSeconds(seconds),new AttentionSnapshot());}
    }
    static List<string> log;static DateTime now;static string[] images;
    static void Check(bool value,string message){if(!value)throw new Exception("FAIL: "+message);log.Add("PASS: "+message);}
    static Message Photo(string text="这两张照片给你看看") {return new Message(true,text){PhotoPreviews=images,When=now.AddMinutes(-10)};}
    static void Choices(List<Message> rows,string name,bool positive,DateTime when) {
        var user=new Message(true,"阅读：A《"+name+"》："+(positive?"细节与层次":"快速冲突")+"；B《对照"+name+"》："+(positive?"快速冲突":"细节与层次")+"。你会选哪本？"){When=when};
        // Independent observed choices, including decisions contrary to the old tendency.
        var choice=OwnTaste.Parse(user.Text);choice.Selected=0;choice.Reason="这次具体比较的选择";choice.CardBasis="原始人格卡";
        var answer=new Message(false,"选择《"+name+"》"){When=when};OwnTaste.Record(user,answer,choice,rows);rows.Add(user);rows.Add(answer);
    }
    static ReflectionNote Detail(Case c,DateTime time){return ReflectionEngine.Current(c.S.Snapshot(),time).Single(n=>n.Feature=="细节");}
    public static string[] Run(string root,string first,string second) {
        log=new List<string>();now=DateTime.UtcNow;images=new[]{first,second};
        using(var c=new Case(root,Photo())) {
            var initial=c.Tick(0);Check(initial.Kind=="JournalPlan","idle session chooses a real shared photo without step commands: "+initial.Kind+" "+initial.Error);
            Check(c.Tick(3).Kind=="ContinueWork","journal action uses the shared decision loop");
            var work=c.S.Snapshot().Single(m=>m.Journal!=null);string run=work.ActivityRunId;
            Check(!c.S.CompleteActivity(run,"succeeded"),"generic success callback cannot fabricate a journal page");
            Check(c.Tick(6).Kind=="JournalDraft" && c.S.ReadJournal(work.Journal.Id)==null,"draft is persisted but not exposed as completed work");
            Check(c.Tick(9).Kind=="JournalSaved","photo page and success receipt save together");
            work=c.S.ReadJournal(work.Journal.Id);Check(work!=null && work.Journal.CaptionVersion==1 && work.Journal.Saved!=default(DateTime),"saved page has caption version and real save time");
            Check(c.S.Snapshot().Single(m=>m.DecisionId==run).DecisionOutcome=="succeeded","success receipt follows durable page");
            Check(c.Tick(12).Kind=="JournalShare" && c.S.Snapshot().Count(m=>m.JournalLink!=null)==1,"completed page is shared once with a usable link");
            c.Open();Check(c.S.ReadJournal(work.Journal.Id).Journal.Caption==work.Journal.Caption,"reopen preserves the exact caption and page id");
            for(int i=15;i<100;i+=3)c.Tick(i);
            Check(c.S.Snapshot().Count(m=>m.Journal!=null)==1 && c.S.Snapshot().Count(m=>m.JournalLink!=null)==1,"repeated ticks do not duplicate pages or shares");
            c.S.WithdrawPhoto(work.Journal.SourceId);
            Check(c.S.ReadJournal(work.Journal.Id)==null && PhotoJournal.Pages(c.Store.Load()).Count==0,"withdrawal immediately hides dependent page");
            Check(c.Store.Load().Single(m=>m.JournalLink!=null).ContextBlocked,"withdrawal removes old sharing claim from model context");
            c.Open();Check(c.S.ReadJournal(work.Journal.Id)==null,"withdrawal survives restart");
        }
        using(var c=new Case(root,Photo("摄影：A《雾中山脊》：细节与层次；B《热闹街头》：快速冲突。你会选哪张？我喜欢B。"))) {
            c.Tick(0);var page=c.S.Snapshot().Single(m=>m.Journal!=null).Journal;
            Check(page.PhotoIndex==0 && page.Title=="雾中山脊","selection uses explicit image order and own criteria despite opposing user taste");
            Check(page.Reason.Contains("介绍"),"selection states that its basis is the provided descriptions");
        }
        using(var c=new Case(root,Photo())) {
            c.Tick(0);c.Tick(3);c.Tick(6);string page=c.S.Snapshot().Single(m=>m.Journal!=null).Journal.Id;
            using(var locked=File.Open(c.File,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                var d=c.Tick(9);Check(d.Error!=null && c.S.ReadJournal(page)==null,"failed page save never publishes a completed work");
                Check(c.Store.Load().Single(m=>m.Journal!=null).Journal.State=="draft","failed save preserves durable draft");
            }
            Check(c.Tick(20).Kind=="Wait","failed journal save respects retry interval");
            Check(c.Tick(40).Kind=="JournalSaved" && c.S.ReadJournal(page)!=null,"failed save retries the same page without duplication");
        }
        using(var c=new Case(root,Photo())) {
            c.Tick(0);c.Tick(3);c.Tick(6);var before=c.S.Snapshot().Single(m=>m.Journal!=null);
            c.S.Touch(now.AddSeconds(7));c.S.Tick(now.AddSeconds(8),new AttentionSnapshot{HasDraft=true});
            Check(c.S.Snapshot().Single(m=>m.Journal!=null).ActivityState=="paused","typing interrupts journal work");
            Check(!c.S.CompleteActivity(before.ActivityRunId,"succeeded"),"interrupted old attempt cannot report journal success");
            Check(c.Tick(190).Kind=="JournalResume","sufficient idle time resumes unfinished journal automatically");
            c.Tick(193);c.Tick(196);var after=c.S.ReadJournal(before.Journal.Id);
            Check(after!=null && after.ActivityRunId!=before.ActivityRunId && after.Journal.Caption==before.Journal.Caption,"resumed attempt preserves draft and receives a new run id");
        }
        using(var c=new Case(root,Photo(),new Message(true,""){ConsoleEvent=true,QuietMode=true})) {
            c.Tick(0);c.Tick(3);c.Tick(6);c.Tick(9);c.Tick(12);
            Check(c.S.Snapshot().Any(m=>m.Journal!=null && m.Journal.State=="saved") && !c.S.Snapshot().Any(m=>m.Proactive),"quiet mode permits private work but never shares");
        }
        using(var c=new Case(root,Photo())) {
            c.S.SetJournalPaused(true);c.Tick(0);Check(!c.S.Snapshot().Any(m=>m.Journal!=null),"journal pause prevents new work");
            c.S.SetJournalPaused(false);Check(c.Tick(3).Kind=="JournalPlan","explicit resume allows later work");
        }
        using(var c=new Case(root,Photo(),new Message(true,"先别聊照片"){PhotoTurn="pause"})) {c.Tick(0);Check(!c.S.Snapshot().Any(m=>m.Journal!=null),"paused photo topic excludes autonomous journal");}
        using(var c=new Case(root,new Message(true,"坏图片"){PhotoPreviews=new[]{"invalid"}})){c.Tick(0);Check(!c.S.Snapshot().Any(m=>m.Journal!=null),"unreadable image does not create fabricated page");}
        using(var c=new Case(root,new Message(true,"没有图片"))){c.Tick(0);Check(!c.S.Snapshot().Any(m=>m.Journal!=null),"no material leaves journal unstarted");}
        using(var c=new Case(root,Photo())) {
            c.S.Tick(now,new AttentionSnapshot{HasDraft=true});Check(!c.S.Snapshot().Any(m=>m.Journal!=null),"draft prevents even selecting a new journal page");
        }
        var evidence=new List<Message>();Choices(evidence,"窗边",true,now.AddDays(-5));Choices(evidence,"桥下",true,now.AddDays(-4));
        using(var c=new Case(root,new Message(true,"我心烦的时候，一般希望你先听，以后先听我说。"){Scene="listen-always"})) {
            c.S.ReviewReflections(now);Check(!ReflectionEngine.Current(c.S.Snapshot(),now).Any(),"conditional listening preference is not generalized into a global relationship rule");
        }
        using(var c=new Case(root,Photo())) {
            c.Tick(0);c.Tick(3);c.Tick(6);c.Tick(9);var rows=c.Store.Load();rows[0].WishState="paused";c.Store.Save(rows);c.S.Reload();c.Tick(12);
            Check(!c.S.Snapshot().Any(m=>m.JournalLink!=null),"pausing a source wish prevents sharing its saved journal page");
        }
        var photoEvidence=new List<Message>();Choices(photoEvidence,"照片甲",true,now.AddDays(-3));Choices(photoEvidence,"照片乙",true,now.AddDays(-2));photoEvidence[0].PhotoPreviews=images;
        using(var c=new Case(root,photoEvidence.ToArray())) {
            c.S.ReviewReflections(now);c.S.WithdrawPhoto(photoEvidence[0].MessageId);
            Check(!ReflectionEngine.Current(c.S.Snapshot(),now).Any(n=>n.Feature=="细节"),"withdrawing a source photo also withdraws dependent self-reflection");
        }
        using(var c=new Case(root,evidence.ToArray())) {
            Check(c.S.ReviewReflections(now)!=null,"two dates and different objects support a cross-topic feature reflection");
            var note=Detail(c,now);Check(note.Direction=="偏向" && note.Supports.Length==2 && note.Counters.Length==0,"reflection keeps explicit supporting evidence");
            int count=c.Store.Load().Count;Check(c.S.ReviewReflections(now)==null && c.Store.Load().Count==count,"re-reading identical evidence does not self-reinforce or write");
            var neutral=new PersonaCard{Self="没有固定审美",Interests="暂未设定"};var choice=OwnTaste.Choose("阅读：A《南岸》：细节；B《北岸》：冲突。你会选哪本？",c.S.Snapshot(),neutral);
            Check(choice.Selected==0,"reflection can influence a new object choice without changing the persona card");
            Check(ReflectionEngine.Stage(note,now.AddDays(30))=="休眠" && ReflectionEngine.Stage(note,now.AddDays(200))=="已淡去","reflection rests and fades from the date of actual evidence");
            Check(ReflectionEngine.Bias(c.S.Snapshot(),"细节",now.AddDays(30))==0,"resting reflection stops influencing choices");
            var rows=c.Store.Load();Choices(rows,"雨后",true,now.AddDays(-3));c.Store.Save(rows);c.S.Reload();c.S.ReviewReflections(now);
            Check(Detail(c,now).Reason.Contains("维持原判断") && Detail(c,now).Supports.Length==3,"new supporting experience explains maintaining the earlier judgment");
            rows=c.Store.Load();foreach(int i in Enumerable.Range(1,4))Choices(rows,"转向"+i,false,now.AddDays(-2).AddHours(i));c.Store.Save(rows);c.S.Reload();
            Check(c.S.ReviewReflections(now)==null,"daily two-batch budget postpones more reflection");
            c.S.ReviewReflections(now.AddDays(1));note=Detail(c,now.AddDays(1));
            Check(note.Direction=="不再优先" && note.Supports.Length==3 && note.Counters.Length==4 && note.Reason.Contains("修订"),"multiple counterexamples revise a judgment while retaining earlier evidence");
            c.Open();Check(Detail(c,now.AddDays(1)).Version==3,"reflection versions survive restart");
            rows=c.Store.Load();var reflection=rows.Last(m=>m.Reflection!=null && m.Reflection.Feature=="细节");
            rows.Add(new Message(false,"此前的反思结论"){ContextSources=new[]{IdentityLedger.Reference(reflection)}});c.Store.Save(rows);
            rows=c.Store.Load();OwnTaste.Revoke(rows,note.Supports[0]);c.Store.Save(rows);c.S.Reload();
            var updated=Detail(c,now.AddDays(1));
            Check(updated.Version==note.Version+1 && updated.Supports.Length==2 && updated.Counters.Length==4 && !updated.Supports.Contains(note.Supports[0]) && updated.Direction=="不再优先","remaining independent evidence produces one revised conclusion after withdrawal");
            Check(c.Store.Load().Single(m=>m.Text=="此前的反思结论").ContextBlocked,"removing reflection evidence also blocks replies that used the old conclusion");
        }
        var sleeping=new List<Message>();Choices(sleeping,"旧窗",true,now.AddDays(-40));Choices(sleeping,"旧桥",true,now.AddDays(-39));
        using(var c=new Case(root,sleeping.ToArray())) {
            c.S.ReviewReflections(now.AddDays(-38));Check(Detail(c,now).LatestEvidence<now.AddDays(-21),"rest uses observation dates rather than the last time a record was opened");
            var rows=c.Store.Load();Choices(rows,"新岸",true,now.AddHours(-1));c.Store.Save(rows);c.S.Reload();c.S.ReviewReflections(now);
            Check(ReflectionEngine.Stage(Detail(c,now),now)=="有效" && Detail(c,now).Version==2,"new independent experience wakes a resting reflection with a new version");
        }
        var single=new List<Message>();Choices(single,"同一本",true,now.AddDays(-3));Choices(single,"同一本",true,now.AddDays(-2));
        using(var c=new Case(root,single.ToArray())) {c.S.ReviewReflections(now);Check(!ReflectionEngine.Current(c.S.Snapshot(),now).Any(n=>n.Feature!=null),"repeated same comparison cannot become a general reflection");}
        var relation=new[]{new Message(true,"你误会我了"){Scene="misunderstood",When=now.AddDays(-3)},new Message(true,"刚才是我误会你了"){Scene="repair",When=now.AddDays(-2)},new Message(true,"以后先听我说"){Scene="listen-always",When=now.AddDays(-1)}};
        using(var c=new Case(root,relation)) {
            c.S.ReviewReflections(now);var note=ReflectionEngine.Current(c.S.Snapshot(),now).Single();
            Check(note.Statement.Contains("修复") && note.Statement.Contains("先听") && note.Supports.Length==3,"relationship review links misunderstanding repair and explicit boundary");
            Check(ReflectionEngine.Current(c.S.Snapshot(),now.AddDays(100)).Single().Statement==note.Statement,"absence alone does not fabricate relationship deterioration");
            var rows=c.Store.Load();rows[1].ContextBlocked=true;c.Store.Save(rows);c.S.Reload();
            Check(!ReflectionEngine.Current(c.S.Snapshot(),now).Any(),"removed relationship event withdraws inferred relationship review");
        }
        using(var c=new Case(root,evidence.ToArray())) {
            using(var locked=File.Open(c.File,FileMode.Open,FileAccess.Read,FileShare.Read)) {bool failed=false;try{c.S.ReviewReflections(now);}catch(IOException){failed=true;}Check(failed && !c.S.Snapshot().Any(m=>m.Reflection!=null),"failed reflection save does not publish a changed personality");}
            Check(c.S.ReviewReflections(now)!=null,"reflection save can retry after recovery");
        }
        return log.ToArray();
    }
}
