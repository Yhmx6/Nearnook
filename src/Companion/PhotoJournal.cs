using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media.Imaging;

namespace WhaleChat
{
    [DataContract]
    public sealed class JournalPage
    {
        [DataMember] public string Id, PhotoId, SourceId, EvidenceId, Title, Caption, Reason, State;
        [DataMember] public int PhotoIndex, CaptionVersion;
        [DataMember] public DateTime Created;
        [DataMember(EmitDefaultValue=false)] public DateTime Saved;
        [DataMember] public DateTime? Shared;
        internal JournalPage Copy(){return (JournalPage)MemberwiseClone();}
    }
    public static class PhotoJournal
    {
        public static string PhotoId(string data){using(var sha=SHA256.Create())return "photo_"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(data))).Replace("-","");}
        public static string SourceId(Message source,int index) { return MediaStore.FileName(source.PhotoPreviews[index])!=null && source.PhotoIds!=null && index<source.PhotoIds.Length && source.PhotoIds[index]!=null ? source.PhotoIds[index] : PhotoId(source.PhotoPreviews[index]); }
        internal static bool Held(List<Message> rows,JournalPage page,DateTime now){
            var source=rows.FirstOrDefault(m=>m.MessageId==page.SourceId);
            return source==null || PhotoReference.Held(rows,source,page.PhotoIndex,now);
        }
        public static bool Paused(List<Message> rows){
            rows=ScopePolicy.Companion(rows);
var last=rows.LastOrDefault(m=>m.JournalPaused.HasValue);return last!=null && last.JournalPaused.Value;}
        internal static bool TopicPaused(List<Message> rows){
            rows=ScopePolicy.Companion(rows);
var last=rows.LastOrDefault(m=>m.PhotoTurn=="pause" || m.PhotoTurn=="resume");return last!=null && last.PhotoTurn=="pause";}
        public static bool Valid(List<Message> rows,JournalPage page) {
            rows=ScopePolicy.Companion(rows);

            var source=rows.FirstOrDefault(m=>m.MessageId==page.SourceId);
            return source!=null && source.Mine && !source.ContextBlocked && source.PhotoAllowed!=false && source.MemoryTier!="removed" && source.WishState!="cancelled" &&
                source.PhotoPreviews!=null && page.PhotoIndex>=0 && page.PhotoIndex<source.PhotoPreviews.Length && SourceId(source,page.PhotoIndex)==page.PhotoId &&
                (page.EvidenceId==null || rows.Any(m=>m.OwnChoice!=null && m.OwnChoice.Id==page.EvidenceId && !m.OwnChoice.Revoked));
        }
        internal static bool ImageValid(string data,string storePath=null) {
            if(string.IsNullOrEmpty(data) || data.Length>100000)return false;
            try{using(var stream=new MemoryStream(MediaStore.Bytes(data,storePath))){var image=BitmapDecoder.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);return image.Frames.Count>0 && image.Frames[0].PixelWidth>0;}}
            catch(FormatException){return false;}catch(NotSupportedException){return false;}catch(IOException){return false;}catch(ArgumentException){return false;}
        }
        public static List<Message> Pages(List<Message> rows){
            rows=ScopePolicy.Companion(rows);
return rows.Where(m=>m.Journal!=null && m.Journal.State!="withdrawn" && Valid(rows,m.Journal)).OrderByDescending(m=>m.Journal.Created).ToList();}
        internal static JournalPage Candidate(List<Message> rows,PersonaCard card,DateTime now) {
            rows=ScopePolicy.Companion(rows);

            if(Paused(rows) || TopicPaused(rows) || rows.Any(m=>m.Journal!=null && m.Journal.Created.ToLocalTime().Date==now.ToLocalTime().Date))return null;
            foreach(var source in rows.Where(m=>m.Mine && m.When<=now && !m.ContextBlocked && m.PhotoAllowed!=false && m.PhotoPreviews!=null && m.PhotoPreviews.Length>0 && m.WishState!="paused" && m.WishState!="cancelled" && m.MemoryTier!="removed").OrderByDescending(m=>m.When)) {
                int index=0;string title="一页照片随记",reason="还没有足够的画面依据，先按分享顺序保留一张，不推断照片内容。",evidence=null;
                // A/B descriptions explicitly correspond to the attached order. Legacy fog/sunset claims do not.
                var parsed=OwnTaste.Parse(source.Text);
                if(parsed!=null && parsed.Domain=="摄影" && source.PhotoPreviews.Length==2) {
                    var prior=rows.FirstOrDefault(m=>m.OwnChoice!=null && !m.OwnChoice.Revoked && m.OwnChoice.SourceId==source.MessageId && m.OwnChoice.Fingerprint==parsed.Fingerprint);
                    var choice=OwnTaste.Choose(source.Text,rows,card);
                    int selected=prior!=null?prior.OwnChoice.Selected:choice.Selected;
                    if(selected>=0){index=selected;title=parsed.Options[index];reason="按这次分享的选项介绍选择："+(prior!=null?prior.OwnChoice.Reason:choice.Reason);evidence=prior==null?null:prior.OwnChoice.Id;}
                }
                foreach(int slot in Enumerable.Range(0,source.PhotoPreviews.Length).OrderBy(i=>i!=index)){
                    string data=source.PhotoPreviews[slot];
                    if(PhotoReference.Held(rows,source,slot,now) || !ImageValid(data,source.ReadPath))continue;
                    string photo=SourceId(source,slot);
                    if(rows.Any(m=>m.Journal!=null && m.Journal.PhotoId==photo))continue;
                    bool preferred=slot==index;
                    return new JournalPage{Id="page_"+photo,PhotoId=photo,SourceId=source.MessageId,PhotoIndex=slot,
                        EvidenceId=preferred?evidence:null,Title=preferred?title:"一页照片随记",
                        Reason=preferred?reason:"这张照片可以继续整理。",State="planned",Created=now};
                }
            }
            return null;
        }
        internal static void Reconcile(List<Message> rows) {
            for(int i=0;i<rows.Count;i++)if(rows[i].Journal!=null && rows[i].Journal.State!="withdrawn" && !Valid(rows,rows[i].Journal)) {
                var copy=rows[i].Copy();copy.Journal=copy.Journal.Copy();copy.Journal.State="withdrawn";copy.ActivityState="cancelled";copy.ContextBlocked=true;copy.Revision++;rows[i]=copy;
                foreach(var linked in rows.Where(m=>copy.Journal.Id!=null && m.JournalLink==copy.Journal.Id || copy.ActivityRunId!=null && m.DecisionId==copy.ActivityRunId).ToList()) {
                    var old=linked.Copy();old.ContextBlocked=true;if(old.DecisionOutcome=="selected")old.DecisionOutcome="cancelled";rows[rows.IndexOf(linked)]=old;
                }
            }
        }
        internal static string Respond(string text,List<Message> rows) {
            if(!new[]{"看看手记","手记写好了吗","最近做了什么","为什么选这张","为什么挑这张"}.Any(text.Contains))return null;
            var saved=Pages(rows).FirstOrDefault(m=>m.Journal.State=="saved" && !Held(rows,m.Journal,DateTime.UtcNow));
            if(saved==null)return Pages(rows).Any()?"照片手记还在整理，尚未完成，我不会把草稿说成作品。":"我还没有完成照片手记。有可用照片、空闲时再整理。";
            return "我保存了《"+saved.Journal.Title+"》这一页：「"+saved.Journal.Caption+"」"+saved.Journal.Reason+" 可以在近况的照片手记里打开。";
        }
        public static string Context(List<Message> rows) {
            var pages=Pages(rows).Where(m=>m.Journal.State=="saved" && !Held(rows,m.Journal,DateTime.UtcNow)).Take(3).ToList();
            return pages.Count==0?"":"\n已保存的照片手记（确有页面；只使用预览图，未推断未观察细节）："+string.Join("；",pages.Select(m=>m.Journal.Title+"："+m.Journal.Caption));
        }
    }
    public sealed partial class CompanionSession
    {
        public void SetJournalPaused(bool value){lock(gate){if(disposed)throw new ObjectDisposedException("CompanionSession");var next=BeginChange();next.Add(new Message(true,""){ConsoleEvent=true,JournalPaused=value});Commit(next);if(value)PauseActivities("用户暂停照片手记",DateTime.UtcNow);}}
        public void WithdrawPhoto(string sourceId){lock(gate){if(disposed)throw new ObjectDisposedException("CompanionSession");var next=BeginChange();var source=next.First(m=>m.MessageId==sourceId);var copy=source.Copy();copy.PhotoAllowed=false;next[next.IndexOf(source)]=copy;foreach(var evidence in next.Where(m=>m.OwnChoice!=null && m.OwnChoice.SourceId==sourceId).ToList())OwnTaste.Revoke(next,evidence.OwnChoice.Id);Commit(next);}}
        public Message ReadJournal(string pageId){lock(gate){return Snapshot().FirstOrDefault(m=>m.Journal!=null && m.Journal.Id==pageId && m.Journal.State=="saved" && PhotoJournal.Valid(Messages,m.Journal));}}
        SessionDecision LifeDecision(string kind,string reason,Message row,DateTime now){return new SessionDecision{Kind=kind,Reason=reason,SourceId=row==null?null:row.MessageId,ActionId=row==null?null:row.ActivityRunId,When=now,NextEvaluation=now.AddSeconds(2),Changed=true};}
        void CommitActivityPage(List<Message> next,Message work,DateTime now) {
            try{Commit(next);}
            catch(Exception e){
                if(e is IOException || e is UnauthorizedAccessException)pendingFailures.Add(new PendingFailure{Id="save-failure:"+Guid.NewGuid().ToString("N"),WorkId=work.MessageId,When=now});
                throw;
            }
        }
        SessionDecision AdvanceLife(DateTime now,AttentionSnapshot attention) {
            if(now-lastInteraction<TimeSpan.FromMinutes(3))return null;
            var practice=AdvancePractice(now);
            if(practice!=null)return practice;
            if(!PhotoJournal.Paused(Messages) && !PhotoJournal.TopicPaused(Messages)) {
                var running=Messages.FirstOrDefault(m=>m.Journal!=null && m.Journal.State!="saved" && m.Journal.State!="withdrawn" && m.ActivityState=="running");
                if(running!=null && !PhotoJournal.Held(Messages,running.Journal,now) && !interruptedRuns.Contains(running.ActivityRunId) && PhotoJournal.Valid(Messages,running.Journal)) {
                    var appraisal=Agency.Evaluate(Messages,running,now);
                    if(appraisal.RetryAt>now){var wait=LifeDecision("Wait",appraisal.Feeling+"；"+appraisal.NextStep,running,now);wait.NextEvaluation=appraisal.RetryAt;wait.Changed=false;return wait;}
                    var next=BeginChange();var work=running.Copy();work.Journal=work.Journal.Copy();
                    Agency.Select(next,work,Card,now);
                    var source=next.First(m=>m.MessageId==work.ActivitySourceId);
                    if(source.WishState=="paused" || source.Revision!=work.ActivitySourceRevision)return null;
                    if(work.Journal.State=="planned") {
                        work.Journal.Caption=work.Journal.Title=="一页照片随记"?"这一页，留给我们曾一起停下来看的片刻。":"先把《"+work.Journal.Title+"》留在这一页，慢慢再看。";
                        work.Journal.CaptionVersion=1;work.Journal.State="draft";next[next.IndexOf(running)]=work;CommitActivityPage(next,work,now);
                        return LifeDecision("JournalDraft","题注草稿已保存，尚未成为作品",work,now);
                    }
                    work.Journal.State="saved";work.Journal.Saved=now;work.ActivityState="done";next[next.IndexOf(running)]=work;
                    var receipt=next.First(m=>m.DecisionId==work.ActivityRunId);var ack=receipt.Copy();ack.DecisionOutcome="succeeded";ack.DecisionReason="照片页、题注版本与成功回执已在同一次存档中保存";next[next.IndexOf(receipt)]=ack;
                    Agency.Record(next,work,"succeeded","照片页《"+work.Journal.Title+"》与题注已保存，可以打开；还没有据此评价作品质量。",now,"experience:"+work.ActivityRunId+":succeeded");
                    CommitActivityPage(next,work,now);return LifeDecision("JournalSaved","照片手记已保存，可以打开；等待合适时机分享",work,now);
                }
                var paused=Messages.FirstOrDefault(m=>m.Journal!=null && m.Journal.State!="saved" && m.Journal.State!="withdrawn" && m.ActivityState=="paused" && !PhotoJournal.Held(Messages,m.Journal,now) && PhotoJournal.Valid(Messages,m.Journal));
                if(paused!=null && !Messages.Any(m=>m.ActivityState=="running")) {
                    var source=Messages.First(m=>m.MessageId==paused.ActivitySourceId);
                    if(source.WishState!="paused") {
                        var appraisal=Agency.Evaluate(Messages,paused,now);
                        if(appraisal.RetryAt>now){var wait=LifeDecision("Wait",appraisal.Feeling+"；"+appraisal.NextStep,paused,now);wait.NextEvaluation=appraisal.RetryAt;wait.Changed=false;return wait;}
                        ResumeActivity(paused.ActivityId);return LifeDecision("JournalResume","空闲后继续未完成的照片手记",paused,now);
                    }
                }
                if(!Messages.Any(m=>m.ActivityState=="running" || m.ActivityState=="ready" || m.Journal!=null && m.ActivityState=="paused" && m.Journal.State!="withdrawn")) {
                    var page=PhotoJournal.Candidate(Messages,Card,now);
                    if(page!=null){var next=BeginChange();var work=new Message(true,""){ConsoleEvent=true,Owner="character",When=now,Journal=page,ActivityId="journal_"+page.Id,ActivitySourceId=page.SourceId,ActivityDescription="写一页《"+page.Title+"》照片手记",ActivitySubject=page.Title,ActivityQuietAllowed=true,ActivityState="ready"};work.Goal=Agency.Create(work,next,Card,now);next.Add(work);Commit(next);return LifeDecision("JournalPlan","想保留值得回看的片刻；从已分享照片中选一张，准备写手记",work,now);}
                }
                var share=PhotoJournal.Pages(Messages).LastOrDefault(m=>m.Journal.State=="saved" && !m.Journal.Shared.HasValue && !PhotoJournal.Held(Messages,m.Journal,now) && Messages.Any(s=>s.MessageId==m.Journal.SourceId && s.WishState!="paused"));
                if(share!=null && attention.Foreground && now>=nextShare && !FollowUps.Quiet(Messages) && !Agency.DeferSharing(Messages,now)) {
                    var next=BeginChange();var copy=share.Copy();copy.Journal=copy.Journal.Copy();copy.Journal.Shared=now;next[next.IndexOf(share)]=copy;
                    next.Add(new Message(false,"我给《"+copy.Journal.Title+"》留了一页照片手记：「"+copy.Journal.Caption+"」可以点开这一页看看。"){When=now,Proactive=true,JournalLink=copy.Journal.Id,ContextSources=new[]{IdentityLedger.Reference(next.First(m=>m.MessageId==copy.Journal.SourceId))},DecisionId="journal-share:"+copy.Journal.Id,DecisionKind="JournalShare",DecisionOutcome="committed"});
                    Commit(next);nextShare=now.AddMinutes(3);return LifeDecision("JournalShare","已分享真实保存的照片页",copy,now);
                }
            }
            return Reflect(now);
        }
    }
}
