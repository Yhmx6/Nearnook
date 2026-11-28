using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    // A confirmation identifies the user's earlier statement. A later reassignment
    // changes the owner of that statement without introducing progress on a new date.
    internal sealed class EverydayHistory
    {
        sealed class Change
        {
            internal Message Marker, Fact, Revision;
            internal string InitialOwner, Owner;
            internal DateTime? CorrectedOn;
        }
        readonly Dictionary<string,Message> roots;
        readonly List<Change> changes=new List<Change>();
        readonly Dictionary<string,Change> byMarker=new Dictionary<string,Change>();
        static readonly Regex Clauses=new Regex(@"[，,。；;！？?!\r\n]+");
        static readonly Regex Action=new Regex(@"(?:还没|没有|没能|并未|差点|快要|未|没|不|只|刚|已经|又|总算|终于|重新)?(?:换|补|试|改|拧|磨|拆|装|练|移|浇|挪|缝|调|画|描|刷|拼|粘|剪|裁|清理|贴|涂|熬|修|写|做|交|穿|加|减|织|收|取|钉|绑|揭|叠|刻)");
        static readonly Regex Generic=new Regex(@"上一次|上次|昨天|前天|今天|刚才|之前|前面|那天|那个|这件事|那件事|不是|其实|提到|说错|记错|刚说|说的|那一步|那一次|那一下|改口|更正|进展|我|你|了|的|那|这|个|把|在|已经|一下|[一两三四五六七八九十几][次回遍支把个下]");
        static readonly Regex Words=new Regex(@"[\p{L}\p{Nd}]+");
        static DateTime Day(Message m){return m.When.ToLocalTime().Date;}
        static bool UserRow(Message m){return m!=null && m.Mine && !m.ConsoleEvent && m.Scope=="companion" && m.RoleplaySessionId==null;}
        static bool Visible(Message m){return UserRow(m) && !m.ContextBlocked && m.MemoryTier!="removed";}

        // 'recent' is the allowed seven-day conversation view. The optional log
        // also contains withdrawn reassignments, up to the current turn's time.
        // Their IDs suppress stale ownership; their text is never exposed.
        internal EverydayHistory(List<Message> recent,Dictionary<string,Message> roots,IEnumerable<Message> revisions=null)
        {
            this.roots=roots;
            var seen=new Dictionary<string,Message>();
            foreach(var row in recent.Where(Visible)){
                seen[row.MessageId]=row;
                var turn=row.Everyday;
                if(turn==null || (turn.Action!="finish" && turn.Action!="correct" && turn.Action!="update") ||
                    turn.Sources==null || turn.Sources.Length!=1 || !roots.ContainsKey(turn.Sources[0]))continue;
                var fact=row;
                if(turn.QuestionId!=null && !seen.TryGetValue(turn.QuestionId,out fact))continue;
                var change=new Change{Marker=row,Fact=fact,Owner=turn.Sources[0],InitialOwner=turn.Sources[0]};
                changes.Add(change);byMarker.Add(row.MessageId,change);
            }
            var log=(revisions??recent).ToList();
            foreach(var row in log){
                var turn=row.Everyday;
                Change change;
                if(!UserRow(row) || turn==null || turn.Action!="reassign" || turn.ReplacesId==null ||
                    !byMarker.TryGetValue(turn.ReplacesId,out change) || turn.Sources==null || turn.Sources.Length!=1)continue;
                change.Owner=seen.ContainsKey(row.MessageId) && roots.ContainsKey(turn.Sources[0])?turn.Sources[0]:null;
                change.Revision=change.Owner!=null?row:null;
            }
            foreach(var pair in CorrectedSteps(log)){
                Change old;
                if(byMarker.TryGetValue(pair.Value.MessageId,out old))old.CorrectedOn=Day(pair.Key);
                Change correction;
                if(!seen.ContainsKey(pair.Value.MessageId) && byMarker.TryGetValue(pair.Key.MessageId,out correction))
                    correction.Owner=null;
            }
        }

        Change Last(string root,DateTime? through)
        {
            return changes.Where(c=>c.Owner==root && (!through.HasValue || Day(c.Fact)<=through.Value.Date) &&
                (!c.CorrectedOn.HasValue || through.HasValue && through.Value.Date<c.CorrectedOn.Value))
                .OrderBy(c=>c.Fact.When).LastOrDefault();
        }
        internal Message Detail(string root,DateTime? asOfDay=null)
        {
            Message start;
            if(root==null || !roots.TryGetValue(root,out start))return null;
            var change=Last(root,asOfDay);
            if(change!=null)return change.Fact;
            return !asOfDay.HasValue || Day(start)<=asOfDay.Value.Date?start:null;
        }
        internal HashSet<DateTime> Days(string root)
        {
            var days=new HashSet<DateTime>(changes.Where(c=>c.Owner==root).Select(c=>Day(c.Fact)));
            Message start;
            if(root!=null && roots.TryGetValue(root,out start))days.Add(Day(start));
            return days;
        }
        internal string Owner(string markerId)
        {
            Change change;
            return markerId!=null && byMarker.TryGetValue(markerId,out change)?change.Owner:null;
        }
        internal IEnumerable<string> Supports(string root,DateTime? asOfDay=null)
        {
            var change=Last(root,asOfDay);
            if(change!=null && change.Revision!=null)yield return IdentityLedger.Reference(change.Revision);
        }
        static HashSet<string> Terms(string text)
        {
            var terms=new HashSet<string>(StringComparer.Ordinal);
            foreach(Match word in Words.Matches(Generic.Replace((text??"").ToLowerInvariant()," "))){
                for(int len=2;len<=Math.Min(5,word.Length);len++)
                    for(int i=0;i+len<=word.Length;i++)terms.Add(word.Value.Substring(i,len));
            }
            return terms;
        }
        // Old saves have the confirmed subject, but no explicit superseded marker
        // for same-subject corrections. Resolve only a previous progress assertion.
        // Openings and ordinary consecutive updates remain independent evidence.
        internal static Dictionary<Message,Message> CorrectedSteps(List<Message> log)
        {
            var result=new Dictionary<Message,Message>();
            if(!log.Any(m=>m.Everyday!=null && m.Everyday.Action=="correct"))return result;
            var seen=new Dictionary<string,Message>();
            var steps=new Dictionary<string,Change>();
            var byOwner=new Dictionary<string,List<Change>>();
            foreach(var row in log){
                if(!UserRow(row) || string.IsNullOrEmpty(row.MessageId))continue;
                seen[row.MessageId]=row;
                var turn=row.Everyday;
                if(turn==null || turn.Sources==null || turn.Sources.Length!=1 || string.IsNullOrEmpty(turn.Sources[0]))continue;
                string owner=turn.Sources[0];
                List<Change> pool;
                if(!byOwner.TryGetValue(owner,out pool))byOwner[owner]=pool=new List<Change>();
                if(turn.Action=="reassign"){
                    Change moved;
                    if(turn.ReplacesId!=null && steps.TryGetValue(turn.ReplacesId,out moved) && !moved.CorrectedOn.HasValue){
                        byOwner[moved.Owner].Remove(moved);
                        moved.Owner=owner;
                        pool.Add(moved);
                    }
                    continue;
                }
                if(turn.Action!="update" && turn.Action!="finish" && turn.Action!="correct")continue;
                Message fact=row;
                if(turn.QuestionId!=null && !seen.TryGetValue(turn.QuestionId,out fact))continue;
                if(turn.Action=="correct" && pool.Count>0){
                    Message subject;seen.TryGetValue(owner.Split('@')[0],out subject);
                    var old=CorrectedStep(pool,fact.Text,subject);
                    if(old!=null){
                        old.CorrectedOn=Day(row);
                        result.Add(row,old.Marker);
                        pool.Remove(old);
                    }
                }
                var current=new Change{Marker=row,Fact=fact,Owner=owner};
                pool.Add(current);
                steps[row.MessageId]=current;
            }
            return result;
        }
        static Change CorrectedStep(List<Change> pool,string text,Message subject)
        {
            // A denial can refer back past a newer, unrelated step on the same item.
            var denied=Regex.Match(text,@"(?:并不是|不是|而非)(?<old>[^，,。；;！？?!]{1,24})");
            if(denied.Success){
                string value=denied.Groups["old"].Value.TrimEnd('的','了','呀','啊');
                if(value.Length>0){
                    var matches=pool.Where(c=>c.Fact.Text.Contains(value)).ToList();
                    if(matches.Count==1)return matches[0];
                    if(matches.Count>1 || value.Length==1)return null;
                }
            }
            if(pool.Count==1)return pool[0];
            var query=Terms(text);
            if(subject!=null)query.ExceptWith(Terms(subject.Text));
            var ranked=pool.Select(c=>new {Step=c,Score=Terms(c.Fact.Text).Where(query.Contains)
                .Select(s=>s.Length).DefaultIfEmpty(0).Max()}).OrderByDescending(c=>c.Score).ToList();
            if(ranked[0].Score>=2 && ranked[0].Score>ranked[1].Score)return ranked[0].Step;
            if(!denied.Success && Regex.IsMatch(text,@"(?:刚才|刚刚|刚|方才)(?:那句|我|才)?(?:说|讲|记|提)|上一句"))
                return pool.OrderBy(c=>c.Fact.When).Last();
            return null;
        }
        static string Evidence(string words)
        {
            if(string.IsNullOrWhiteSpace(words))return "";
            var quoted=Regex.Match(words,@"[「“]([^」”]{2,80})[」”]");
            if(quoted.Success)return quoted.Groups[1].Value;
            int wrong=words.IndexOf("不是",StringComparison.Ordinal);
            var part=wrong<0?words:words.Substring(0,wrong);
            return Regex.Replace(part,@"^.*?(?:记错了|说错了|得改口|更正一下)[，,]?|(?:的那段|的那次|的那步|的那件事|的|那次|那步)?[，,。！! ]*$","").Trim();
        }
        internal Message FindMove(string fromRoot,string evidence)
        {
            var pool=changes.Where(c=>c.Owner!=null && (fromRoot==null || c.Owner==fromRoot)).ToList();
            var terms=Terms(Evidence(evidence));
            if(terms.Count==0)return fromRoot!=null && pool.Count==1?pool[0].Marker:null;
            var ranked=pool.Select(c=>{
                var matched=Terms(c.Fact.Text);matched.IntersectWith(terms);
                // A root name or location identifies the object, never which of its updates.
                matched.ExceptWith(Terms(roots[c.InitialOwner].Text));
                int score=matched.Select(t=>t.Length).DefaultIfEmpty(0).Max();
                return new {Change=c,Score=score};
            }).Where(x=>x.Score>=2).OrderByDescending(x=>x.Score).ToList();
            if(ranked.Count==0 || ranked.Count>1 && ranked[0].Score==ranked[1].Score)return null;
            return ranked[0].Change.Marker;
        }
        internal string Description(string root,DateTime? asOfDay=null)
        {
            var detail=Detail(root,asOfDay);
            if(detail==null)return null;
            var change=Last(root,asOfDay);
            if(change==null || change.Owner==change.InitialOwner)return detail.Text;
            // Keep movement and negation from the original statement, stripping
            // clauses that name the object the user has since ruled out.
            string old=roots[change.InitialOwner].Text;
            var oldTerms=Terms(old);
            oldTerms.ExceptWith(Terms(roots[root].Text));
            string subject=EverydayClues.Subject(old);
            Func<string,bool> containsOld=part=>
                (subject!=null && part.Contains(subject) && !roots[root].Text.Contains(subject)) ||
                Terms(part).Overlaps(oldTerms);
            var retained=new List<string>();
            var clauses=Clauses.Split(detail.Text);
            for(int i=0;i<clauses.Length;i++){
                string raw=clauses[i];
                string part=raw.Trim();
                if(part.Length==0)continue;
                if(i==0 && clauses.Length>1 && Regex.IsMatch(part,@"那[张件幅盆盏处圈扇本](?:画|事|稿)?(?:的话)?$"))continue;
                if(containsOld(part)){
                    var action=Action.Matches(part).Cast<Match>()
                        .FirstOrDefault(m=>m.Index>0 && !containsOld(part.Substring(m.Index)));
                    if(action==null)continue;
                    // Never trim a negation or conditional out of the user's action.
                    if(Regex.IsMatch(part.Substring(0,action.Index),"没|未|不|别|如果|差点|想要"))continue;
                    part=part.Substring(action.Index);
                }
                retained.Add(part);
            }
            if(retained.Count>0)return string.Join("，",retained);
            var clue=Evidence(change.Revision.Text);
            return !string.IsNullOrWhiteSpace(clue) && !containsOld(clue) && detail.Text.Contains(clue)?clue:null;
        }
    }
}
