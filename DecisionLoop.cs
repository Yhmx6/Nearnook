using System;
using System.Collections.Generic;
using System.Linq;

namespace WhaleChat
{
    // A client reports facts about attention; it never chooses a proactive action.
    public sealed class AttentionSnapshot
    {
        public bool Loaded=true, Readable=true, ChatVisible=true, Foreground=true;
        public bool Closed, Composing, HasDraft, HasPhotos, RequestActive, ConnectionActive, SavePending, Searching;
        internal string Blocker {
            get {
                if(Closed || !Loaded || !Readable)return "客户端尚未就绪";
                if(Composing)return "正在输入法组词";
                if(HasDraft || HasPhotos)return "正在准备发言或照片";
                if(RequestActive || ConnectionActive)return "正在等待当前请求";
                if(SavePending)return "上一轮尚未保存";
                if(!ChatVisible || Searching)return "当前不在聊天页";
                return null;
            }
        }
        internal string Signature {get{return string.Join("|",new[]{Loaded,Readable,ChatVisible,Foreground,Closed,Composing,HasDraft,HasPhotos,RequestActive,ConnectionActive,SavePending,Searching});}}
    }
    public sealed class DecisionCandidate
    {
        public string Kind, SourceId, Reason;
        public double Score;
    }
    public sealed class SessionDecision
    {
        public string Kind, Reason, ActionId, SourceId, Outcome, Error;
        public DateTime When, NextEvaluation;
        public bool Changed;
        public List<DecisionCandidate> Candidates=new List<DecisionCandidate>();
        internal SessionDecision Copy() {var copy=(SessionDecision)MemberwiseClone();copy.Candidates=Candidates.Select(c=>new DecisionCandidate{Kind=c.Kind,SourceId=c.SourceId,Reason=c.Reason,Score=c.Score}).ToList();return copy;}
        internal SessionDecision Repeated() {var copy=Copy();copy.Changed=false;return copy;}
        public string Summary {
            get {
                string label=Kind=="Respond"?"回应":Kind=="ContinueWork"?"继续活动":Kind=="FollowUp"?"约定回访":Kind=="Share"?"分享心愿":Kind=="Expire"?"收尾过期约定":Kind=="Cancel"?"已打断":Kind=="Wait"?"等待":Kind=="Reflection"?"回顾经历":Kind!=null && Kind.StartsWith("Journal")?"照片手记":"保持安静";
                if(Kind!=null && Kind.StartsWith("Practice"))label="自我练习";
                return label+" · "+Reason+(Outcome=="selected"?"；已选中，等待执行回执":"");
            }
        }
    }
    // Pure local eligibility and priority rules. No model or UI dependency.
    internal static class DecisionLoop
    {
        internal static SessionDecision Choose(List<Message> rows,DateTime now,AttentionSnapshot attention,
            DateTime lastInteraction,DateTime nextShare,DateTime retryAfter,bool responding)
        {
            rows=ScopePolicy.Companion(rows);

            var result=new SessionDecision{Kind="Silence",Reason="没有到期约定或可执行的新事项",When=now,NextEvaluation=now.AddMinutes(1)};
            string blocker=attention.Blocker;
            if(responding)blocker="优先完成用户当前发言";
            if(blocker!=null) {result.Kind="Wait";result.Reason=blocker;result.NextEvaluation=now.AddSeconds(2);return result;}
            if(now<retryAfter) {result.Kind="Wait";result.Reason="保存失败后的重试间隔";result.NextEvaluation=retryAfter;return result;}
            bool quiet=FollowUps.Quiet(rows);
            var due=FollowUps.Pending(rows);
            if(due!=null) {
                DateTime time=due.FollowUpDue.Value.ToUniversalTime();
                if(now-time>=TimeSpan.FromDays(1))result.Candidates.Add(new DecisionCandidate{Kind="Expire",SourceId=due.MessageId,Score=400,Reason="约定已超过一天，只标记过期，不补发"});
                else if(now>=time && !quiet)result.Candidates.Add(new DecisionCandidate{Kind="FollowUp",SourceId=due.MessageId,Score=300,Reason="用户明确约定已到期"});
                else if(time>now && time<result.NextEvaluation)result.NextEvaluation=time;
            }
            bool privateAllowed=!rows.Any(m=>m.ActivityState=="running");
            foreach(var work in rows.Where(m=>m.ActivityState=="ready" && privateAllowed)) {
                if(work.Journal!=null && (PhotoJournal.Paused(rows) || PhotoJournal.TopicPaused(rows) || PhotoJournal.Held(rows,work.Journal,now)))continue;
                if(work.Practice!=null && (now-lastInteraction<TimeSpan.FromMinutes(3) || DevelopmentDirection.Paused(rows,work)))continue;
                var source=rows.FirstOrDefault(m=>m.MessageId==work.ActivitySourceId);
                if(source==null || source.ContextBlocked || source.WishState=="paused" || source.WishState=="cancelled" || source.MemoryTier=="removed")continue;
                if(work.ActivityDue.HasValue && work.ActivityDue.Value<now)continue;
                if(quiet && !work.ActivityQuietAllowed)continue;
                if(work.Goal!=null && !Agency.ValidGoal(rows,work))continue;
                var appraisal=Agency.Evaluate(rows,work,now);
                if(appraisal.RetryAt>now){result.Kind="Wait";result.Reason=appraisal.Feeling+"；"+appraisal.NextStep;result.NextEvaluation=appraisal.RetryAt;continue;}
                var matches=OwnTaste.Build(rows,now).Where(s=>s.Subject==work.ActivitySubject && s.Stage!="休眠" && s.Stage!="已淡去").ToList();
                var own=matches.Count==1?matches[0]:null;
                double affinity=own==null?0:own.Strength*own.Confidence;
                double urgency=work.ActivityDue.HasValue?Math.Max(0,20-Math.Max(0,(work.ActivityDue.Value-now).TotalHours)):0;
                result.Candidates.Add(new DecisionCandidate{Kind="ContinueWork",SourceId=work.MessageId,Score=200+urgency+affinity*10+appraisal.Priority,
                    Reason="活动已登记且来源有效，优先续做"+(work.ActivityDue.HasValue?"；期限 "+work.ActivityDue.Value.ToLocalTime().ToString("M月d日 HH:mm"):"")+
                        (own!=null?"；对「"+own.Subject+"」的自身态度是"+own.Direction:"；尚无对应的自身喜恶证据")+"；"+appraisal.Feeling+"，"+appraisal.Reason});
            }
            if(!quiet && attention.Foreground && now>=nextShare && now-lastInteraction>=TimeSpan.FromMinutes(3)) {
                var preview=new List<Message>(rows);
                if(CompanionWishes.Share(preview,now)) {
                    var added=preview.Last();
                    var source=rows.LastOrDefault(m=>m.WishTopic!=null && CompanionWishes.Key(m)==added.WishFocus && m.WishState=="open");
                    if(source!=null)result.Candidates.Add(new DecisionCandidate{Kind="Share",SourceId=source.MessageId,Score=100,Reason="有来源的心愿已可分享，用户已空闲三分钟"});
                }
            }
            var selected=result.Candidates.OrderByDescending(c=>c.Score).ThenBy(c=>c.SourceId,StringComparer.Ordinal).FirstOrDefault();
            if(selected!=null) {result.Kind=selected.Kind;result.SourceId=selected.SourceId;result.Reason=selected.Reason;result.NextEvaluation=now.AddSeconds(2);return result;}
            if(quiet) {result.Kind="Wait";result.Reason="安静模式，不主动发言";}
            else if(!attention.Foreground) {result.Kind="Wait";result.Reason="聊天不在前台，暂缓空闲分享";}
            else if(now-lastInteraction<TimeSpan.FromMinutes(3)) {result.Kind="Wait";result.Reason="刚有交互，等待三分钟空闲";result.NextEvaluation=lastInteraction.AddMinutes(3);}
            else if(rows.Any(m=>m.ActivityState=="running")) {result.Kind="Wait";result.Reason="活动已选中，等待执行回执";}
            else if(now<nextShare) {result.Kind="Wait";result.Reason="刚主动说过一次，暂缓新的分享";result.NextEvaluation=nextShare;}
            else if(rows.Any(m=>m.ActivityState=="ready" && m.ActivityDue.HasValue && m.ActivityDue.Value<now))result.Reason="登记活动已过期，不执行过期动作";
            else if(CompanionWishes.Records(rows).Any(m=>m.WishState=="paused"))result.Reason="相关话题已暂停，没有其他可执行事项";
            return result;
        }
    }
}
