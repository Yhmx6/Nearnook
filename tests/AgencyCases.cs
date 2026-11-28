using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using WhaleChat;

public static class AgencyCases
{
    sealed class Offline:ILocalVectors{public bool Installed{get{return false;}}public Task<float[][]> Encode(string[] s,CancellationToken t){throw new Exception("Unexpected network request");}public void Dispose(){}}
    sealed class Case:IDisposable {
        public ChatStore Store;public CompanionSession S;public string File;
        public Case(string root,params Message[] rows){var dir=Path.Combine(root,Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);File=Path.Combine(dir,"conversation.json");Store=new ChatStore(File);Store.Save(rows.ToList());Open();}
        public void Open(){if(S!=null)S.Dispose();S=new CompanionSession(Store,new Offline());S.Reload();S.Touch(now.AddMinutes(-4));}
        public void Dispose(){S.Dispose();}
        public SessionDecision Tick(int seconds){return S.Tick(now.AddSeconds(seconds),new AttentionSnapshot());}
        public Message Work(){return S.Snapshot().First(m=>m.Journal!=null);}
    }
    static DateTime now;static string image;static List<string> log;
    static void Check(bool ok,string message){if(!ok)throw new Exception("FAIL: "+message);log.Add("PASS: "+message);}
    static Message Photo(){return new Message(true,"这张照片留给你看看"){When=now.AddMinutes(-10),PhotoPreviews=new[]{image}};}
    static Message Source(){return new Message(true,"这份材料可供整理"){When=now.AddMinutes(-10)};}
    static void Done(Case c){foreach(int second in new[]{0,3,6,9})c.Tick(second);}
    public static string[] Run(string root,string picture) {
        image=picture;now=DateTime.UtcNow;log=new List<string>();
        using(var c=new Case(root,Photo())) {
            c.Tick(0);var work=c.Work();
            Check(work.Goal!=null && work.Goal.Id=="goal_"+work.ActivityId,"autonomous material selection creates one stable personal goal");
            Check(work.Goal.Motive.Contains("片刻") && work.Goal.Basis.Contains("初始活动动机"),"initial motive is attributed to capability setup, not invented learned preference");
            Check(work.Goal.State=="open" && Agency.Experiences(c.S.Snapshot(),now).Count==0,"a plan is not a completed experience");
            Check(work.Goal.BasisSources.Contains(work.ActivitySourceId+"@input"),"goal retains a real source reference");
            c.Tick(3);work=c.Work();Check(work.Goal.State=="active" && work.Goal.ExpectedSuccess==.5,"selection records appraisal before execution");
            c.Tick(6);Check(c.Work().Goal.State!="fulfilled" && Agency.Experiences(c.S.Snapshot(),now.AddSeconds(6)).Count==0,"a draft does not fulfil a goal or reward the character");
            c.Tick(9);work=c.Work();var events=Agency.Experiences(c.S.Snapshot(),now.AddSeconds(10));
            Check(work.Goal.State=="fulfilled" && events.Count==1 && events[0].Experience.Outcome=="succeeded","real page and goal fulfilment and experience are saved together");
            Check(events[0].Experience.RunId==work.ActivityRunId && events[0].Experience.GoalId==work.Goal.Id,"experience traces the exact goal and execution attempt");
            Check(events[0].Experience.Lesson.Contains("没有证明作品质量"),"success learns execution reliability, not artistic merit or personal preference");
            Check(Agency.MoodEffect(c.S.Snapshot(),now.AddSeconds(10))>0 && CharacterState.Build(c.S.Snapshot(),now.AddSeconds(10)).Mood==7,"actual goal progress affects the displayed bounded mood");
            Check(Agency.Evaluate(c.S.Snapshot(),work,now.AddSeconds(10)).ExpectedSuccess>.5,"confirmed result changes the next execution expectation");
            string goal=work.Goal.Id;c.Open();Check(c.Work().Goal.Id==goal && c.Work().Goal.State=="fulfilled","goal and outcome survive restart");
            c.Tick(15);c.Tick(18);Check(Agency.Experiences(c.S.Snapshot(),now.AddSeconds(20)).Count==1,"repeated ticks and sharing do not reinforce a completed experience");
            Check(Math.Abs(Agency.MoodEffect(c.S.Snapshot(),now.AddDays(10)))<.01,"feelings settle over elapsed time without inventing offline events");
            Check(Agency.Evaluate(c.S.Snapshot(),c.Work(),now.AddDays(31)).ExpectedSuccess==.5,"old execution evidence expires without claiming relationship decay");
            var rows=c.Store.Load();var eventRow=rows.Single(m=>m.Experience!=null);
            rows.Add(new Message(false,"之前的行动心得"){ContextSources=new[]{IdentityLedger.Reference(eventRow)}});c.Store.Save(rows);c.S.Reload();
            c.S.WithdrawPhoto(c.Work().Journal.SourceId);
            Check(Agency.Goals(c.S.Snapshot()).Count==0 && Agency.Experiences(c.S.Snapshot(),now.AddSeconds(20)).Count==0,"photo withdrawal invalidates both goal and experience");
            Check(c.S.Snapshot().Single(m=>m.Goal!=null).Goal.State=="withdrawn","withdrawal is explicit in the durable goal state, not just hidden in the view");
            Check(Agency.MoodEffect(c.S.Snapshot(),now.AddSeconds(20))==0 && Agency.Context(c.S.Snapshot(),now.AddSeconds(20))=="","withdrawn experiences stop influencing feelings and conversation");
            Check(c.Store.Load().Last().ContextBlocked,"replies based on withdrawn action experience are removed from current context");
            c.Open();Check(Agency.Goals(c.S.Snapshot()).Count==0,"restart cannot revive withdrawn goals");
        }
        using(var c=new Case(root,Photo())) {
            c.Tick(0);c.Tick(3);c.Tick(6);string goal=c.Work().Goal.Id;string oldRun=c.Work().ActivityRunId;
            c.S.Touch(now.AddSeconds(7));var events=Agency.Experiences(c.S.Snapshot(),now.AddSeconds(8));
            Check(events.Count==1 && events[0].Experience.Outcome=="interrupted" && events[0].Experience.Valence==0,"user interruption has a neutral factual receipt");
            Check(c.Work().Goal.State=="paused" && Agency.Evaluate(c.S.Snapshot(),c.Work(),now.AddSeconds(8)).ExpectedSuccess==.5,"interruption does not reduce confidence or abandon the goal");
            Check(Agency.MoodEffect(c.S.Snapshot(),now.AddSeconds(8))==0,"user interaction is never counted as negative emotion");
            c.Tick(190);c.Tick(193);c.Tick(196);
            Check(c.Work().Goal.Id==goal && c.Work().Goal.State=="fulfilled" && c.Work().ActivityRunId!=oldRun,"resume continues the same goal under a new attempt");
            Check(Agency.Experiences(c.S.Snapshot(),now.AddSeconds(200)).Count==2,"one interruption and one success are distinct experiences");
        }
        using(var c=new Case(root,Photo())) {
            c.Tick(0);c.Tick(3);c.Tick(6);
            using(var locked=File.Open(c.File,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                c.Tick(9);Check(c.Work().Goal.State!="fulfilled" && Agency.MoodEffect(c.S.Snapshot(),now.AddSeconds(10))==0,"failed save publishes neither success nor a fabricated durable feeling");
                Check(c.Tick(20).Kind=="Wait","save failure first respects the retry interval");
            }
            c.Tick(40);var experiences=Agency.Experiences(c.S.Snapshot(),now.AddSeconds(41));
            Check(experiences.Count==2 && experiences[0].Experience.Outcome=="failed" && experiences[1].Experience.Outcome=="succeeded","after storage recovers, the actual failure and subsequent success are recorded in order");
            Check(experiences[1].Experience.ExpectedSuccess<.5,"the retry uses the failed attempt in its appraisal");
            c.Open();Check(Agency.Experiences(c.S.Snapshot(),now.AddSeconds(41)).Count==2,"recovered failure evidence survives restart without duplication");
        }
        using(var c=new Case(root,Photo())) {
            c.Tick(0);c.Tick(3);
            using(var locked=File.Open(c.File,FileMode.Open,FileAccess.Read,FileShare.Read))c.Tick(6);
            Check(c.Tick(40).Kind=="JournalDraft","one failure still permits a cautious retry");
            using(var locked=File.Open(c.File,FileMode.Open,FileAccess.Read,FileShare.Read))c.Tick(43);
            var wait=c.Tick(74);
            Check(wait.Kind=="Wait" && wait.Reason.Contains("受挫") && c.Work().Journal.State=="draft","two actual failures make the character rest instead of blindly retrying");
            Check(Math.Abs((Agency.Evaluate(c.S.Snapshot(),c.Work(),now.AddSeconds(75)).RetryAt-now.AddSeconds(343)).TotalMilliseconds)<1,"rest deadline derives from the actual last failed attempt");
            c.Open();Check(c.Tick(100).Kind=="Wait" && Agency.Experiences(c.S.Snapshot(),now.AddSeconds(101)).Count==3,"reopening and interruption retain the failed-attempt rest period");
            c.Tick(344);c.Tick(347);c.Tick(350);
            Check(c.Work().Journal.State=="saved" && c.Work().Goal.State=="fulfilled","rest ends and the existing draft can still complete");
        }
        using(var c=new Case(root,Photo(),new Message(true,"有点难过，想先说说"){Scene="concern",When=now.AddMinutes(-4)})) {
            Done(c);c.Tick(12);
            Check(c.Work().Journal.State=="saved" && !c.S.Snapshot().Any(m=>m.JournalLink!=null),"concern allows private work but postpones celebratory sharing");
            c.Tick(700);Check(c.S.Snapshot().Count(m=>m.JournalLink!=null)==1,"deferred sharing becomes eligible without inventing a relationship change");
        }
        // Counterfactual: identical new candidates, same IDs and no user preference changes;
        // vary only the confirmed outcome of a previous activity.
        string chosenSuccess=null,chosenFailure=null;
        foreach(string outcome in new[]{"succeeded","failed"})using(var c=new Case(root,Source())) {
            string source=c.S.Snapshot()[0].MessageId;c.S.OfferActivity("old",source,"以前的整理","同类整理",null,true);
            var action=c.Tick(0);c.S.CompleteActivity(action.ActionId,outcome);
            var rows=c.Store.Load();
            rows.Add(new Message(true,""){ConsoleEvent=true,MessageId="candidate_z",ActivityId="next-same",ActivitySourceId=source,ActivityDescription="接着整理",ActivitySubject="同类整理",ActivityState="ready",ActivityQuietAllowed=true});
            rows.Add(new Message(true,""){ConsoleEvent=true,MessageId="candidate_a",ActivityId="next-other",ActivitySourceId=source,ActivityDescription="另一件事",ActivitySubject="其他事项",ActivityState="ready",ActivityQuietAllowed=true});
            c.Store.Save(rows);c.S.Reload();var selected=c.Tick(3);
            Check(selected.Candidates.Count==2 && selected.Reason.Contains("回执") == (outcome=="succeeded"),"alternative selection uses actual outcome evidence: "+outcome);
            if(outcome=="succeeded")chosenSuccess=selected.SourceId;else chosenFailure=selected.SourceId;
            Check(c.S.Snapshot().All(m=>m.OwnChoice==null && m.PreferenceKey==null),"execution learning does not write a self or user taste: "+outcome);
        }
        Check(chosenSuccess=="candidate_z" && chosenFailure=="candidate_a","changing only prior outcome changes the next selected activity");
        using(var c=new Case(root,Photo())) {
            Done(c);var snapshot=c.S.Snapshot();snapshot.Single(m=>m.Goal!=null).Goal.Motive="external mutation";snapshot.Single(m=>m.Experience!=null).Experience.Fact="external mutation";
            Check(!Agency.Context(c.S.Snapshot(),now.AddSeconds(10)).Contains("external mutation"),"goal and experience snapshots do not expose mutable session state");
            c.S.SetJournalPaused(true);c.Tick(12);Check(!c.S.Snapshot().Any(m=>m.JournalLink!=null),"explicit pause still overrides a fulfilled goal's desire to share");
        }
        using(var c=new Case(root,Photo())) {
            var source=c.S.Snapshot()[0];c.S.OfferActivity("registered",source.MessageId,"先完成已有事项","任务",null,true);
            Check(c.Tick(0).Kind=="ContinueWork" && c.S.Snapshot().All(m=>m.Journal==null),"new journal planning cannot displace an already selected activity");
        }
        using(var c=new Case(root,Source())) {
            string source=c.S.Snapshot()[0].MessageId;c.S.OfferActivity("forgot",source,"整理","任务",null,true);var d=c.Tick(0);c.S.CompleteActivity(d.ActionId,"succeeded");
            var rows=c.Store.Load();rows[0].ContextBlocked=true;c.Store.Save(rows);c.S.Reload();
            Check(Agency.Goals(c.S.Snapshot()).Count==0 && Agency.Experiences(c.S.Snapshot(),now.AddSeconds(10)).Count==0,"forgetting a non-photo source also invalidates dependent goals and lessons");
        }
        return log.ToArray();
    }
}
