using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WhaleChat
{
    internal sealed class ConversationConflictException : InvalidOperationException
    {
        internal ConversationConflictException():base("会话已在其他窗口更新。"){}
    }
    // Identity and provenance live in the same atomic file as the messages.
    public static class IdentityLedger
    {
        internal static readonly object WriteGate = new object();
        static string Hash(string s) { using (var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant(); }
        static bool Pref(Message m) { return !string.IsNullOrEmpty(m.PreferenceKey) && !string.IsNullOrEmpty(m.PreferenceValue); }
        static bool Fact(Message m) { return m.MemoryTier!=null && m.MemoryTier!="removed" && m.MemoryNote!=null; }
        static string Value(Message m) { return string.Join("\u001f",new[]{m.PreferenceKey,m.PreferenceValue,m.Disliked.ToString(),m.MemoryTier,m.MemoryName,m.MemoryNote,m.Branch,m.WishState,m.OwnChoice==null?null:m.OwnChoice.Id+":"+m.OwnChoice.Revoked,m.ActivityState,m.ActivityRunId,m.DecisionOutcome,m.PhotoAllowed.ToString(),m.Journal==null?null:m.Journal.State+":"+m.Journal.CaptionVersion+":"+m.Journal.Shared,m.Reflection==null?null:m.Reflection.Withdrawn.ToString(),m.Goal==null?null:m.Goal.State+":"+m.Goal.Appraisal+":"+m.Goal.NextStep}); }
        public static void Ensure(List<Message> rows)
        {
            Roleplay.Validate(rows);

            var ids=new HashSet<string>();
            for(int i=0;i<rows.Count;i++) {
                var m=rows[i];
                MessageScope.Validate(m);
                ScopePolicy.Validate(m);
                if(string.IsNullOrEmpty(m.MessageId)) m.MessageId="legacy_"+Hash(i+"|"+m.When.ToUniversalTime().Ticks+"|"+m.Mine+"|"+m.Text);
                if(!ids.Add(m.MessageId)) throw new InvalidDataException("消息 ID 重复。");
                if(m.Revision<=0) m.Revision=1;
                if(m.Owner==null) m.Owner=m.Mine?"user":"character";
                if(Pref(m) && m.PreferenceId==null) m.PreferenceId="pref_"+m.MessageId;
                if(Fact(m) && m.MemoryId==null) m.MemoryId="memory_"+m.MessageId;
                if(m.SourceIds==null) m.SourceIds=new[]{m.MessageId};
                if(m.OwnChoice!=null && (m.Mine || m.OwnChoice.Options==null || m.OwnChoice.Descriptions==null ||
                    m.OwnChoice.Options.Length!=2 || m.OwnChoice.Descriptions.Length!=2 || (m.OwnChoice.Avoided!=null && m.OwnChoice.Avoided.Length!=2) || m.OwnChoice.Selected<0 || m.OwnChoice.Selected>1 ||
                    string.IsNullOrEmpty(m.OwnChoice.Id) || string.IsNullOrEmpty(m.OwnChoice.SourceId))) throw new InvalidDataException("自身选择的来源或选项无效。");
            }
        }
        public static string Reference(Message m) { return m.MessageId+"@"+m.Revision; }
        public static string PreferenceReference(Message m) { return m.PreferenceId+"@"+m.Revision; }
        public static string MemoryReference(Message m) { return m.MemoryId+"@"+m.Revision; }
        public static string OwnReference(Message m) { return m.OwnChoice.Id+"@"+m.Revision; }
        internal static bool ReferenceUsable(string reference,List<Message> rows){return ValidReference(reference,rows);}
        static bool ValidReference(string reference,List<Message> rows)
        {
            return rows.Any(r=>((Reference(r)==reference || r.MessageId+"@input"==reference) && !r.ContextBlocked) ||
                (Pref(r) && r.PreferenceId!=null && PreferenceReference(r)==reference) ||
                (Fact(r) && r.MemoryId!=null && MemoryReference(r)==reference) ||
                (r.OwnChoice!=null && !r.OwnChoice.Revoked && OwnReference(r)==reference));
        }
        public static List<Message> Prepare(List<Message> previous,List<Message> candidate)
        {
            return PrepareAt(previous,candidate,DateTime.UtcNow);
        }
        internal static List<Message> PrepareAt(List<Message> previous,List<Message> candidate,DateTime now)
        {
            var next=candidate.Select(m=>m.Copy()).ToList(); Ensure(next); Ensure(previous);ScopePolicy.ValidateReferences(next);
            EverydayArchive.Synchronize(next,now);Ensure(next);
            var old=previous.ToDictionary(m=>m.MessageId);
            var candidateIds=new HashSet<string>(next.Select(m=>m.MessageId));
            if(previous.Any(m=>!candidateIds.Contains(m.MessageId))){
                if(next.Any(m=>m.DiaryTurn!=null && !old.ContainsKey(m.MessageId)))throw new DiaryConflictException();
                throw new ConversationConflictException();
            }
            FollowUps.Reconcile(next);
            var diaryWithdrawals=DiaryRecall.ValidateNew(previous,next);
            var invalid=new HashSet<string>(); var terms=new HashSet<string>();
            if(next.Any(m=>m.Everyday!=null) || previous.Any(m=>m.Everyday!=null)){
                var prior=new Dictionary<string,Message>();
                foreach(var row in next){
                    Message existing;
                    if(old.TryGetValue(row.MessageId,out existing)){
                        if((existing.Everyday!=null || row.Everyday!=null) && Roleplay.Json(existing.Everyday)!=Roleplay.Json(row.Everyday))
                            throw new InvalidOperationException("已有的日常对话归属不能改写，请另发一条更正。");
                    }else if(row.Everyday!=null && !(previous.Count==0 && row.ReadPath!=null)){
                        EverydayContinuity.ValidateNew(row,prior);
                    }
                    prior.Add(row.MessageId,row);
                }
            }
            foreach(var m in next) {
                Message p;
                if(!old.TryGetValue(m.MessageId,out p)){PhotoReference.Validate(next,m);continue;}
                if(m.DiaryEcho!=p.DiaryEcho || Roleplay.Json(m.DiaryTurn)!=Roleplay.Json(p.DiaryTurn) || m.DiaryDay!=p.DiaryDay || m.DiaryConversation!=p.DiaryConversation || m.DiaryOmit!=p.DiaryOmit || m.DiarySourceRevision!=p.DiarySourceRevision)throw new InvalidOperationException("已保存的日记归属不能改写。");
                if((m.Discovery!=null || p.Discovery!=null) && Roleplay.Json(m.Discovery)!=Roleplay.Json(p.Discovery))throw new InvalidOperationException("找书记录不可改写。");
                if((m.Reading!=null || p.Reading!=null) && Roleplay.Json(m.Reading)!=Roleplay.Json(p.Reading))
                    throw new InvalidOperationException("已保存的阅读短笺不能改写。");
                if((m.PhotoChange!=null || p.PhotoChange!=null) && Roleplay.Json(m.PhotoChange)!=Roleplay.Json(p.PhotoChange))
                    throw new InvalidOperationException("已保存的照片操作不能改写，请另发一条改口。");
                if(p.Scope!=m.Scope || p.RoleplaySessionId!=m.RoleplaySessionId || p.ScopeOriginalText!=m.ScopeOriginalText || Roleplay.Json(p.RoleplayEvent)!=Roleplay.Json(m.RoleplayEvent) || ScopeSignature(p)!=ScopeSignature(m))throw new InvalidOperationException("已有消息的作用域不可就地改写，请另行记录归属修订。");
                if(m.Revision!=p.Revision) throw new ConversationConflictException();
                // A console cancellation can change an existing row without adding a message.
                if(p.FollowUpState!=null && p.FollowUpState!="pending" && p.FollowUpState!=m.FollowUpState &&
                    !(p.FollowUpState=="needs-clarification" && m.FollowUpState=="cancelled"))throw new ConversationConflictException();
                m.ContextBlocked |= p.ContextBlocked;
                if(Value(p)==Value(m)) continue;
                m.Revision=p.Revision+1;
                bool changedPref=Pref(p) && (p.PreferenceKey!=m.PreferenceKey || p.PreferenceValue!=m.PreferenceValue || p.Disliked!=m.Disliked);
                bool changedFact=Fact(p) && (!Fact(m) || p.MemoryName!=m.MemoryName || p.MemoryNote!=m.MemoryNote);
                bool ownRevoked=p.OwnChoice!=null && !p.OwnChoice.Revoked && (m.OwnChoice==null || m.OwnChoice.Revoked);
                if(m.ArchiveRetired && !p.ArchiveRetired && m.MemoryTier=="removed" && !changedPref && !ownRevoked && p.Branch==m.Branch)continue;
                if(!changedPref && !changedFact && p.Branch==m.Branch && !ownRevoked) continue;
                // Diary withdrawals already invalidated their exact dependants by ID.
                if(diaryWithdrawals.Contains(m.MessageId)){
                    m.Branch=null;m.Scene="forgotten";m.WishTopic=m.WishQuote=m.WishFocus=m.WishState=null;
                    continue;
                }
                invalid.Add(p.MessageId); m.ContextBlocked=true;
                if(p.DiaryDay!=null && changedFact)m.DiaryFactText=Fact(m)?m.MemoryNote:null;
                if(changedPref) terms.Add(p.PreferenceValue);
                if(changedFact) { terms.Add(p.MemoryNote); terms.Add(p.MemoryName); }
                // Derived character observations on this source cannot survive its retraction.
                m.Branch=null; m.Scene="forgotten"; m.WishTopic=null; m.WishQuote=null; m.WishFocus=null; m.WishState=null;
            }
            // Natural restatements move evidence to a new message, but keep the identity of the fact.
            foreach(var m in next.Where(m=>!old.ContainsKey(m.MessageId) && Pref(m))) {
                var prior=previous.Where(p=>Pref(p) && p.PreferenceKey==m.PreferenceKey &&
                    !next.Any(n=>n.MessageId==p.MessageId && Pref(n))).ToList();
                var same=prior.Where(p=>p.PreferenceValue==m.PreferenceValue).ToList();
                var selectedPrior=same.Count==1?same[0]:prior.Count==1?prior[0]:null;
                if(selectedPrior!=null) {m.PreferenceId=selectedPrior.PreferenceId; m.Revision=selectedPrior.Revision+1;}
            }
            if(invalid.Count>0) {
                // Legacy replies lack provenance. Limit the text fallback to those replies;
                // another user-authored event may legitimately contain the same noun.
                for(int i=0;i<next.Count;i++){
                    var m=next[i];
                    if(m.Mine || m.ConsoleEvent || m.ContextSources!=null || !old.ContainsKey(m.MessageId))continue;
                    if((i>0 && invalid.Contains(next[i-1].MessageId)) ||
                        terms.Any(t=>!string.IsNullOrEmpty(t) && t.Length>=2 && m.Text.Contains(t))){
                        m.ContextBlocked=true;invalid.Add(m.MessageId);
                    }
                }
                bool changed;
                do {
                    changed=false;
                    foreach(var m in next.Where(m=>!m.ContextBlocked && m.ContextSources!=null))
                        if(m.ContextSources.Any(s=>!ValidReference(s,next))) {m.ContextBlocked=true; invalid.Add(m.MessageId); changed=true;}
                } while(changed);
                foreach(var m in next.Where(m=>!old.ContainsKey(m.MessageId) && m.ResetsModelContext==true)) m.ScopedReset=true;
            }
            var activeDerived=new HashSet<string>(next.Where(m=>!m.ContextBlocked && (m.Journal!=null || m.Reflection!=null || m.Goal!=null || m.Experience!=null)).Select(m=>m.MessageId));
            PhotoJournal.Reconcile(next);ReflectionEngine.Reconcile(next,now);Agency.Reconcile(next);
            if(next.Any(m=>activeDerived.Contains(m.MessageId) && m.ContextBlocked)) {
                bool changed;do {changed=false;foreach(var m in next.Where(m=>!m.ContextBlocked && m.ContextSources!=null))
                    if(m.ContextSources.Any(r=>!ValidReference(r,next))){m.ContextBlocked=true;changed=true;}}
                while(changed);
            }
            foreach(var row in next.Where(r=>r.Proposal!=null)) {
                Message previousRow;
                if(old.TryGetValue(row.MessageId,out previousRow)) {
                    if(Roleplay.Json(previousRow.Proposal)!=Roleplay.Json(row.Proposal))
                        throw new InvalidDataException("已保存的成长候选不能就地改写。");
                    continue;
                }
                var proposal=row.Proposal;
                var source=next.FirstOrDefault(r=>r.MessageId==proposal.SourceId);
                if(source==null || !source.Mine || !MessageScope.EligibleForNewGrowth(source) ||
                    !SemanticLearning.MatchesSource(proposal,source) || proposal.SourceRevision!=1 || proposal.Id!="proposal_"+source.MessageId ||
                    row.ContextSources==null || !row.ContextSources.Contains(source.MessageId+"@input") ||
                    old.ContainsKey(source.MessageId) || proposal.RoleToken!=Roleplay.Token(Roleplay.Current(previous)))
                    throw new InvalidDataException("成长候选的来源、版本或作用域无效。");
                // A new preference may inherit a higher durable revision during this very commit.
                if(source.Revision!=proposal.SourceRevision){
                    row.Proposal=Roleplay.Copy(proposal);
                    row.Proposal.SourceRevision=source.Revision;
                }
            }
            ContentProvenance.Reconcile(next);
            FollowUps.Reconcile(next);
            return next;
        }
        static string ScopeSignature(Message row){return string.Join("|",(row.ScopeSpans??new ScopeSpan[0]).Select(s=>s.Start+":"+s.Length+":"+s.Scope+":"+s.RoleplaySessionId));}
        public static bool Revise(List<Message> rows,string requestId,string id,int expectedRevision,string value,bool forget,bool dislike)
        {
            if(string.IsNullOrWhiteSpace(requestId)) throw new ArgumentException("缺少请求 ID。");
            Ensure(rows);
            string signature=RevisionSignature(id,expectedRevision,value,forget,dislike);
            var receipt=rows.FirstOrDefault(m=>m.RequestId==requestId);
            if(receipt!=null) {if(receipt.RequestSignature!=signature) throw new InvalidOperationException("请求 ID 已用于其他操作。"); return false;}
            var source=rows.LastOrDefault(m=>(m.PreferenceId==id && Pref(m)) || (m.MemoryId==id && Fact(m)));
            if(source==null || source.Revision!=expectedRevision) throw new InvalidOperationException("记录版本冲突或不存在，请重新读取。");
            bool preference=source.PreferenceId==id;
            if(!(preference?Pref(source):Fact(source))) throw new InvalidOperationException("记录已移除。");
            if(!forget && string.IsNullOrWhiteSpace(value)) throw new ArgumentException("内容不能为空。");
            var revised=source.Copy();
            if(forget && !preference)EverydayArchive.WithdrawSource(rows,source);
            if(preference) {
                if(forget) revised=source.WithoutPreference();
                else {revised.PreferenceValue=value; revised.Disliked=dislike; revised.Mentions=1;}
            } else if(forget) {revised.MemoryTier="removed"; revised.MemoryName=revised.MemoryNote=revised.MemoryDate=null;}
            else {revised.MemoryNote=value; revised.MemoryLastUsed=DateTime.UtcNow;}
            var receiptRow=new Message(true,""){ConsoleEvent=true,ResetsModelContext=Value(source)!=Value(revised),RequestId=requestId,RequestSignature=signature};
            revised.SourceIds=(source.SourceIds ?? new[]{source.MessageId}).Concat(new[]{receiptRow.MessageId}).Distinct().ToArray();
            rows[rows.IndexOf(source)]=revised;
            rows.Add(receiptRow);
            return true;
        }
        public static bool Usable(Message m,List<Message> rows)
        {
            if(m.ContextBlocked) return false;
            if(m.ContextSources==null) return true;
            return m.ContextSources.All(s=>ValidReference(s,rows));
        }
        static string RevisionSignature(string id,int revision,string value,bool forget,bool dislike)
        {
            return Hash(id+"|"+revision+"|"+value+"|"+forget+"|"+dislike);
        }
        // A console edit retires the original utterance, not its newly committed
        // structured fact. Require the receipt for this exact value and revision;
        // an arbitrary blocked source must never become recallable again.
        internal static bool MemoryUsable(Message m,List<Message> rows)
        {
            if(!m.ContextBlocked)return Usable(m,rows);
            if(!Fact(m) || m.MemoryId==null || m.Revision<2 || m.SourceIds==null)return false;
            return rows.Any(r=>r.ConsoleEvent && !r.ContextBlocked && ScopePolicy.IsCompanion(r) && r.RequestId!=null && m.SourceIds.Contains(r.MessageId) &&
                (r.RequestSignature==RevisionSignature(m.MemoryId,m.Revision-1,m.MemoryNote,false,false) ||
                 r.RequestSignature==RevisionSignature(m.MemoryId,m.Revision-1,m.MemoryNote,false,true)));
        }
        public static List<Message> Recent(List<Message> rows,DateTime now)
        {
            return MemoryCycle.SelectRecent(rows,now,string.Empty,12000,true);
        }
    }
}
