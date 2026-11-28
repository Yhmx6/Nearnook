using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace WhaleChat
{
    internal static class LifeContext
    {
        internal static IEnumerable<string> Sources(List<Message> rows,DateTime now) {
            var notes=ReflectionEngine.Current(rows,now);
            return rows.Where(m=>m.Reflection!=null && notes.Contains(m.Reflection)).Concat(PhotoJournal.Pages(rows).Where(m=>m.Journal.State=="saved"))
                .Select(IdentityLedger.Reference).Concat(Agency.ContextSources(rows,now)).Distinct();
        }
    }
    [DataContract]
    public sealed class ReflectionNote
    {
        [DataMember] public string Key, Feature, Direction, Statement, Reason, Signature;
        [DataMember] public string[] Supports, Counters;
        [DataMember] public int Version;
        [DataMember] public DateTime LatestEvidence;
        [DataMember] public bool Withdrawn;
        internal ReflectionNote Copy(){return (ReflectionNote)MemberwiseClone();}
    }
    public static class ReflectionEngine
    {
        static readonly string[] features={"细节","层次","留白","节奏","安静","暖色","日常","冲突","探索","自然"};
        static bool Feature(string text,string feature){return text.Contains(feature) && !new[]{"没有","缺少","不喜欢","不重视","缺乏"}.Any(n=>text.Contains(n+feature));}
        static bool EvidenceValid(List<Message> rows,string id){
            rows=ScopePolicy.Companion(rows);
return rows.Any(m=>m.OwnChoice!=null && m.OwnChoice.Id==id && OwnTaste.ChoiceAvailable(m,rows.FirstOrDefault(s=>s.MessageId==m.OwnChoice.SourceId))) || rows.Any(m=>m.MessageId==id && !m.ContextBlocked);}
        public static string Stage(ReflectionNote note,DateTime now){return (now-note.LatestEvidence).TotalDays>=180?"已淡去":(now-note.LatestEvidence).TotalDays>=21?"休眠":"有效";}
        public static List<ReflectionNote> Current(List<Message> rows,DateTime now) {
            rows=ScopePolicy.Companion(rows);

            return rows.Where(m=>m.Reflection!=null && m.When<=now).GroupBy(m=>m.Reflection.Key).Select(g=>g.Last().Reflection)
                .Where(n=>!n.Withdrawn && n.Supports.Concat(n.Counters).All(id=>EvidenceValid(rows,id))).ToList();
        }
        static string Signature(ReflectionNote note)
        {
            return string.Join("|",note.Supports.OrderBy(x=>x).Concat(new[]{"/"}).Concat(note.Counters.OrderBy(x=>x)));
        }
        internal static void Reconcile(List<Message> rows,DateTime now)
        {
            var latest=rows.Where(m=>m.Reflection!=null).GroupBy(m=>m.Reflection.Key).ToDictionary(g=>g.Key,g=>g.Last().MessageId);
            for(int i=0;i<rows.Count;i++){
                var original=rows[i];var note=original.Reflection;
                if(note==null || note.Withdrawn)continue;
                var sources=new HashSet<string>(note.Supports.Concat(note.Counters));
                if(sources.All(id=>EvidenceValid(rows,id)))continue;
                var retired=original.Copy();retired.Reflection=note.Copy();retired.Reflection.Withdrawn=true;
                retired.ContextBlocked=true;retired.Revision++;rows[i]=retired;
                if(note.Feature==null || latest[note.Key]!=original.MessageId)continue;
                var surviving=rows.Where(m=>m.OwnChoice!=null && sources.Contains(m.OwnChoice.Id) && EvidenceValid(rows,m.OwnChoice.Id)).ToList();
                var revised=FeatureNote(note.Feature,surviving);
                if(revised==null)continue;
                revised.Version=note.Version+1;revised.Signature=Signature(revised);
                revised.Reason="已重新核对剩余经历。支持 "+revised.Supports.Length+" 条，不同选择 "+revised.Counters.Length+" 条。";
                rows.Insert(++i,new Message(true,""){ConsoleEvent=true,Owner="character",When=now,
                    Reflection=revised,SourceIds=revised.Supports.Concat(revised.Counters).ToArray()});
            }
        }
        static ReflectionNote FeatureNote(string feature,List<Message> evidence)
        {
            var support=evidence.Where(m=>Feature(m.OwnChoice.Descriptions[m.OwnChoice.Selected],feature)).ToList();
            var counter=evidence.Where(m=>!Feature(m.OwnChoice.Descriptions[m.OwnChoice.Selected],feature) && m.OwnChoice.Descriptions.Any(d=>Feature(d,feature))).ToList();
            var all=support.Concat(counter).OrderBy(m=>m.When).ToList();
            if(all.Count<2 || all.Select(m=>m.When.ToLocalTime().Date).Distinct().Count()<2 || all.Select(m=>m.OwnChoice.Options[m.OwnChoice.Selected]).Distinct().Count()<2)return null;
            string direction=support.Count>counter.Count?"偏向":support.Count<counter.Count?"不再优先":"拿不准";
            return new ReflectionNote{Key="feature:"+feature,Feature=feature,Direction=direction,
                Statement=direction=="偏向"?"我好像更在意「"+feature+"」，这不只出现在同一个对象上。":direction=="不再优先"?"最近的选择让我不再把「"+feature+"」放在最前面。":"关于「"+feature+"」，正反经历都有，我还拿不准。",
                Supports=support.Select(m=>m.OwnChoice.Id).ToArray(),Counters=counter.Select(m=>m.OwnChoice.Id).ToArray(),LatestEvidence=all.Max(m=>m.When)};
        }
        internal static List<ReflectionNote> Propose(List<Message> rows,DateTime now) {
            rows=ScopePolicy.Companion(rows);

            var result=new List<ReflectionNote>();
            var evidence=OwnTaste.Evidence(rows,now).Where(m=>EvidenceValid(rows,m.OwnChoice.Id)).ToList();
            foreach(string feature in features) {
                var note=FeatureNote(feature,evidence);
                if(note!=null)result.Add(note);
            }
            var relation=rows.Where(m=>m.Mine && !m.ContextBlocked && m.When<=now && new[]{"misunderstood","repair","warm","listen-always","advice"}.Contains(m.Scene) && (m.Scene!="listen-always" && m.Scene!="advice" || CharacterState.GlobalStyle(m))).ToList();
            if(relation.Count>0) {
                var tension=relation.LastOrDefault(m=>m.Scene=="repair" || m.Scene=="misunderstood");
                var style=relation.LastOrDefault(m=>m.Scene=="listen-always" || m.Scene=="advice");
                string text=tension==null?"你曾表达过陪伴与交流的需要，我按这些明确表达理解我们的关系。":tension.Scene=="misunderstood"?"还有一次误会需要听清楚，我先不把它当作已经和解。":relation.Take(relation.IndexOf(tension)).Any(m=>m.Scene=="misunderstood")?"你在误会之后明确表达了修复的意思，我们可以从澄清继续。":"你表达了修复的意思；我没有据此补造此前发生过的冲突。";
                if(style!=null)text+=style.Scene=="advice"?"你后来允许我给建议。":"你明确希望我先听你说。";
                result.Add(new ReflectionNote{Key="relationship",Direction=text,Statement=text,Supports=relation.Select(m=>m.MessageId).ToArray(),Counters=new string[0],LatestEvidence=relation.Max(m=>m.When)});
            }
            foreach(var note in result) {
                note.Signature=Signature(note);
                var before=rows.LastOrDefault(m=>m.Reflection!=null && m.Reflection.Key==note.Key);
                note.Version=before==null?1:before.Reflection.Version+1;
                note.Reason=(before==null?"首次归纳":before.Reflection.Direction==note.Direction?"维持原判断":"根据新增经历修订判断")+"；支持 "+note.Supports.Length+" 条，不同选择 "+note.Counters.Length+" 条。依据被移除时撤回；新经历到来时复查。";
            }
            return result.Where(n=>!rows.Any(m=>m.Reflection!=null && m.Reflection.Key==n.Key && !m.Reflection.Withdrawn && m.Reflection.Signature==n.Signature)).Take(12).ToList();
        }
        public static double Bias(List<Message> rows,string description,DateTime now) {
            return Current(rows,now).Where(n=>n.Feature!=null && Stage(n,now)=="有效" && Feature(description,n.Feature)).Sum(n=>n.Direction=="偏向"?.4:n.Direction=="不再优先"?-.4:0);
        }
        public static string Context(List<Message> rows,DateTime now) {
            var notes=Current(rows,now).Where(n=>n.Key=="relationship" || Stage(n,now)=="有效").Take(6).ToList();
            return notes.Count==0?"":"\n有来源的阶段性反思（不是固定身份；用户缺席不代表关系恶化）："+string.Join("；",notes.Select(n=>n.Statement+" "+n.Reason));
        }
        internal static string Respond(string text,List<Message> rows,DateTime now) {
            if(!new[]{"为什么改变想法","为什么没改变想法","最近反思了什么","你的反思"}.Any(text.Contains))return null;
            var notes=Current(rows,now).Where(n=>n.Key=="relationship" || Stage(n,now)=="有效").Take(3).ToList();
            return notes.Count==0?"还没有足够的独立经历形成反思，我先不下结论。":string.Join("\n",notes.Select(n=>n.Statement+(n.Feature==null?"":"我回看了 "+n.Supports.Length+" 次支持它的选择"+(n.Counters.Length==0?"，目前还缺少反例。":"，也保留了 "+n.Counters.Length+" 次不同选择。"))));
        }
    }
    public sealed partial class CompanionSession
    {
        public SessionDecision ReviewReflections(DateTime now){lock(gate){if(disposed)throw new ObjectDisposedException("CompanionSession");return Reflect(now);}}
        SessionDecision Reflect(DateTime now) {
            // At most two batches per local day. This local evaluator spends zero model tokens.
            if(Messages.Count(m=>m.DecisionKind=="Reflection" && m.When.ToLocalTime().Date==now.ToLocalTime().Date)>=2)return null;
            var notes=ReflectionEngine.Propose(Messages,now);if(notes.Count==0)return null;
            var next=BeginChange();foreach(var note in notes)next.Add(new Message(true,""){ConsoleEvent=true,When=now,Reflection=note,SourceIds=note.Supports.Concat(note.Counters).ToArray()});
            var receipt=new Message(true,""){ConsoleEvent=true,When=now,DecisionKind="Reflection",DecisionId="reflection_"+Guid.NewGuid().ToString("N"),DecisionOutcome="committed",DecisionReason="按独立经历与反例整理阶段性认识"};next.Add(receipt);Commit(next);
            return LifeDecision("Reflection","整理了 "+notes.Count+" 项有来源的反思；没有主动发言",receipt,now);
        }
    }
}
