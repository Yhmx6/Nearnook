using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    [DataContract]
    public sealed class EverydayTurn
    {
        [DataMember] public string Action;
        [DataMember] public string[] Sources;
        // When the user answers a clarification, the update was spoken in the earlier turn.
        [DataMember(EmitDefaultValue=false)] public string QuestionId;
        // The progress being reassigned, identified by its original confirmation turn.
        [DataMember(EmitDefaultValue=false)] public string ReplacesId;
    }

    internal sealed class EverydayContinuity
    {
        sealed class Episode
        {
            internal Message Start, Latest;
            internal string LatestText;
            internal bool Held, Asked, Finished;
            internal readonly HashSet<DateTime> Days=new HashSet<DateTime>();
        }

        readonly Dictionary<string,Episode> episodes=new Dictionary<string,Episode>();
        readonly Dictionary<string,Message> visible;
        readonly HashSet<string> pendingHolds=new HashSet<string>();
        readonly List<Message> heldRoots=new List<Message>();
        readonly EverydayHistory timeline;
        internal List<Message> Unresolved { get; private set; }
        string unresolvedAction;
        static readonly Regex Correction=new Regex(@"说错了|记错了|更正一下|我得改口|刚才说反了|其实.{0,4}(?:还没|没弄|没有)|不是.{1,20}[，,]是");
        static readonly Regex Status=new Regex(@"弄到哪|做到哪|修到哪|画到哪|哪一步|(?:放|存|收)(?:在)?哪|进展.{0,4}[？?呢]|还记得|上次.{0,6}(?:怎么|怎样)|后来怎么样|进行到哪");
        static readonly Regex BriefReference=new Regex(@"^(?:我(?:指的?是|说的是)|是指|是说)|那[张幅座件颗盏个扇]|[这那]个|^第[一二三四五六1-6]");
        static readonly Regex Declines=new Regex(@"^(?:都不是|两[个件]都不是|不是这[些个件]|是另外一件|都不对|另[一有]件事)(?:[，,。！! ].*)?$");
        static readonly Regex ReturnsToQuestion=new Regex(@"(?:刚才|之前|上次).{0,5}(?:你问|你说).{0,16}(?:我指|是)|^(?:我回来[了啦][，, ]*|回来[了啦][，, ]*|接着刚才[，, ]*|我刚才)?(?:我指|我说的是|我指的是|说的是|是指)|^(?:我)?回来[了啦][，, ]*是");
        static bool IsQuestion(Message m){return m.Everyday!=null && (m.Everyday.Action.StartsWith("clarify-") || m.Everyday.Action.StartsWith("unresolved-"));}
        Message EarlierQuestion(List<Message> rows,Message displayed,string text)
        {
            if(displayed==null || IsQuestion(displayed) || !ReturnsToQuestion.IsMatch(text))return displayed;
            // A plain “是的” belongs to the immediate exchange. Going back across
            // a digression requires the user to explicitly answer the earlier question.
            foreach(var m in rows.AsEnumerable().Reverse().Where(m=>m.Mine && !m.ConsoleEvent).Take(8)){
                if(!visible.ContainsKey(m.MessageId) || Declines.IsMatch(m.Text))break;
                if(IsQuestion(m))return m;
                if(m.Everyday!=null || Regex.IsMatch(m.Text,@"不聊这个|换个话题|不说了|不用再问"))break;
            }
            return displayed;
        }
        static string Input(Message m){return m.MessageId+"@input";}
        static DateTime Day(Message m){return m.When.ToLocalTime().Date;}
        static IEnumerable<Episode> OnMentionedDay(IEnumerable<Episode> candidates,Message turn)
        {
            var day=Regex.Match(turn.Text,@"(?<!之)前天|昨天|昨晚|昨儿");
            if(!day.Success)return candidates;
            DateTime when=Day(turn).AddDays(day.Value=="前天"?-2:-1);
            return candidates.Where(e=>e.Days.Contains(when));
        }
        internal static bool UsableOpening(Message m)
        {
            return m.Scope=="companion" && m.RoleplaySessionId==null && m.PhotoPreviews==null &&
                m.PhotoChange==null && m.PreferenceKey==null && m.FollowUpTopic==null && m.DiaryTurn==null &&
                m.DiaryDay==null && m.GrowthCommand==null && m.WishState==null &&
                !EverydayClues.Excluded(m.Text) && EverydayClues.IsOpening(m.Text);
        }

        internal EverydayContinuity(List<Message> rows,Message user)
        {
            // Uses the same seven local dates, scope, legacy reset boundary and withdrawals as chat.
            var recent=EverydayArchive.ConversationView(rows,user.When)
                .Where(m=>m.Mine && m.Scope=="companion" && m.RoleplaySessionId==null && m.MemoryTier!="removed").ToList();
            visible=recent.ToDictionary(m=>m.MessageId);
            var unanswered=new Dictionary<string,string[]>();
            foreach(var m in recent){
                var turn=m.Everyday;
                if(turn==null || turn.Action=="open-held"){
                    if(UsableOpening(m)){
                        var entry=new Episode{Start=m,Latest=m,Held=turn!=null};
                        entry.Days.Add(Day(m));
                        episodes.Add(Input(m),entry);
                    }
                    continue;
                }
                if(turn.Sources==null)continue;
                if(turn.QuestionId!=null)unanswered.Remove(turn.QuestionId);
                if(turn.Action=="clarify-hold"){unanswered[turn.QuestionId??m.MessageId]=turn.Sources;continue;}
                if(turn.Sources.Length!=1)continue;
                Episode item;
                if(!episodes.TryGetValue(turn.Sources[0],out item))continue;
                switch(turn.Action){
                    case "hold": item.Held=true;break;
                    case "asked": item.Asked=true;break;
                }
            }
            timeline=new EverydayHistory(recent,episodes.ToDictionary(pair=>pair.Key,pair=>pair.Value.Start),
                rows.Skip(MemoryCycle.ContextBoundary(rows,true)+1).Where(m=>m.When<=user.When));
            foreach(var pair in episodes){
                var e=pair.Value;
                e.Latest=timeline.Detail(pair.Key);
                e.LatestText=timeline.Description(pair.Key);
                e.Days.UnionWith(timeline.Days(pair.Key));
                e.Finished=EverydayClues.Finished(e.LatestText);
            }
            foreach(var refs in unanswered.Values)pendingHolds.UnionWith(refs);
            // A user's request to wait outlives the ordinary seven-day recall window.
            if(rows.Any(m=>m.Everyday!=null && (m.Everyday.Action=="hold" || m.Everyday.Action=="clarify-hold" || m.Everyday.Action=="open-held"))){
                var real=ScopePolicy.Companion(rows);
                var afterReset=real.Skip(MemoryCycle.ContextBoundary(real,true)+1)
                    .Where(m=>m.When<=user.When && m.Scope=="companion" && m.Mine && !m.ContextBlocked &&
                        m.MemoryTier!="removed" && m.RoleplaySessionId==null).ToList();
                var waiting=new HashSet<string>();
                var ambiguous=new Dictionary<string,string[]>();
                foreach(var m in afterReset.Where(m=>m.Everyday!=null && IdentityLedger.Usable(m,rows))){
                    var t=m.Everyday;
                    if(t.QuestionId!=null)ambiguous.Remove(t.QuestionId);
                    if(t.Action=="hold" || t.Action=="open-held")waiting.UnionWith(t.Sources);
                    if(t.Action=="clarify-hold")ambiguous[t.QuestionId??m.MessageId]=t.Sources;
                }
                foreach(var refs in ambiguous.Values)waiting.UnionWith(refs);
                heldRoots.AddRange(afterReset.Where(m=>waiting.Contains(Input(m)) && UsableOpening(m) && IdentityLedger.Usable(m,rows)));
            }
        }

        internal List<Message> Held()
        {
            return heldRoots;
        }

        static string Excerpt(string value)
        {
            string first=Regex.Split(value.Trim(),@"[。！？\r\n]")[0].TrimEnd('，',',');
            if(first.Length>48)first=first.Substring(0,48)+"…";
            return first;
        }
        static string Label(Message row)
        {
            var clauses=Regex.Split(Excerpt(row.Text),@"[，,；;]").Where(s=>s.Trim().Length>0).ToArray();
            if(clauses.Length==0)return Excerpt(row.Text);
            string first=clauses[0];
            if(clauses.Length>1 && first.Length<=12 && (first.Length<=5 || Regex.IsMatch(first,@"^我(?:刚刚?|正在|最近在|这几天在|在|今天在)")))
                first+="，"+clauses[1];
            return first.Length>40?first.Substring(0,40)+"…":first;
        }
        static string ProgressDetail(string text)
        {
            var clauses=Regex.Split(text.Trim().TrimEnd('。','！','!'),@"[，,。；;！？\r\n]+")
                .Select(s=>s.Trim()).Where(s=>s.Length>0).ToList();
            // Keep qualifiers and negations. A short trailing “好像顺了” needs
            // the preceding action to explain what actually changed.
            if(clauses.Count>1 && EverydayClues.PointsBack(clauses[0]) &&
                !Regex.IsMatch(clauses[0],@"换了|试了|改了|终于|结果|已经|我把"))
                clauses.RemoveAt(0);
            string detail=string.Join("，",clauses.Skip(Math.Max(0,clauses.Count-2)));
            return detail.Length<=68?detail:detail.Substring(0,65)+"…";
        }

        static void Bind(Message user,string action,IEnumerable<Episode> targets,Message question)
        {
            var refs=targets.Select(e=>Input(e.Start)).ToArray();
            user.Everyday=new EverydayTurn{Action=action,Sources=refs,QuestionId=question==null?null:question.MessageId};
        }
        static List<Episode> Matches(IEnumerable<Episode> items,string query,bool allowBroad,bool distinguish=false)
        {
            // An explicit unfamiliar name before “那…” is a constraint. A lone
            // remaining item sharing the generic noun is not the named item.
            var named=Regex.Match(query,@"^(?:之前|上次|上回|昨天|前天|上礼拜|上周)?(?<name>[^，,。？?]{2,12}?)(?:那[张叠场份盏盆]|的那)");
            if(distinguish && named.Success){
                string name=named.Groups["name"].Value;
                if(EverydayClues.Subject(name)==null && !Regex.IsMatch(name,@"^是|我|你|这|那|起来|弄|做|修|画|试|改|说|放|收|刚才|前天|昨天|之前"))
                    items=items.Where(item=>item.Start.Text.Contains(name));
            }
            var ranked=items.Select(item=>new {
                Item=item, Score=Math.Max(EverydayClues.MatchScore(query,item.Start.Text),
                    item.Start==item.Latest?0:EverydayClues.MatchScore(query,item.LatestText))
            }).OrderByDescending(x=>x.Score).ToList();
            if(ranked.Count==0)return new List<Episode>();
            if(distinguish && ranked.Count>1){
                string label=EverydayClues.Referent(query);
                var separator=Regex.Match(label,@"[那这的]");
                if(separator.Index>=2 && !Regex.IsMatch(label,@"^(?:我|是|你|昨|前天)"))label=label.Substring(0,separator.Index);
                var terms=EverydayClues.Grams(label);
                var unique=ranked.Where(r=>r.Score>0).SelectMany(r=>EverydayClues.Grams(r.Item.Start.Text)
                    .Where(terms.Contains).Select(term=>new {term,r.Item}))
                    .GroupBy(x=>x.term).Where(group=>group.Count()==1)
                    .Select(group=>group.First().Item).Distinct().ToList();
                if(unique.Count==1)return unique;
            }
            int best=ranked[0].Score;
            if(best==0)return allowBroad?ranked.Select(x=>x.Item).ToList():new List<Episode>();
            return ranked.Where(x=>x.Score>0 && x.Score*5>=best*4).Select(x=>x.Item).ToList();
        }

        string RespondTo(Message user,Episode item,string action,Message question)
        {
            var detail=question??user;
            DateTime? asOf=null;
            if(action=="recall" && !Regex.IsMatch(detail.Text,@"今天|现在|如今|目前|最新|后来")){
                var date=Regex.Match(detail.Text,@"(?<!之)前天|昨天|昨晚|昨儿");
                if(date.Success)asOf=Day(detail).AddDays(date.Value=="前天"?-2:-1);
            }
            var fact=asOf.HasValue?timeline.Detail(Input(item.Start),asOf):item.Latest;
            if(action=="update" && EverydayClues.Finished(detail.Text))action="finish";
            Bind(user,action,new[]{item},question);
            user.ContextSources=new[]{Input(item.Start)};
            var evidence=new List<string>{IdentityLedger.Reference(item.Start)};
            if(fact!=null && (action=="recall" || action=="update" || action=="finish"))evidence.Add(IdentityLedger.Reference(fact));
            if(fact!=null)evidence.AddRange(timeline.Supports(Input(item.Start),asOf));
            if(question!=null && action!="hold")evidence.Add(question.MessageId+"@input");
            user.LocalRecallSources=evidence.Distinct().ToArray();
            if(action=="hold")return "好，等你想说的时候再说。";
            if(action=="correct"){
                var latest=Regex.Replace(Excerpt(detail.Text),@"^(?:我(?:刚才|刚|上次)?(?:说错了|记错了)|更正一下)[，,]\s*","");
                return "嗯，按你刚说的「"+latest+"」记。";
            }
            if(action=="recall"){
                string summary=timeline.Description(Input(item.Start),asOf);
                return string.IsNullOrWhiteSpace(summary)?"这件事我能对上，但那一步的具体进展我还说不准。":
                    "你上次说的是「"+Excerpt(summary)+"」。";
            }
            string previous="我记得你上回说「"+Label(item.Start)+"」。";
            string change=ProgressDetail(detail.Text);
            string original=change;
            if(change.Contains("你"))return previous+"这回你说「"+original+"」。";
            if(change.StartsWith("我"))change="你"+change.Substring(1);
            if(Regex.IsMatch(change,@"^(?:现在|今天|这回|这次|刚才)我"))change=Regex.Replace(change,@"^(现在|今天|这回|这次|刚才)我","$1你");
            if(change.Contains("我"))return previous+"这回你说「"+original+"」。";
            string present=Regex.IsMatch(change,@"^(今天|这回|这次|现在|刚才)")?change:"这回"+change;
            if(action=="finish")return previous+present+"。这一步弄好也不容易。";
            return previous+present+"啊。";
        }

        string Clarify(Message user,List<Episode> choices,string action,Message original)
        {
            var candidates=choices.OrderBy(e=>e.Start.When).ToList();
            Bind(user,"clarify-"+action,candidates,original);
            user.LocalRecallSources=candidates.Select(e=>IdentityLedger.Reference(e.Start)).ToArray();
            if(candidates.Count==1)return "你说的是上回「"+Label(candidates[0].Start)+"」那件事吗？";
            return "我想到了几件事。你指的是"+string.Join("，还是",candidates.Take(4).Select(e=>"「"+Label(e.Start)+"」"))+
                (candidates.Count>4?"，还是其中另外一件？":"？");
        }

        internal string Suggest(Message user,List<Message> suggested)
        {
            if(Unresolved==null || suggested==null)return null;
            var ids=new HashSet<string>(suggested.Select(Input));
            var choices=Unresolved.Where(m=>ids.Contains(Input(m))).Select(m=>episodes[Input(m)]).ToList();
            return choices.Count==0?null:Clarify(user,choices,unresolvedAction,null);
        }

        static readonly Regex FromTo=new Regex(@"^(?<clue>.*?)(?:不是|不属于)(?<old>[^，,。！？]{1,40})[，,]\s*(?:而是|其实是|应该是|是)(?<new>[^，,。！？]{1,40})[。！! ]*$");
        static readonly Regex ToFrom=new Regex(@"^(?<clue>.*?)(?:其实我说的是|我说的是|我指的是|其实是|应该是|归到)(?<new>[^，,。！？]{1,40})[，,]\s*不是(?<old>[^，,。！？]{1,40})[。！! ]*$");
        static readonly Regex AttributeContrast=new Regex(@"^(?<heading>.*?)(?:其实|实际(?:上)?|应该)?(?<attribute>(?:[夹用贴涂绑缠垫扣系装放穿选换拿刷印写]上?的|颜色|材质|尺寸|型号|位置|厚度|长度|大小))(?:其实|实际(?:上)?|应该)?是(?<value>[^，,。！？?!]{1,28})[，,]\s*(?:并)?不是(?<old>[^，,。！？?!]{1,28})[。！! ]*$");
        static bool NamesItem(Episode item,string name)
        {
            var subject=EverydayClues.Subject(item.Start.Text);
            if(subject!=null)return EverydayClues.MatchScore(name,subject)>=20;
            var opening=Regex.Split(item.Start.Text,@"[，,。]")[0];
            return name.Length>=2 && (opening.StartsWith(name,StringComparison.Ordinal) ||
                Regex.IsMatch(opening,@"^.{1,10}的"+Regex.Escape(name)));
        }
        string CorrectAttribute(Message user,Message focus)
        {
            var change=AttributeContrast.Match(user.Text);
            if(!change.Success)return null;
            string heading=Regex.Replace(change.Groups["heading"].Value.Trim('，',',',' '),
                @"^(?:(?:说回|关于|对了|更正一下|我(?:刚才|之前)?(?:说错了|记错了)|刚才|其实)[，, ]*)+","").Trim('，',',',' ');
            var pool=OnMentionedDay(episodes.Values,user).ToList();
            string value=change.Groups["value"].Value.Trim(), old=change.Groups["old"].Value.Trim();
            if(change.Groups["attribute"].Value.EndsWith("的")){
                var from=pool.Where(e=>NamesItem(e,old)).ToList();
                var to=pool.Where(e=>NamesItem(e,value)).ToList();
                if(from.Count>0 && to.Count>0 && !from.Any(to.Contains)){
                    user.LocalRecallSources=new string[0];
                    if(from.Count!=1 || to.Count!=1 || EverydayClues.Grams(heading).Count==0)
                        return "你说的是另一件事。要改到那件上的是之前说的哪一步？";
                    return MoveProgress(user,from[0],to[0],heading);
                }
            }
            List<Episode> choices;
            if(heading.Length>0 && !EverydayClues.IsBroad(heading)){
                // The named item takes precedence over the last item discussed.
                choices=Matches(pool.Where(e=>!EverydayClues.DifferentQualifier(heading,e.Start.Text)),heading,false,true);
            }else{
                // A shared part is evidence for every item that has it. Do not rank
                // items by the new value, which the speaker may never have used before.
                var values=EverydayClues.Grams(value);
                values.UnionWith(EverydayClues.Grams(old));
                choices=pool.Where(e=>values.Overlaps(EverydayClues.Grams(e.Start.Text)) ||
                    values.Overlaps(EverydayClues.Grams(e.LatestText??""))).ToList();
                string previous=Regex.Replace(old,@"(?:色)?的$","").Trim();
                var oldEvidence=pool.Where(e=>previous.Length>0 && (e.Start.Text.Contains(previous) ||
                    (e.LatestText??"").Contains(previous))).ToList();
                choices=choices.Union(oldEvidence).ToList();
                if(focus!=null){
                    var turn=focus.Everyday;
                    string id=turn==null?Input(focus):turn.Sources!=null && turn.Sources.Length==1 &&
                        (turn.Action=="update" || turn.Action=="finish" || turn.Action=="correct" || turn.Action=="recall")?turn.Sources[0]:null;
                    var anchor=pool.SingleOrDefault(e=>Input(e.Start)==id);
                    if(anchor!=null){
                        if(oldEvidence.Contains(anchor))return RespondTo(user,anchor,"correct",null);
                        if(!choices.Contains(anchor))choices.Add(anchor);
                    }
                }
                if(choices.Count>0)return Clarify(user,choices,"correct",null);
            }
            if(choices.Count==1)return RespondTo(user,choices[0],"correct",null);
            if(choices.Count>1)return Clarify(user,choices,"correct",null);
            user.Everyday=new EverydayTurn{Action="unresolved-correct",Sources=new string[0]};
            user.LocalRecallSources=new string[0];
            return "你说的是哪件事上的这个细节？";
        }
        string Reassign(Message user)
        {
            var change=FromTo.Match(user.Text);
            if(!change.Success)change=ToFrom.Match(user.Text);
            if(!change.Success)return null;
            var from=Matches(episodes.Values,change.Groups["old"].Value,false,true);
            var to=Matches(episodes.Values,change.Groups["new"].Value,false,true);
            if(from.Count==0 && to.Count==0)return null;
            user.LocalRecallSources=new string[0];
            if(from.Count!=1 || to.Count!=1 || from[0]==to[0])
                return "我还没法确定这条进展原来记在哪一件、该换到哪一件。你能各说一个辨认得出的细节吗？";
            return MoveProgress(user,from[0],to[0],change.Groups["clue"].Value);
        }
        string MoveProgress(Message user,Episode from,Episode to,string clue)
        {
            string oldRoot=Input(from.Start), newRoot=Input(to.Start);
            var marker=timeline.FindMove(oldRoot,clue);
            if(marker==null || timeline.Owner(marker.MessageId)!=oldRoot)
                return "我找不到唯一一条可以改归属的进展。你想移的是之前说过的哪一步？";
            user.Everyday=new EverydayTurn{Action="reassign",Sources=new[]{newRoot},ReplacesId=marker.MessageId};
            user.ContextSources=new[]{oldRoot,newRoot,Input(marker)};
            user.LocalRecallSources=user.ContextSources;
            return "好，刚才说的那一步改记到「"+Label(to.Start)+"」这件事上了。";
        }

        static bool Ordinary(Message u)
        {
            string text=u.Text;
            // Users sometimes quote their own earlier words to identify a moved
            // update. Keep checking the words inside for privacy, reported speech
            // and other scopes. All other quotations retain the ordinary exclusion.
            if(FromTo.IsMatch(text) || ToFrom.IsMatch(text))
                text=Regex.Replace(text,@"^(?<lead>(?:我(?:刚才|上次)?说|刚才(?:我)?说)(?:的|过)?)[“「](?<fact>[^”」“「]{2,80})[”」]","${lead}${fact}");
            return u.Scope=="companion" && u.RoleplaySessionId==null && u.PhotoPreviews==null &&
                u.Text.Length>0 && u.Text.Length<=350 && !MemoryCycle.Control(u.Text) && !FollowUps.IsSchedule(u.Text) &&
                !PreferenceMemory.IsEdit(u.Text) && !PreferenceMemory.IsLookup(u.Text) && !EverydayClues.Excluded(text);
        }
        internal string Respond(Message user,List<Message> rows,Message shown)
        {
            if(!Ordinary(user))return null;
            string q=user.Text;
            bool hold=EverydayCare.WantsHold(q);
            if(hold && UsableOpening(user) && !episodes.Values.Any(e=>EverydayClues.MatchScore(q,e.Start.Text)>0)){
                user.Everyday=new EverydayTurn{Action="open-held",Sources=new[]{Input(user)}};
                user.LocalRecallSources=new string[0];
                return "好，等你想说的时候再说。";
            }
            if(episodes.Count==0)return null;
            var current=rows.LastOrDefault(m=>m.Mine && !m.ConsoleEvent && ScopePolicy.IsCompanion(m));
            Message focus=shown!=null && current!=null && current.MessageId==shown.MessageId && visible.ContainsKey(shown.MessageId)?shown:null;
            string attributed=CorrectAttribute(user,focus);
            if(attributed!=null)return attributed;
            string moved=Reassign(user);
            if(moved!=null)return moved;
            focus=EarlierQuestion(rows,focus,q);
            bool correction=Correction.IsMatch(q);
            bool ask=Status.IsMatch(q), named=EverydayClues.NamedProgress(q), progress=named || EverydayClues.Continuation(q);
            string action=hold?"hold":correction?"correct":ask?"recall":"update";
            Message question=null;
            IEnumerable<Episode> pool=episodes.Values;
            bool broad=EverydayClues.IsBroad(q);
            bool missing=focus!=null && focus.Everyday!=null && focus.Everyday.Action.StartsWith("unresolved-");
            bool pending=focus!=null && focus.Everyday!=null && (missing || focus.Everyday.Action.StartsWith("clarify-"));
            if(pending && Declines.IsMatch(q.Trim())){
                if(focus.Everyday.Action=="clarify-hold")
                    user.Everyday=new EverydayTurn{Action="dismiss-hold",Sources=new string[0],QuestionId=focus.Everyday.QuestionId??focus.MessageId};
                user.LocalRecallSources=new string[0];
                return "好，这几件我先放下。";
            }
            bool yes=Regex.IsMatch(q.Trim(),@"^(?:是|对|嗯|没错|正是|就是)(?:的|啊|呀|嗯|它|那件|那个|这个|那回事|这一件|就是[那这]个|就是它|，就是它)*[。！!，, ]*$");
            var available=pending?(missing?OnMentionedDay(episodes.Values.Where(e=>e.Start.When<=focus.When),focus):
                focus.Everyday.Sources.Where(episodes.ContainsKey).Select(r=>episodes[r])):Enumerable.Empty<Episode>();
            bool answering=pending && q.Length<=54 && !hold && !correction &&
                (yes || ReturnsToQuestion.IsMatch(q) || BriefReference.IsMatch(q) || Regex.IsMatch(q,@"^(?:我说|我指|指的是|是.{1,24})|(?:的|那[处圈盆件块条])呀?[。！! ]*$") ||
                 !progress && !ask && q.TrimEnd('。','！','!').Length<=14 && available.Any(e=>EverydayClues.MatchScore(q,e.Start.Text)>=7));
            if(answering){
                question=focus;
                if(focus.Everyday.QuestionId!=null && !visible.TryGetValue(focus.Everyday.QuestionId,out question))
                    return "之前那句进展已经找不到了。你愿意再说一遍吗？";
                action=focus.Everyday.Action.Substring(focus.Everyday.Action.IndexOf('-')+1);
                pool=available;
            }else if(!hold && !correction && !ask && !progress){
                var eligible=pool.Where(e=>!e.Held && !e.Asked && !e.Finished && !pendingHolds.Contains(Input(e.Start))).Select(e=>e.Start).ToList();
                string reply=EverydayCare.Prompt(user,rows,eligible);
                if(reply!=null)user.Everyday.Sources=user.Everyday.Sources.Select(r=>r.Split('@')[0]+"@input").ToArray();
                return reply;
            }else{
                pool=OnMentionedDay(pool,user);
            }
            // The first clause can introduce a second undertaking. A later
            // “那次” or a shared obstacle must not merge it into the first.
            if(!answering && !hold && !ask && !correction && UsableOpening(user)){
                string heading=Regex.Split(q,@"[，,。；;]")[0];
                var possible=pool.Where(e=>EverydayClues.MatchScore(heading,e.Start.Text)>0).ToList();
                if(possible.Count>0 && possible.All(e=>EverydayClues.DifferentQualifier(heading,e.Start.Text)))return null;
                if(!EverydayClues.PointsBack(heading) && !Regex.IsMatch(heading,@"^(?:[我这那它]|后来|刚才|又|还是|接着|原先|总算|终于)")){
                    // In “X 也…”, X names the parallel undertaking. A shared suffix
                    // between two names does not establish that they are the same.
                    var parallel=Regex.Match(heading,@"^(?<name>[^也，,]{2,20}?)也");
                    if(parallel.Success && !pool.Any(e=>e.Start.Text.Contains(parallel.Groups["name"].Value)))return null;
                    if(!pool.Any(e=>EverydayClues.MatchScore(heading,e.Start.Text)>=5 ||
                        e.Latest!=e.Start && EverydayClues.MatchScore(heading,e.LatestText)>=5))return null;
                }
            }
            if(answering && missing && yes){
                user.Everyday=new EverydayTurn{Action="unresolved-"+action,Sources=new string[0],QuestionId=question.MessageId};
                user.LocalRecallSources=new string[0];
                return "我还不知道你指的是哪件事。能说说当时在弄什么吗？";
            }
            if(answering && yes && focus.Everyday.Sources.Length!=1){
                var offered=pool.ToList();
                return offered.Count==0?"眼下找不到刚才那几件事了。":Clarify(user,offered,action,question);
            }
            var choices=answering && yes?pool.ToList():Matches(pool,q,broad && !answering,
                answering || correction || ask || named && !EverydayClues.PointsBack(EverydayClues.Referent(q)));
            if(answering && !missing){
                var ordinal=Regex.Match(q.Trim(),@"^(?:我指的是|我说的是|是)?第([一二三四1-4])(?:个|件|项|条|段)(?:吧)?[。！! ]*$");
                if(ordinal.Success){
                    char number=ordinal.Groups[1].Value[0];
                    int index=char.IsDigit(number)?number-'1':"一二三四".IndexOf(number);
                    choices=pool.Where(e=>index<focus.Everyday.Sources.Length && Input(e.Start)==focus.Everyday.Sources[index]).ToList();
                }
            }
            if((correction || hold) && choices.Count==0 && focus!=null && (broad ||
                Regex.IsMatch(q,@"^(?:我(?:刚才|刚|前面)?(?:说错了|记错了)|等我自己说|这[个件]|先别问|其实还没)"))){
                var refs=focus.Everyday==null?new[]{Input(focus)}:focus.Everyday.Sources;
                choices=pool.Where(e=>refs.Contains(Input(e.Start))).ToList();
            }
            if(choices.Count==0){
                if(answering){
                    var remaining=pool.ToList();
                    if(missing || remaining.Count==0){
                        user.Everyday=new EverydayTurn{Action="unresolved-"+action,Sources=new string[0],QuestionId=question.MessageId};
                        user.LocalRecallSources=new string[0];
                        return "我还对不上这段，能再说个当时的细节吗？";
                    }
                    return Clarify(user,remaining,action,question);
                }
                if(!hold && !correction && EverydayClues.PointsBack(q) && pool.Any()){
                    Unresolved=pool.Select(e=>e.Start).ToList();
                    unresolvedAction=action;
                    user.Everyday=new EverydayTurn{Action="unresolved-"+action,Sources=new string[0]};
                    user.LocalRecallSources=new string[0];
                    return "我还没对上你说的是哪件事。能提醒我，上回聊到的是什么吗？";
                }
                return null;
            }
            if(choices.Count>1){
                return Clarify(user,choices,action,question);
            }
            if(!answering && !broad && !hold && !correction &&
                Math.Max(EverydayClues.MatchScore(q,choices[0].Start.Text),EverydayClues.MatchScore(q,choices[0].LatestText))<5)
                return Clarify(user,choices,action,null);
            return RespondTo(user,choices[0],action,question);
        }

        internal static void ValidateNew(Message m,Dictionary<string,Message> prior)
        {
            var t=m.Everyday;
            if(t==null)return;
            if(t.Action=="reassign"){
                Message previous,target;
                if(!m.Mine || m.ConsoleEvent || m.Scope!="companion" || m.RoleplaySessionId!=null || t.QuestionId!=null ||
                    t.ReplacesId==null || !prior.TryGetValue(t.ReplacesId,out previous) || previous.Everyday==null ||
                    !new[]{"update","finish","correct"}.Contains(previous.Everyday.Action) || !previous.Mine || previous.Scope!="companion" ||
                    previous.ContextBlocked || previous.MemoryTier=="removed" || t.Sources==null || t.Sources.Length!=1 ||
                    t.Sources[0]==null || !prior.TryGetValue(t.Sources[0].Split('@')[0],out target) || t.Sources[0]!=Input(target) ||
                    !UsableOpening(target) || !target.Mine || target.ContextBlocked || target.MemoryTier=="removed" ||
                    m.ContextSources==null || !m.ContextSources.Contains(Input(previous)) || !m.ContextSources.Contains(Input(target)))
                    throw new ConversationConflictException();
                return;
            }
            if(t.ReplacesId!=null)throw new ConversationConflictException();
            if(t.Action=="dismiss-hold"){
                Message asked;
                if(!m.Mine || m.Scope!="companion" || m.ConsoleEvent || m.RoleplaySessionId!=null ||
                    t.Sources==null || t.Sources.Length!=0 || t.QuestionId==null || !prior.TryGetValue(t.QuestionId,out asked) ||
                    asked.ContextBlocked || asked.Everyday==null || asked.Everyday.Action!="clarify-hold")throw new ConversationConflictException();
                return;
            }
            if(t.Action=="unresolved-recall" || t.Action=="unresolved-update" || t.Action=="unresolved-correct"){
                Message first;
                if(!m.Mine || m.ConsoleEvent || m.Scope!="companion" || m.RoleplaySessionId!=null || t.Sources==null || t.Sources.Length!=0 ||
                    t.QuestionId!=null && (!prior.TryGetValue(t.QuestionId,out first) || first.ContextBlocked || first.Everyday==null ||
                    !(first.Everyday.Action==t.Action || first.Everyday.Action.StartsWith("clarify-"))))throw new ConversationConflictException();
                return;
            }
            if(t.Action=="open-held" && m.Mine && !m.ConsoleEvent && UsableOpening(m) && EverydayCare.WantsHold(m.Text) &&
                t.QuestionId==null && t.Sources!=null && t.Sources.SequenceEqual(new[]{Input(m)}))return;
            bool multiple=t.Action!=null && t.Action.StartsWith("clarify-");
            string action=multiple?t.Action.Substring(8):t.Action;
            if(!m.Mine || m.ConsoleEvent || m.Scope!="companion" || m.RoleplaySessionId!=null ||
                !new[]{"asked","hold","update","correct","finish","recall"}.Contains(action) ||
                t.Sources==null || t.Sources.Length==0 || !multiple && t.Sources.Length!=1 ||
                t.Sources.Distinct().Count()!=t.Sources.Length)
                throw new InvalidDataException("这轮日常对话缺少有效的来源。");
            foreach(string reference in t.Sources){
                Message root;
                if(reference==null || !reference.EndsWith("@input") || !prior.TryGetValue(reference.Substring(0,reference.Length-6),out root) ||
                    root.ContextBlocked || root.MemoryTier=="removed" || !UsableOpening(root))
                    throw new ConversationConflictException();
            }
            if(t.QuestionId!=null){
                Message question;
                if(!prior.TryGetValue(t.QuestionId,out question) || question.ContextBlocked || question.Everyday==null)
                    throw new ConversationConflictException();
                bool openQuestion=question.Everyday.Action.StartsWith("unresolved-");
                if(openQuestion && t.Sources.Any(r=>prior[r.Split('@')[0]].When>question.When) ||
                    !openQuestion && (!question.Everyday.Action.StartsWith("clarify-") || t.Sources.Except(question.Everyday.Sources).Any()))
                    throw new ConversationConflictException();
            }
        }
    }
}
