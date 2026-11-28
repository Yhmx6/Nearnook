using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace WhaleChat
{
    [DataContract]
    public sealed class PracticePage
    {
        [DataMember] public string Series, Hypothesis, Field, Executor, MaterialId, PreviousWork, Note, Feedback;
        [DataMember] public string Assessment, Explanation, CounterSource;
        [DataMember] public int Edition;
        [DataMember] public DateTime? Saved, Reviewed;
        internal PracticePage Copy(){return (PracticePage)MemberwiseClone();}
    }

    internal sealed class DevelopmentDirection
    {
        internal GrowthRevision Growth;
        internal Message Last, Material;
        internal string Executor, Title;
        internal static bool NeedsRevision(PracticePage page)
        {
            return page.Edition==1 && (page.Feedback=="revise" || page.Feedback==null && page.Assessment=="revise");
        }
        internal bool NeedsWork {get{return Last==null || NeedsRevision(Last.Practice);}}

        internal static string TitleFor(string executor)
        {
            switch(executor){
                case "reason":return "给自己的选择写一句依据";
                case "alternative":return "回头看看没选的那一项";
                case "opening":return "准备一个具体的开场问题";
                case "clarify":return "换一种问法，先澄清对方需要什么";
                case "caption":return "为已经写下的题注准备分享说明";
                default:return "等待可用的练习";
            }
        }
        static string ExecutorFor(string field)
        {
            switch(field){
                case "directness":return "reason";
                case "exploration":return "alternative";
                case "initiative":return "opening";
                case "draft-sharing":return "caption";
                default:return null;
            }
        }
        static Message MaterialFor(List<Message> rows,GrowthRevision r,string executor,DateTime now)
        {
            if(executor=="opening" || executor=="clarify")
                return rows.LastOrDefault(m=>r.Supports.Contains(m.MessageId) && m.When<=now && !m.ContextBlocked);
            if(executor=="caption")return PhotoJournal.Pages(rows).FirstOrDefault(m=>m.Journal.State=="saved"
                && m.Journal.Saved<=now && !PhotoJournal.Held(rows,m.Journal,now) && !string.IsNullOrWhiteSpace(m.Journal.Caption) && r.Contexts.Contains("摄影交流"));
            if(executor=="reason" || executor=="alternative")
                return rows.LastOrDefault(m=>m.OwnChoice!=null && !m.OwnChoice.Revoked && m.When<=now && !m.ContextBlocked &&
                    MessageScope.EligibleForNewGrowth(m) && r.Contexts.Contains(m.OwnChoice.Domain+"交流") &&
                    rows.Any(s=>s.MessageId==m.OwnChoice.SourceId && MessageScope.EligibleForNewGrowth(s) && SemanticLearning.Motive(s.Text)=="self"));
            return null;
        }
        internal static List<DevelopmentDirection> Options(List<Message> rows,PersonaCard profile,DateTime now)
        {
            var options=new List<DevelopmentDirection>();
            foreach(var hypothesis in GrowthEngine.Active(rows,profile)){
                var last=rows.LastOrDefault(m=>m.Practice!=null && m.Practice.Series==hypothesis.Series);
                if(last!=null && (last.ContextBlocked || last.ActivityState=="abandoned" || last.Practice.Feedback=="keep" || last.Practice.Feedback=="stop" ||
                    (last.Practice.Feedback=="revise" && last.Practice.Edition>=2) ||
                    (last.Practice.Feedback==null && last.Practice.Assessment=="keep")))continue;
                string executor=last==null?ExecutorFor(hypothesis.Field):NeedsRevision(last.Practice)?"clarify":last.Practice.Executor;
                var material=MaterialFor(rows,hypothesis,executor,now);
                options.Add(new DevelopmentDirection{Growth=hypothesis,Last=last,Executor=executor,Material=material,Title=TitleFor(executor)});
            }
            return options.OrderByDescending(o=>o.Last!=null && !o.NeedsWork)
                .ThenByDescending(o=>o.Material!=null).ThenByDescending(o=>o.Last!=null)
                .ThenByDescending(o=>o.Growth.Stage=="adopted").ThenBy(o=>o.Growth.Day,StringComparer.Ordinal)
                .ThenBy(o=>o.Growth.Field,StringComparer.Ordinal).Take(2).ToList();
        }
        internal static bool Paused(List<Message> rows,Message work)
        {
            if(FollowUps.Quiet(rows))return true;
            var m=rows.FirstOrDefault(x=>x.MessageId==work.Practice.MaterialId);
            return m!=null && ((work.Practice.Field=="draft-sharing" && PhotoJournal.Paused(rows)) ||
                (m.Journal!=null || m.OwnChoice!=null && m.OwnChoice.Domain=="摄影" || SemanticLearning.Context(m.Text)=="摄影交流") && PhotoJournal.TopicPaused(rows));
        }
        internal static string Execute(List<Message> rows,Message work,Message material)
        {
            var choice=material.OwnChoice;
            switch(work.Practice.Executor){
                case "reason":
                    if(choice==null || choice.Revoked)return null;
                    return "我选《"+choice.Options[choice.Selected]+"》。当时看到的线索是“"+choice.Descriptions[choice.Selected]+"”。"+choice.Reason;
                case "alternative":
                    if(choice==null || choice.Revoked)return null;
                    int other=1-choice.Selected;
                    return "上次我选了《"+choice.Options[choice.Selected]+"》。再看《"+choice.Options[other]+"》里的“"+choice.Descriptions[other]+"”，如果只看这一点，我的选择会变吗？";
                case "caption":
                    if(material.Journal==null || material.Journal.State!="saved" || string.IsNullOrWhiteSpace(material.Journal.Caption))return null;
                    return "如果对方想看《"+material.Journal.Title+"》，我想从这一句说起：“"+material.Journal.Caption+"”。";
                case "opening":
                    var context=SemanticLearning.Context(material.Text);
                    return context=="摄影交流"?"下次聊摄影，我想先问：最近有没有一张让你停下来看第二眼的照片？":
                        context=="阅读交流"?"下次聊阅读，我想先问：最近哪本书的第一句话让你愿意继续读？":"下次聊天，我想先问：今天有没有一件你想多说两句的小事？";
                case "clarify":
                    var prior=rows.FirstOrDefault(m=>m.MessageId==work.Practice.PreviousWork);
                    if(prior!=null && prior.Practice.CounterSource!=null){
                        var first=rows.First(m=>m.MessageId==prior.Practice.MaterialId).OwnChoice;
                        var otherChoice=rows.First(m=>m.MessageId==prior.Practice.CounterSource).OwnChoice;
                        return "我曾选《"+first.Options[first.Selected]+"》，另一次选了《"+otherChoice.Options[otherChoice.Selected]+"》。下次比较时，我想先问：我们这次最在意哪个细节？";
                    }
                    return "关于你说的“"+material.Text+"”，下次我想先问：你想先听我的判断，还是先说说你在意的地方？";
                default:return null;
            }
        }

        internal static void EvaluatePage(List<Message> rows,Message work,Message material,DateTime now)
        {
            var page=work.Practice;
            var current=material.OwnChoice;
            var counter=current==null?null:rows.LastOrDefault(m=>m.MessageId!=material.MessageId && m.When<=now && m.OwnChoice!=null &&
                !m.OwnChoice.Revoked && !m.ContextBlocked && MessageScope.EligibleForNewGrowth(m) && m.OwnChoice.Domain==current.Domain &&
                m.OwnChoice.Fingerprint!=current.Fingerprint && current.Options.All(m.OwnChoice.Options.Contains) &&
                current.Options[current.Selected]!=m.OwnChoice.Options[m.OwnChoice.Selected] &&
                rows.Any(s=>s.MessageId==m.OwnChoice.SourceId && MessageScope.EligibleForNewGrowth(s) && SemanticLearning.Motive(s.Text)=="self"));
            page.Assessment=counter==null?"keep":"revise";
            page.Explanation=counter==null?"练习页已写下，先保留这次做法；实际相处中的效果有待观察。":
                "我在另一场比较中选了《"+counter.OwnChoice.Options[counter.OwnChoice.Selected]+"》。两次选择不同，下一页先澄清适用条件。";
            if(counter!=null){
                page.CounterSource=counter.MessageId;
                work.Goal.BasisSources=work.Goal.BasisSources.Concat(new[]{IdentityLedger.OwnReference(counter)}).Distinct().ToArray();
            }
        }

        internal static void Reconcile(List<Message> rows,List<Message> previous,PersonaCard profile)
        {
            if(!rows.Any(m=>m.Practice!=null))return;
            var series=new HashSet<string>(GrowthEngine.Active(rows,profile).Select(r=>r.Series));
            foreach(var item in rows.Where(m=>m.Practice!=null && m.ActivityState!="withdrawn").ToList()){
                if(series.Contains(item.Practice.Series) && Agency.ValidGoal(rows,item))continue;
                var prior=previous.FirstOrDefault(m=>m.MessageId==item.MessageId);
                if(prior==null || prior.Practice.Note!=item.Practice.Note || prior.Practice.Feedback!=item.Practice.Feedback ||
                    (prior.ActivityState!=item.ActivityState && item.ActivityState=="running"))
                    throw new GrowthConflictException("练习依据已经变更，请重新载入。");
                var work=item.Copy();work.ContextBlocked=true;work.ActivityState="withdrawn";work.Revision++;
                work.Goal=item.Goal.Copy();work.Goal.State="withdrawn";rows[rows.IndexOf(item)]=work;
                CloseReceipt(rows,work,"cancelled");
            }
            Agency.Reconcile(rows);
        }
        internal static void CloseReceipt(List<Message> rows,Message work,string outcome)
        {
            var receipt=rows.FirstOrDefault(m=>m.DecisionId!=null && m.DecisionId==work.ActivityRunId && m.DecisionOutcome=="selected");
            if(receipt!=null){var ack=receipt.Copy();ack.DecisionOutcome=outcome;rows[rows.IndexOf(receipt)]=ack;}
        }
    }

    public sealed partial class CompanionSession
    {
        SessionDecision AdvancePractice(DateTime now)
        {
            if(!Card.Deep.Learning.Enabled || FollowUps.Quiet(Messages))return null;
            var direction=DevelopmentDirection.Options(Messages,Card,now).FirstOrDefault();
            if(direction==null)return null;
            var previous=direction.Last;
            if(!direction.NeedsWork){
                if(previous.ActivityState=="done" || DevelopmentDirection.Paused(Messages,previous))return null;
                if(previous.ActivityState=="paused" && !Messages.Any(m=>m.ActivityState=="running")){
                    ResumeActivity(previous.ActivityId);return LifeDecision("PracticeResume","继续上次尚未写完的练习",previous,now);
                }
                if(previous.ActivityState!="running")return null;
                if(interruptedRuns.Contains(previous.ActivityRunId)){
                    PauseActivities("补记上次中断",now);
                    return LifeDecision("Wait","已让开，保留原练习",previous,now);
                }
                var failures=Agency.Experiences(Messages,now).Count(m=>m.Experience.WorkId==previous.MessageId && m.Experience.Outcome=="failed");
                if(failures>=2)return AbandonPractice(previous,"已经有两次写入失败回执，先放下这次练习。",now);
                var appraisal=Agency.Evaluate(Messages,previous,now);
                if(appraisal.RetryAt>now)return null;
                var material=Messages.FirstOrDefault(m=>m.MessageId==previous.Practice.MaterialId);
                if(material==null || !Agency.ValidGoal(Messages,previous))return null;
                string note=DevelopmentDirection.Execute(Messages,previous,material);
                if(note==null)return AbandonPractice(previous,"当前材料没有适用的本地执行器，本次练习结束。",now);
                var next=BeginChange();var work=previous.Copy();work.Practice=previous.Practice.Copy();
                work.Practice.Note=note;work.Practice.Saved=now;work.ActivityState="done";next[next.IndexOf(previous)]=work;
                DevelopmentDirection.CloseReceipt(next,work,"succeeded");
                Agency.Record(next,work,"succeeded","练习页已保存，可在发展方向中查看。用户尚未评价。",now,"experience:"+work.ActivityRunId+":succeeded");
                DevelopmentDirection.EvaluatePage(next,work,material,now);
                work.Goal.NextStep=work.Practice.Assessment=="revise"?"根据另一场选择，下一页先澄清条件":"保留这页练习，等待具体反馈";
                CommitActivityPage(next,work,now);
                return LifeDecision("PracticeSaved",work.Goal.NextStep,work,now);
            }
            if(direction.Material==null || Messages.Any(m=>m.ActivityState=="running" || m.ActivityState=="ready" || m.Journal!=null && m.ActivityState=="paused"))return null;
            var growth=direction.Growth;
            int edition=previous==null?1:previous.Practice.Edition+1;
            var page=new PracticePage{Series=growth.Series,Hypothesis=growth.Id,Field=growth.Field,Executor=direction.Executor,
                MaterialId=direction.Material.MessageId,PreviousWork=previous==null?null:previous.MessageId,Edition=edition};
            var entry=new Message(true,""){When=now,ConsoleEvent=true,Owner="character",Practice=page,ActivityId="practice_"+growth.Series+"_"+edition,
                ActivitySourceId=page.MaterialId,ActivityState="ready",ActivityDescription=direction.Title,ActivitySubject=GrowthEngine.Label(growth.Field)};
            if(DevelopmentDirection.Paused(Messages,entry))return null;
            entry.Goal=Agency.Create(entry,Messages,Card,now);
            entry.Goal.Scope="practice:"+growth.Field;entry.Goal.Motive="想试一试怎样"+GrowthEngine.Label(growth.Field);
            entry.Goal.Basis="来自"+string.Join("、",growth.Contexts)+"的跨日反馈。"+(previous==null?"先用一个具体例子练习。":previous.Practice.Feedback=="revise"?"上一页收到调整意见，这次先澄清需要。":previous.Practice.Explanation);
            var basis=growth.Supports.Select(id=>id+"@input").ToList();
            var materialRow=direction.Material;
            basis.Add(materialRow.OwnChoice!=null?IdentityLedger.OwnReference(materialRow):materialRow.MessageId+"@input");
            if(materialRow.Journal!=null)basis.Add(materialRow.Journal.SourceId+"@input");
            if(previous!=null)basis.Add(previous.MessageId+"@input");
            entry.Goal.BasisSources=basis.Distinct().ToArray();
            var planned=BeginChange();planned.Add(entry);Commit(planned);
            return LifeDecision("PracticePlan",direction.Title,entry,now);
        }

        SessionDecision AbandonPractice(Message previous,string reason,DateTime now)
        {
            var next=BeginChange();var work=previous.Copy();work.Goal=previous.Goal.Copy();work.Practice=previous.Practice.Copy();
            work.ActivityState="abandoned";work.Goal.State="closed";work.Goal.NextStep="本轮停止重试";
            work.Practice.Assessment="stop";work.Practice.Explanation=reason;
            next[next.IndexOf(previous)]=work;DevelopmentDirection.CloseReceipt(next,work,"failed");Commit(next);
            return LifeDecision("PracticeStop",reason,work,now);
        }
        public void ReviewPractice(string id,string feedback)
        {
            lock(gate){
                if(disposed)throw new ObjectDisposedException("CompanionSession");
                if(feedback!="keep" && feedback!="revise" && feedback!="stop")throw new ArgumentException("未知的练习反馈。");
                var old=Messages.FirstOrDefault(m=>m.MessageId==id && m.Practice!=null);
                if(old==null || old.ContextBlocked)throw new InvalidOperationException("这次练习已失效。");
                if(old.Practice.Feedback==feedback)return;
                if(old.ActivityState=="abandoned" || Messages.Last(m=>m.Practice!=null && m.Practice.Series==old.Practice.Series).MessageId!=id)
                    throw new InvalidOperationException("请查看这个方向的最新一次练习。");
                if(old.Practice.Feedback!=null || feedback!="stop" && old.ActivityState!="done")throw new InvalidOperationException("这次练习当前不能接受此反馈。");
                var next=BeginChange();var work=old.Copy();work.Practice=old.Practice.Copy();work.Goal=old.Goal.Copy();next[next.IndexOf(old)]=work;
                var now=DateTime.UtcNow;
                if(feedback=="stop" && old.ActivityState!="done"){
                    DevelopmentDirection.CloseReceipt(next,work,"interrupted");
                    if(old.ActivityState=="running")Agency.Record(next,work,"interrupted","用户停止了这个发展方向。",now,"experience:"+work.ActivityRunId+":interrupted");
                    work.ActivityState="cancelled";work.Goal.State="closed";
                }
                work.Practice.Feedback=feedback;work.Practice.Reviewed=now;
                work.Goal.NextStep=feedback=="keep"?"保留这次做法，结束本轮练习":feedback=="revise" && work.Practice.Edition==1?"换一种问法，先练习澄清":"先放下这个方向";
                Commit(next);
            }
        }
    }
}

