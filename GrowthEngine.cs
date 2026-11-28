using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    [DataContract]
    public sealed class GrowthRevision
    {
        [DataMember] public string Id, Parent, Series, Profile, Field, Stage, Reason, Day, Zone;
        [DataMember(EmitDefaultValue=false)] public string Origin;
        [DataMember] public string[] Supports, Contexts;
        [DataMember] public double Before, After;
        [DataMember] public string EffectId, FeedbackId, CounterContext;
    }

    internal sealed class GrowthConflictException : InvalidOperationException
    {
        public GrowthConflictException(string message):base(message){}
    }

    public sealed class GrowthAction
    {
        public string Series, Reply, Source;
        public OwnTaste.Choice Compared;
    }

    public static class GrowthEngine
    {
        internal static IEnumerable<GrowthRevision> History(IEnumerable<Message> rows)
        {
            return rows.Where(m=>m.Growth!=null).Select(m=>m.Growth);
        }
        static bool Open(GrowthRevision r){return r.Stage=="trial" || r.Stage=="adopted";}
        static IEnumerable<GrowthRevision> Latest(List<Message> rows)
        {
            return History(rows).GroupBy(r=>r.Series).Select(g=>g.Last());
        }
        static string Day(DateTime utc,TimeZoneInfo zone)
        {
            return TimeZoneInfo.ConvertTimeFromUtc(utc.ToUniversalTime(),zone).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        }
        static DateTime Date(string day){return DateTime.ParseExact(day,"yyyy-MM-dd",CultureInfo.InvariantCulture);}
        static HashSet<string> Sources(List<Message> rows,PersonaCard profile)
        {
            var excluded=new HashSet<string>(rows.Where(m=>m.GrowthCommand=="exclude").Select(m=>m.GrowthTarget));
            return new HashSet<string>(SemanticLearning.Current(rows,profile).Select(p=>p.SourceId).Where(id=>!excluded.Contains(id)));
        }
        static bool Valid(GrowthRevision r,PersonaCard profile,HashSet<string> sources,List<Message> rows)
        {
            if(!Open(r) || !profile.Deep.Learning.Enabled || r.Profile!=profile.ProfileRevisionId ||
                profile.Deep.Learning.LockedDimensions.Contains(r.Field) || !r.Supports.All(sources.Contains))return false;
            if(r.Stage=="adopted")return rows.Any(m=>m.MessageId==r.EffectId && !m.ContextBlocked && m.GrowthUse==r.Series)
                && rows.Any(m=>m.MessageId==r.FeedbackId && !m.ContextBlocked && m.GrowthCommand=="approve");
            return true;
        }
        public static List<GrowthRevision> Active(List<Message> rows,PersonaCard profile)
        {
            if(!profile.Deep.Learning.Enabled || !rows.Any(m=>m.Growth!=null))return new List<GrowthRevision>();
            var sources=Sources(rows,profile);
            return Latest(rows).Where(r=>Valid(r,profile,sources,rows)).ToList();
        }
        static string Id(string prefix){return prefix+"_"+Guid.NewGuid().ToString("N");}
        static void Append(List<Message> rows,GrowthRevision r,DateTime utc)
        {
            r.Id=Id("growth");var parent=History(rows).LastOrDefault();r.Parent=parent==null?null:parent.Id;
            rows.Add(new Message(false,""){ConsoleEvent=true,Owner="character",When=utc,Growth=r});
        }
        static GrowthRevision Change(GrowthRevision old,string stage,string reason,string day)
        {
            var r=Roleplay.Copy(old);r.Stage=stage;r.Reason=reason;r.Day=day;return r;
        }
        internal static void ValidatePrior(List<Message> previous,List<Message> candidate)
        {
            var old=previous.ToDictionary(m=>m.MessageId);
            foreach(var m in candidate){
                Message p;
                if(!old.TryGetValue(m.MessageId,out p)){
                    if(m.Growth!=null)throw new InvalidDataException("成长修订必须由学习引擎提交。");
                    if(m.GrowthCommand!=null && (!m.Mine || !m.ConsoleEvent || m.Scope!="companion" ||
                        !new[]{"exclude","undo","approve","reject"}.Contains(m.GrowthCommand)))throw new InvalidDataException("成长操作无效。");
                    continue;
                }
                if(p.GrowthUse!=m.GrowthUse || p.GrowthTarget!=m.GrowthTarget || p.GrowthCommand!=m.GrowthCommand || p.GrowthProfile!=m.GrowthProfile || p.GrowthCorrection!=m.GrowthCorrection ||
                    ((p.Growth!=null || m.Growth!=null) && Roleplay.Json(p.Growth)!=Roleplay.Json(m.Growth)))
                    throw new InvalidDataException("历史成长记录不可改写。");
            }
        }
        // Called after message revisions have settled, before the single atomic file replacement.
        internal static void Advance(List<Message> rows,List<Message> previous,PersonaCard profile,DateTime utc)
        {
            var oldIds=new HashSet<string>(previous.Select(m=>m.MessageId));
            var fresh=rows.Where(m=>!oldIds.Contains(m.MessageId)).ToList();
            if(fresh.Any(m=>m.GrowthCommand!=null && m.GrowthProfile!=profile.ProfileRevisionId))
                throw new InvalidOperationException("设定已改变，请重新载入成长操作。");
            var history=History(rows).ToList();
            var zone=history.Count==0?TimeZoneInfo.Local:TimeZoneInfo.FindSystemTimeZoneById(history[0].Zone);
            string day=Day(utc,zone);
            var sources=Sources(rows,profile);
            foreach(var command in fresh.Where(m=>m.GrowthCommand!=null)){
                var active=Active(previous,profile);
                bool valid=command.GrowthCommand=="exclude" && Sources(previous,profile).Contains(command.GrowthTarget)
                    || (command.GrowthCommand=="undo" || command.GrowthCommand=="reject") && active.Any(r=>r.Series==command.GrowthTarget
                        && (command.GrowthCommand!="reject" || previous.Any(m=>m.GrowthUse==r.Series && !m.ContextBlocked)))
                    || command.GrowthCommand=="approve" && previous.Any(m=>m.MessageId==command.GrowthTarget && !m.ContextBlocked
                        && active.Any(r=>r.Series==m.GrowthUse && r.Stage=="trial"));
                if(!valid)throw new InvalidOperationException("此操作的依据或试行已失效，请重新载入。");
            }
            foreach(var use in fresh.Where(m=>m.GrowthUse!=null)){
                int index=rows.IndexOf(use);
                var input=index>0?rows[index-1]:null;
                var expected=input!=null && input.Mine && !oldIds.Contains(input.MessageId)?Decide(previous,profile,input):null;
                if(expected==null || expected.Series!=use.GrowthUse || expected.Reply!=use.Text || use.Mine || use.Scope!="companion" || use.ConsoleEvent)
                    throw new GrowthConflictException("学习依据已变更，请重新发送。");
            }
            var open=Latest(rows).Where(Open).ToList();
            var unwind=new HashSet<string>();
            foreach(var field in open.GroupBy(r=>r.Field)){
                bool invalid=false;
                foreach(var item in field.OrderBy(r=>History(rows).First(x=>x.Series==r.Series).Day,StringComparer.Ordinal)){
                    invalid |= !Valid(item,profile,sources,rows) || fresh.Any(m=>m.GrowthTarget==item.Series && (m.GrowthCommand=="undo" || m.GrowthCommand=="reject"));
                    if(invalid)unwind.Add(item.Series);
                }
            }
            foreach(var r in open.Where(item=>unwind.Contains(item.Series)).OrderByDescending(item=>item.Before)){
                var correction=fresh.LastOrDefault(m=>m.GrowthTarget==r.Series && (m.GrowthCommand=="undo" || m.GrowthCommand=="reject"));
                // Later changes on the same dimension depend on the earlier baseline.
                var stage=correction!=null && correction.GrowthCommand=="reject"?"rejected":"withdrawn";
                var revision=Change(r,stage,correction==null?"依据已排除、来源失效或设定改版":stage=="rejected"?"用户反馈此次表现不合适":"用户恢复该次变化之前的表现",day);
                revision.Before=r.After;revision.After=r.Before;
                if(correction!=null){
                    revision.FeedbackId=correction.MessageId;
                    var effect=rows.LastOrDefault(m=>m.GrowthUse==r.Series && !m.ContextBlocked);
                    if(effect!=null){
                        revision.EffectId=effect.MessageId;
                        int index=rows.IndexOf(effect);
                        if(stage=="rejected" && index>0)revision.CounterContext=SemanticLearning.Context(rows[index-1].Text);
                    }
                }
                Append(rows,revision,utc);
            }
            var policy=profile.Deep.Learning;
            if(!policy.Enabled || !fresh.Any(m=>m.Reading!=null && m.Reading.InfluenceProfile!=null || m.Proposal!=null || m.GrowthCommand=="approve" || (!m.ConsoleEvent && m.Mine && m.Scope=="companion")))return;
            var role=Roleplay.Current(rows);
            if(role!=null && role.Status!="ended")return;
            if(history.Any(r=>String.CompareOrdinal(r.Day,day)>0))return;
            var batches=history.Where(r=>r.Stage=="trial" || r.Stage=="adopted").ToList();
            if(batches.Any(r=>r.Day==day))return;
            int remaining=2;
            foreach(var r in Latest(rows).Where(r=>r.Stage=="trial" && Valid(r,profile,sources,rows)).ToList()){
                var proof=rows.LastOrDefault(m=>m.GrowthUse==r.Series && !m.ContextBlocked);
                if(proof==null)continue;
                var feedback=rows.LastOrDefault(m=>m.GrowthCommand=="approve" && m.GrowthTarget==proof.MessageId && !m.ContextBlocked);
                if(feedback==null)continue;
                var adopted=Change(r,"adopted","已试行，用户确认这次具体选择适合平时相处",day);
                adopted.EffectId=proof.MessageId;adopted.FeedbackId=feedback.MessageId;
                Append(rows,adopted,utc);if(--remaining==0)return;
            }
            var used=new HashSet<string>(history.SelectMany(r=>r.Supports));
            var eligible=SemanticLearning.Current(rows,profile).Where(p=>LearningPolicy.Dimensions.Contains(p.Field) &&
                sources.Contains(p.SourceId) && !used.Contains(p.SourceId)).ToList();
            var messages=rows.ToDictionary(m=>m.MessageId);
            var weekStart=Date(day).AddDays(-6);
            double weekly=history.Where(r=>r.Stage=="trial" && Date(r.Day)>=weekStart).Sum(r=>Math.Abs(r.After-r.Before));
            foreach(var group in eligible.GroupBy(p=>p.Field).OrderBy(g=>g.Key,StringComparer.Ordinal)){
                if(Latest(rows).Any(r=>r.Field==group.Key && r.Stage=="trial"))continue;
                if(History(rows).Any(r=>r.Field==group.Key && (r.Stage=="trial" || r.Stage=="adopted") && Date(r.Day)>=weekStart))continue;
                var counters=CounterContexts(history,group.Key,profile);
                var items=group.Where(p=>messages[p.SourceId].When<=utc && !counters.Contains(p.Condition))
                    .GroupBy(p=>p.Origin==ReadingTaste.Origin).OrderBy(g=>g.Key)
                    .Select(g=>g.ToList()).FirstOrDefault(g=>g.Count>=policy.MinEvidence &&
                        g.Select(p=>Day(messages[p.SourceId].When,zone)).Distinct().Count()>=policy.MinDays &&
                        g.Select(p=>p.Condition).Distinct().Count()>=policy.MinContexts);
                if(items==null)continue;
                bool fromBooks=items[0].Origin==ReadingTaste.Origin;
                double before=Active(rows,profile).Where(r=>r.Field==group.Key).Sum(r=>r.After-r.Before);
                double step=Math.Round(Math.Min(policy.SingleStep,Math.Min(policy.WeeklyLimit-weekly,policy.BaselineLimit-before)),8);
                if(step<=0)continue;
                Append(rows,new GrowthRevision{Series=Id("trial"),Profile=profile.ProfileRevisionId,Field=group.Key,Stage="trial",Before=before,
                    After=Math.Round(before+step,8),Day=day,Zone=zone.Id,Supports=items.Select(p=>p.SourceId).ToArray(),
                    Contexts=items.Select(p=>p.Condition).Distinct().ToArray(),Origin=fromBooks?ReadingTaste.Origin:null,Reason=fromBooks?"在不同作品里重读开篇、修订判断；试着在日常交流中也给另一种解释留余地":"独立反馈达到跨日、跨情境门槛，等待一次适用的真实对话"},utc);
                weekly+=step;if(--remaining==0)break;
            }
        }

        static HashSet<string> CounterContexts(List<GrowthRevision> history,string field,PersonaCard profile)
        {
            return new HashSet<string>(history.Where(r=>r.Profile==profile.ProfileRevisionId && r.Field==field && r.Stage=="rejected")
                .Select(r=>r.CounterContext).Where(c=>c!=null));
        }
        internal static IEnumerable<string> Pending(List<Message> rows,PersonaCard profile,DateTime utc)
        {
            var history=History(rows).ToList();
            var zone=history.Count==0?TimeZoneInfo.Local:TimeZoneInfo.FindSystemTimeZoneById(history[0].Zone);
            var used=new HashSet<string>(history.SelectMany(r=>r.Supports));
            var sources=Sources(rows,profile);
            var messages=rows.ToDictionary(m=>m.MessageId);
            var policy=profile.Deep.Learning;
            foreach(var group in SemanticLearning.Current(rows,profile).Where(p=>LearningPolicy.Dimensions.Contains(p.Field)
                && sources.Contains(p.SourceId) && !used.Contains(p.SourceId) && messages[p.SourceId].When<=utc).GroupBy(p=>new {p.Field,Reading=p.Origin==ReadingTaste.Origin})){
                var counters=CounterContexts(history,group.Key.Field,profile);
                var items=group.Where(p=>!counters.Contains(p.Condition)).ToList();
                if(group.Count()!=items.Count())
                    yield return Label(group.Key.Field)+" · 已暂缓此前被否决的情境："+string.Join("、",counters);
                if(items.Count==0)continue;
                int days=items.Select(p=>Day(messages[p.SourceId].When,zone)).Distinct().Count();
                int contexts=items.Select(p=>p.Condition).Distinct().Count();
                bool eligible=items.Count>=policy.MinEvidence && days>=policy.MinDays && contexts>=policy.MinContexts;
                string state=!eligible?"观察中":!policy.Enabled?"已达门槛，学习已暂停":
                    Latest(rows).Any(r=>r.Field==group.Key.Field && r.Stage=="trial")?"已达门槛，等待此前试行结果":"已达门槛，等待可用整理额度";
                yield return Label(group.Key.Field)+" · "+state+"（"+items.Count+(group.Key.Reading?" 篇重读记录，":" 条反馈，")+days+" 天，"+contexts+" 个情境）";
            }
        }

        // Only explicit invitations in supported contexts can exercise the trial.
        public static GrowthAction Decide(List<Message> rows,PersonaCard profile,Message input)
        {
            if(input.Scope!="companion" || !profile.Deep.Learning.Enabled || !MessageScope.EligibleForNewGrowth(input))return null;
            var role=Roleplay.Current(rows);
            if(role!=null && role.Status!="ended" || MixedIntent.Read(input.Text)!=null)return null;
            string text=input.Text.Trim().TrimEnd('？','?','。');
            if(SemanticLearning.Motive(text)!="self" || Regex.IsMatch(text,"别给|不要|不用建议|不想|不需要|不希望|拒绝|如果|假设|转述|台词|听说|朋友说|他说|她说|[“「]"))return null;
            string context=SemanticLearning.Context(text);
            bool bookRequest=Regex.IsMatch(text,"(?:读|看|选|推荐)哪(?:一)?本");
            bool startingOut=Regex.IsMatch(text,"怎么入手|从哪里开始|(?:先|开始|入门).{0,5}(?:拍|读|看).{0,4}(?:什么|哪)|(?:新手|刚学|初学).{0,10}(?:怎么|如何)");
            bool invitation=Regex.IsMatch(text,"你建议|给我一个建议|帮我挑|你觉得|你推荐|教教我|给点建议") || bookRequest;
            foreach(var r in Active(rows,profile).OrderByDescending(x=>x.Stage=="trial")){
                bool readingInfluence=r.Origin==ReadingTaste.Origin;
                if(!readingInfluence && !r.Contexts.Contains(context))continue;
                string today=Day(input.When,TimeZoneInfo.FindSystemTimeZoneById(r.Zone));
                if(String.CompareOrdinal(today,r.Day)<0 || rows.Any(m=>m.GrowthUse==r.Series &&
                    (r.Stage=="trial" && !m.ContextBlocked || Day(m.When,TimeZoneInfo.FindSystemTimeZoneById(r.Zone))==today)))continue;
                var action=new GrowthAction{Series=r.Series};
                if(readingInfluence){
                    if(CounterContexts(History(rows).ToList(),r.Field,profile).Contains(context))continue;
                    if(Regex.IsMatch(text,"没回|没理|没接|不理我|回得.{0,3}慢") && Regex.IsMatch(text,"是不是|会不会|你怎么看|你觉得|什么意思"))
                        action.Reply="只凭这一次还难猜。对方平时也是这个回复节奏吗？我想先听听你们上一次聊到了哪儿。";
                    else if(Regex.IsMatch(text,"换个角度|还有别的解释|有没有另一种可能") && Regex.IsMatch(text,"怎么看|想听|你觉得|能不能|这件事"))
                        action.Reply="我想换个位置看这件事。你亲眼见到了哪一部分，又有哪一部分是后来猜的？";
                    if(action.Reply!=null)return action;
                    continue;
                }
                if(r.Field=="draft-sharing" && !PhotoJournal.Paused(rows) && !PhotoJournal.TopicPaused(rows) && Regex.IsMatch(text,@"(?:想看|可以看|让我看|能看).{0,16}(?:草稿|半成品|未完成的题注)|^有(?:你的)?(?:摄影|照片)?草稿(?:吗)?$")){
                    var draft=PhotoJournal.Pages(rows).FirstOrDefault(m=>m.Journal.State=="draft" && !string.IsNullOrEmpty(m.Journal.Caption));
                    if(draft!=null){action.Source=draft.MessageId;action.Reply="这是还在整理的一句题注：“"+draft.Journal.Caption+"”。";}
                }
                if(r.Field=="directness" && invitation){
                    var choice=OwnTaste.Choose(text,rows,profile);
                    if(choice!=null && choice.Selected>=0){
                        action.Compared=choice;
                        action.Reply="我建议先看《"+choice.Options[choice.Selected]+"》。"+choice.Reason;
                    }
                    else if(choice==null && bookRequest && !text.Contains("《")){
                        var prior=OwnTaste.Evidence(rows,input.When).LastOrDefault(m=>m.OwnChoice.Domain=="阅读" && m.OwnChoice.Selected>=0 && !m.ContextBlocked);
                        if(prior!=null){action.Source=prior.MessageId;action.Reply="要从我们比较过的书里挑，我想先读《"+prior.OwnChoice.Options[prior.OwnChoice.Selected]+"》。"+prior.OwnChoice.Reason;}
                    }
                    else if(choice==null && startingOut && (context=="摄影交流" || context=="阅读交流"))
                        action.Reply=context=="摄影交流"?"先选一个固定机位，拍同一处在两种光线下的样子。我们可以从影子的差别看起。":"先读开头一页，挑一句让你停下来的话。我们从那一句开始聊。";
                }
                if(r.Field=="initiative" && (context=="摄影交流" || context=="阅读交流") && Regex.IsMatch(text,@"^(?:想|我们|一起)?聊聊(?:摄影|阅读)(?:吧)?$|(?:聊|谈).{0,12}(?:你先说|你来.{0,4}(?:起|开)个?头|你先问)"))
                    action.Reply=context=="摄影交流"?"我想先聊光线。你最近有没有遇到一处明暗交界，让你想停下来拍？":"我想先从开头读起。最近哪本书的第一句话让你愿意继续看？";
                if(r.Field=="exploration" && (context=="摄影交流" || context=="阅读交流") && Regex.IsMatch(text,@"^(?:摄影|阅读)(?:换个角度|换个题材|接下来试什么)$|(?:有没有|想试试|能不能试).{0,5}(?:别的|不同的|新的)(?:拍法|读法|题材|角度)"))
                    action.Reply=context=="摄影交流"?"这次试试只拍倒影。挑一个熟悉的地方，看看镜头里有哪些平时会漏掉的细节。":"这次换一种读法，先找一个配角出场的段落，从他的视角看发生了什么。";
                if(action.Reply!=null)return action;
            }
            return null;
        }
        public static string Label(string field){switch(field){case "directness":return "直接表达";case "initiative":return "主动开口";case "exploration":return "探索题材";default:return "分享草稿";}}
    }
}
