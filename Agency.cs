using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace WhaleChat
{
    [DataContract]
    public sealed class PersonalGoal
    {
        [DataMember] public string Id, Scope, Motive, Purpose, Basis, State, Feeling, Appraisal, NextStep;
        [DataMember] public string[] BasisSources;
        [DataMember] public double ExpectedSuccess;
        [DataMember] public DateTime Created;
        internal PersonalGoal Copy(){return (PersonalGoal)MemberwiseClone();}
    }
    [DataContract]
    public sealed class ActionExperience
    {
        [DataMember] public string Id, GoalId, WorkId, RunId, Scope, Outcome, Fact, Feeling, Lesson;
        [DataMember] public double ExpectedSuccess, Valence;
    }
    public sealed class GoalAppraisal
    {
        public string Feeling, Reason, NextStep;
        public double ExpectedSuccess, Priority;
        public DateTime RetryAt;
    }
    // Bounded, inspectable goal appraisal. These are functional states, not claims of subjective experience.
    public static class Agency
    {
        internal static bool ValidGoal(List<Message> rows,Message work)
        {
            if(work==null || !ScopePolicy.IsCompanion(work))return false;rows=ScopePolicy.Companion(rows);

            if(work==null || work.Goal==null || work.ContextBlocked || work.Goal.State=="withdrawn")return false;
            var source=rows.FirstOrDefault(m=>m.MessageId==work.ActivitySourceId);
            return source!=null && !source.ContextBlocked && source.MemoryTier!="removed" && source.WishState!="cancelled" &&
                (work.Journal==null || PhotoJournal.Valid(rows,work.Journal)) &&
                (work.Goal.BasisSources??new string[0]).All(r=>IdentityLedger.ReferenceUsable(r,rows));
        }
        public static List<Message> Goals(List<Message> rows){return rows.Where(m=>ValidGoal(rows,m)).ToList();}
        public static List<Message> Experiences(List<Message> rows,DateTime now)
        {
            rows=ScopePolicy.Companion(rows);

            return rows.Where(m=>m.Experience!=null && !m.ContextBlocked && m.When<=now &&
                ValidGoal(rows,rows.FirstOrDefault(w=>w.MessageId==m.Experience.WorkId)))
                .GroupBy(m=>m.Experience.Id).Select(g=>g.First()).OrderBy(m=>m.When).ToList();
        }
        internal static PersonalGoal Create(Message work,List<Message> rows,PersonaCard card,DateTime now)
        {
            var source=rows.First(m=>m.MessageId==work.ActivitySourceId);
            var refs=new List<string>{source.MessageId+"@input"};
            bool journal=work.Journal!=null;
            string basis=journal?"可用活动是保存照片手记；这是初始活动动机，不代表已经形成摄影偏爱。":"宿主登记了真实可执行事项；这是待办目标，不等于我的审美偏好。";
            if(journal)basis+=" 当时的自我设定："+card.Self;
            var own=OwnTaste.Build(rows,now).FirstOrDefault(s=>s.Subject==work.ActivitySubject && s.Strength>0 && s.Stage!="休眠" && s.Stage!="已淡去");
            if(own!=null){basis="过去独立比较中，我曾偏向《"+own.Subject+"》；这次想把选择落实成结果。";refs.AddRange(own.Support.Select(IdentityLedger.Reference));}
            if(journal && work.Journal.EvidenceId!=null){var e=rows.FirstOrDefault(m=>m.OwnChoice!=null && m.OwnChoice.Id==work.Journal.EvidenceId);if(e!=null)refs.Add(IdentityLedger.Reference(e));}
            return new PersonalGoal{Id="goal_"+work.ActivityId,Scope=journal?"photo-journal":"activity:"+(work.ActivitySubject??work.ActivityDescription),
                Motive=journal?"保留值得回看的片刻":"完成有来源的事项",Purpose=work.ActivityDescription,Basis=basis,
                BasisSources=refs.Distinct().ToArray(),State="open",Feeling="期待",Appraisal="有可用材料，还没有完成结果。",NextStep="评估后开始",ExpectedSuccess=.5,Created=now};
        }
        public static GoalAppraisal Evaluate(List<Message> rows,Message work,DateTime now)
        {
            string scope=work.Goal==null?(work.Journal!=null?"photo-journal":"activity:"+(work.ActivitySubject??work.ActivityDescription)):work.Goal.Scope;
            var history=Experiences(rows,now).Where(m=>m.Experience.Scope==scope && now-m.When<TimeSpan.FromDays(30) &&
                (m.Experience.Outcome=="succeeded" || m.Experience.Outcome=="failed")).TakeLastCompat(8).ToList();
            double expected=(2.0+history.Count(m=>m.Experience.Outcome=="succeeded"))/(4+history.Count);
            var failures=Experiences(rows,now).Where(m=>m.Experience.WorkId==work.MessageId && m.Experience.Outcome!="interrupted").Reverse().TakeWhile(m=>m.Experience.Outcome=="failed").ToList();
            DateTime retry=failures.Count==0?default(DateTime):failures[0].When.AddSeconds(failures.Count>=2?300:30);
            string feeling=retry>now?"受挫，先缓一缓":history.Count==0?"期待":history.Last().Experience.Outcome=="failed"?"谨慎":"踏实";
            string reason=history.Count==0?"还没有同类行动结果，先小步尝试。":"参考最近 "+history.Count+" 次同类行动的真实回执；这只影响做事把握，不改变审美或对用户的评价。";
            return new GoalAppraisal{Feeling=feeling,ExpectedSuccess=expected,Priority=(expected-.5)*24,
                RetryAt=retry,Reason=reason,NextStep=retry>now?"暂缓重试，保留原目标与草稿":work.Journal!=null && work.Journal.State=="draft"?"继续保存已有草稿":work.ActivityState=="paused"?"接着未完成的步骤":"继续这件事"};
        }
        internal static void Select(List<Message> rows,Message work,PersonaCard card,DateTime now)
        {
            work.Goal=work.Goal==null?Create(work,rows,card,now):work.Goal.Copy();
            var appraisal=Evaluate(rows,work,now);work.Goal.State="active";work.Goal.Feeling=appraisal.Feeling;
            work.Goal.ExpectedSuccess=appraisal.ExpectedSuccess;work.Goal.Appraisal=appraisal.Reason;work.Goal.NextStep=appraisal.NextStep;
        }
        internal static void Record(List<Message> rows,Message work,string outcome,string fact,DateTime now,string eventId)
        {
            if(work.Goal==null || !ValidGoal(rows,work) || rows.Any(m=>m.Experience!=null && m.Experience.Id==eventId))return;
            var goal=work.Goal.Copy();work.Goal=goal;
            goal.State=outcome=="succeeded"?"fulfilled":outcome=="interrupted"?"paused":"open";
            goal.Feeling=outcome=="succeeded"?"满足":outcome=="failed"?"受挫":"平静";
            goal.Appraisal=fact;
            goal.NextStep=outcome=="succeeded"?"保留实际成果，合适时再分享":outcome=="failed"?"结果尚未完成，先检查条件再重试":"等用户空闲后继续，不把打断当成失败";
            string lesson=outcome=="succeeded"?"这次方法完成了目标，可作为同类行动的把握依据；没有证明作品质量或新的喜好。":outcome=="failed"?"这次执行没有完成目标；降低同类行动的把握，连续失败时延长等待，不归咎于用户。":"只是让开当前交互；不降低做事把握，不改变关系。";
            rows.Add(new Message(true,""){ConsoleEvent=true,Owner="character",When=now,Experience=new ActionExperience{
                Id=eventId,GoalId=goal.Id,WorkId=work.MessageId,RunId=work.ActivityRunId,Scope=goal.Scope,Outcome=outcome,
                Fact=fact,Feeling=goal.Feeling,ExpectedSuccess=goal.ExpectedSuccess,Valence=outcome=="succeeded"?.8:outcome=="failed"?-.9:0,Lesson=lesson},SourceIds=new[]{work.MessageId,work.ActivitySourceId}});
        }
        public static double MoodEffect(List<Message> rows,DateTime now)
        {
            return Math.Max(-2,Math.Min(2,Experiences(rows,now).Where(m=>m.Experience.Valence!=0).TakeLastCompat(8)
                .Sum(m=>m.Experience.Valence*Math.Pow(.5,Math.Max(0,(now-m.When).TotalHours)/8))));
        }
        internal static bool DeferSharing(List<Message> rows,DateTime now)
        {
            rows=ScopePolicy.Companion(rows);

            var latest=rows.LastOrDefault(m=>m.Mine && !m.ConsoleEvent && !m.ContextBlocked && m.Scene!=null && m.When<=now);
            return latest!=null && (latest.Scene=="concern" || latest.Scene=="misunderstood") && now-latest.When<TimeSpan.FromMinutes(15);
        }
        internal static void Reconcile(List<Message> rows)
        {
            for(int i=0;i<rows.Count;i++)if(rows[i].Goal!=null && rows[i].Goal.State!="withdrawn" && !ValidGoal(rows,rows[i])) {
                var copy=rows[i].Copy();copy.Goal=copy.Goal.Copy();copy.Goal.State="withdrawn";copy.ContextBlocked=true;copy.Revision++;rows[i]=copy;
            }
            for(int i=0;i<rows.Count;i++)if(rows[i].Experience!=null && !rows[i].ContextBlocked && !ValidGoal(rows,rows.FirstOrDefault(w=>w.MessageId==rows[i].Experience.WorkId))) {
                var copy=rows[i].Copy();copy.ContextBlocked=true;copy.Revision++;rows[i]=copy;
            }
        }
        public static string Describe(List<Message> rows,Message work,DateTime now)
        {
            if(!ValidGoal(rows,work))return "这个目标的依据已撤回。";
            var goal=work.Goal;var appraisal=Evaluate(rows,work,now);
            string status=goal.State=="fulfilled"?"已完成":goal.State=="paused"?"暂时停下":"尚未完成";
            var outcome=Experiences(rows,now).LastOrDefault(m=>m.Experience.WorkId==work.MessageId);
            return "在意的事："+goal.Motive+"。目标："+goal.Purpose+"（"+status+"）。\n依据："+goal.Basis+
                "\n当时的判断与感受："+goal.Feeling+"；"+goal.Appraisal+
                (outcome==null?"\n还没有完成回执，不把计划当成经历。":"\n实际结果："+outcome.Experience.Fact+"\n留下的认识："+outcome.Experience.Lesson)+
                "\n下一步："+(goal.State=="fulfilled"?goal.NextStep:appraisal.NextStep)+"。\n现在的做事判断："+appraisal.Feeling+"；"+appraisal.Reason;
        }
        static List<Message> ContextGoals(List<Message> rows,DateTime now){return Goals(rows).Where(m=>m.When<=now).OrderByDescending(m=>m.Goal.State!="fulfilled").ThenByDescending(m=>m.When).Take(3).ToList();}
        internal static IEnumerable<string> ContextSources(List<Message> rows,DateTime now)
        {
            var goals=ContextGoals(rows,now);
            var experiences=Experiences(rows,now);
            return goals.Concat(goals.SelectMany(g=>experiences.Where(m=>m.Experience.Scope==g.Goal.Scope && now-m.When<TimeSpan.FromDays(30)).TakeLastCompat(8)))
                .Concat(goals.SelectMany(g=>experiences.Where(m=>m.Experience.WorkId==g.MessageId).TakeLastCompat(1)))
                .Select(IdentityLedger.Reference).Distinct();
        }
        public static string Context(List<Message> rows,DateTime now)
        {
            var goals=ContextGoals(rows,now);
            return goals.Count==0?"":"\n个人目标与行动经历（只描述已确认的结果；功能性情绪不代表主观体验证据）：\n"+string.Join("\n",goals.Select(m=>Describe(rows,m,now)));
        }
        internal static string Respond(string text,List<Message> rows,DateTime now)
        {
            if(!new[]{"你为什么想做","你为什么做这件事","你现在在乎什么","这次经历改变了什么","你接下来打算","你的目标"}.Any(text.Contains))return null;
            var work=Goals(rows).OrderByDescending(m=>m.Goal.State!="fulfilled").ThenByDescending(m=>m.When).FirstOrDefault();
            return work==null?"我还没有形成有材料、能执行的个人目标；先不把想象说成已经经历过的事。":Describe(rows,work,now);
        }
        internal static IEnumerable<T> TakeLastCompat<T>(this IEnumerable<T> source,int count){var list=source.ToList();return list.Skip(Math.Max(0,list.Count-count));}
    }
}
