using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal sealed class DiaryConflictException : InvalidOperationException
    {
        internal DiaryConflictException():base("这段日记已经移除或暂停。"){}
    }

    [DataContract]
    public sealed class DiaryTurn
    {
        [DataMember] public string Action;
        [DataMember] public string[] Sources;
        [DataMember(EmitDefaultValue=false)] public string Value;
    }

    internal static class DiaryRecall
    {
        static readonly Regex RecallCue=new Regex(@"日记|还记得|记不记得|记得.{0,6}吗|叫什么来着|当时|那次|那天|上回|上次|之前.{0,12}(?:的|那)|我又|我重新|那[艘幅本只首张棵辆座个盏把件]");
        static readonly Regex Forget=new Regex(@"^(?:请|麻烦你)?(?:把(?<q>.+?)(?:忘了吧|忘掉|忘了|忘记)|(?:忘掉|忘记)(?<q>.+?))(?:吧|好了)?[。！!]*$");
        static readonly Regex Omit=new Regex(@"^(?:请)?(?:把|将)(?<q>.+?)从(?:你的)?日记(?:本)?里?(?:移除|删掉|删除|划掉)[。！!]*$|^(?:请)?(?:从(?:你的)?日记(?:本)?里?)(?:移除|删掉|删除|划掉)(?<q>.+?)[。！!]*$");
        static readonly Regex Correction=new Regex(@"^(?:更正(?:一下)?(?:日记|那页日记)|日记里(?:我|你)?记错了)[：:,，]\s*(?<value>.+)$|^(?:我(?:刚才|上次)?(?:说错了|记错了)[，,]\s*)?(?<name>(?:它|那[艘辆只盏幅棵座本把][^，。！？]{1,10}?)(?:其实|应该|现在)?叫)(?<new>[^，。！？?!]{1,24})[。！!]*$");
        static readonly Regex Pair=new Regex(@"^(?:不是|把)?[「“]?([^，,「」“”]{1,30}?)[」”]?(?:[，,]是|改成|更正为)[「“]?([^，,「」“”]{1,30}?)[」”]?[。！!]*$");
        static readonly Regex NameAtEnd=new Regex(@"(?:取名(?:叫|为)?|起名(?:叫|为)?|名字(?:是|叫)|名叫|叫作|叫做|叫|命名为)[「“]?([^，,。！？；;「」“”]{1,24})[」”]?[。！!]*$");
        static readonly Regex Clarify=new Regex(@"^(?:我指|我是说|我说的|就是|是那|是[第较]|第[一二三四五六七八九十\d]|[^，。？！?!]{1,24}(?:那[个件艘张本幅只页次]|那条|那段|的那个|的那页))[。！!]?");
        static readonly Regex Filler=new Regex(@"你还记不记得|你还记得|还记得|记不记得|记得|日记本?|回忆|里面|以前|之前|上次|上回|那天|当时|那次|那时候|今天|昨天|前天|后来|叫什么来着|叫什么|来着|我们|记下|说过|写过|那件事|这件事|这段|那段|那页|那条|我指的是|我说的是|它其实|终于|总算|现在|曾经|告诉你|关于|名字|给它|刚刚|已经|重新|我又|那[艘幅本只首张棵辆座个盏把]|[我你她他的了呢吗呀着又也把给和在是有]");
        static string Normal(string s){return (s??"").ToLowerInvariant().Replace("小舟","船").Replace("小船","船").Replace("单车","自行车").Replace("自行车","脚踏车").Replace("手稿","画稿");}
        static HashSet<string> Terms(string s)
        {
            var result=new HashSet<string>();
            foreach(Match part in Regex.Matches(Filler.Replace(Normal(s)," "),@"[\p{IsCJKUnifiedIdeographs}]+|[a-z0-9]+")){
                string w=part.Value;
                if(w[0]<128){if(w.Length>=2)result.Add(w);continue;}
                for(int i=0;i<w.Length;i++){
                    if("船舟猫狗桥钟灯琴画伞树棋".Contains(w[i]))result.Add(w[i].ToString());
                    for(int n=2;n<=4 && i+n<=w.Length;n++)result.Add(w.Substring(i,n));
                }
            }
            return result;
        }
        static int Score(HashSet<string> tokens,string body)
        {
            var terms=Terms(body);
            return tokens.Where(terms.Contains).Sum(t=>t.Length*t.Length);
        }
        static bool Anaphora(string s){return Regex.IsMatch(s,@"^(?:它|这件事|那件事|这一段|那一段|这段|那段|这条|那条|这一条|那一条|这页|那页)(?:吧|了)?[。！!]*$");}
        static string Clip(string s){return s.Length<=52?s:s.Substring(0,52)+"…";}
        // Explicit identifying clues constrain candidates before any fuzzy ranking.
        sealed class SubjectClues
        {
            readonly string name, qualifier, kind, query;
            internal SubjectClues(string text)
            {
                query=text;
                var named=Regex.Match(text,@"(?:取名为|名字是|名叫|名为|叫作|叫做|叫)[「“]?([^，,。！？?「」“”的]{1,24}?)(?=[」”]|的)");
                if(named.Success && !named.Groups[1].Value.StartsWith("什么")){
                    name=named.Groups[1].Value;
                    var noun=Regex.Match(text.Substring(named.Index+named.Length),@"^[」”]?的(.{1,8}?)(?=吗|呢|怎么样|刷|修|补|还在|是否|后来|[。！？？，,?]|$)");
                    if(noun.Success && !Regex.IsMatch(noun.Groups[1].Value,@"^(?:那|这|事|名字|时候|问题)"))kind=Normal(noun.Groups[1].Value);
                }
                var located=Regex.Match(text,@"([^，,。！？?]+?)(?:的)?[那这][艘幅只棵辆座盏栋幢]");
                if(located.Success && !Regex.IsMatch(located.Groups[1].Value,@"[了过着]$")){
                    qualifier=Qualifier(located.Groups[1].Value);
                }
            }
            static string Qualifier(string text)
            {
                var terms=Filler.Replace(Normal(text)," ").Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
                string value=terms.LastOrDefault();
                if(value!=null && value.Length>2 && value.EndsWith("里"))value=value.Substring(0,value.Length-1);
                return value!=null && value.Length>=2?value:null;
            }
            internal bool Fits(string body)
            {
                if(qualifier!=null && !Normal(body).Contains(qualifier))return false;
                var declared=NameAtEnd.Match(body);
                if(kind!=null && !Normal(declared.Success?body.Substring(0,declared.Index):body).Contains(kind))return false;
                if(name==null){
                    if(declared.Success){
                        int at=query.IndexOf("的"+declared.Groups[1].Value,StringComparison.Ordinal);
                        if(at>0){
                            string place=Qualifier(query.Substring(0,at));
                            if(place!=null && !Normal(body).Contains(place))return false;
                        }
                    }
                    return true;
                }
                return declared.Success?declared.Groups[1].Value==name:body.Contains(name);
            }
            internal bool Explicit {get{return name!=null || qualifier!=null;}}
        }
        static List<DiaryPassage> Find(IEnumerable<DiaryPassage> pages,string text,bool suggestions=false)
        {
            var tokens=Terms(text);
            var clues=new SubjectClues(text);
            if(!suggestions)pages=pages.Where(p=>clues.Fits(p.Topic));
            var scored=pages.Select(p=>new {page=p,score=Score(tokens,p.Topic)}).Where(x=>x.score>0).OrderByDescending(x=>x.score).ToList();
            if(scored.Count==0)return new List<DiaryPassage>();
            return scored.Where(x=>x.score==scored[0].score || (scored[0].score>=8 && x.score>=scored[0].score*0.8)).Select(x=>x.page).ToList();
        }
        static string MentionedDay(string text,DateTime when)
        {
            var date=Regex.Match(text,@"\d{4}-\d{2}-\d{2}");
            if(date.Success)return date.Value;
            var relative=Regex.Match(text,"前天|昨天|今天");
            if(!relative.Success)return null;
            int days=relative.Value=="前天"?-2:relative.Value=="昨天"?-1:0;
            return when.ToLocalTime().Date.AddDays(days).ToString("yyyy-MM-dd");
        }
        static List<DiaryPassage> Locate(IEnumerable<DiaryPassage> pages,string text,string action,DateTime when)
        {
            if(action!="forget" && action!="omit")return Find(pages,text);
            // Withdrawal requires every supplied identifying clue to agree. Approximate
            // ranking is still useful for ordinary recollection.
            string day=MentionedDay(text,when);
            if(day!=null){
                pages=pages.Where(p=>p.Day==day);
                text=text.Replace(day," ");
            }
            var clues=Regex.Matches(Filler.Replace(Normal(text)," "),@"[\p{L}\p{Nd}]+")
                .Cast<Match>().Select(m=>m.Value).ToArray();
            return pages.Where(p=>{
                string topic=Filler.Replace(Normal(p.Topic),"");
                return clues.Length>0 && clues.All(topic.Contains);
            }).ToList();
        }
        static string Set(Message u,string action,List<DiaryPassage> pages,string value,string answer){
            u.DiaryTurn=new DiaryTurn{Action=action,Sources=pages.Select(p=>p.SourceId).ToArray(),Value=value};return answer;
        }
        // Bind against the entries present when the appointment was made.
        internal static string ReminderSource(List<Message> earlier,string topic,out bool ambiguous)
        {
            ambiguous=false;
            if(string.IsNullOrWhiteSpace(topic))return "";
            var prior=earlier.LastOrDefault(m=>m.Mine && !m.ConsoleEvent);
            if(prior!=null && Regex.IsMatch(topic,@"^(?:这件事|那件事|它)(?:的|怎么|进展|后来|完成|做好|$)")){
                if(prior.DiaryTurn!=null && prior.DiaryTurn.Action=="recall" && prior.DiaryTurn.Sources.Length==1)return prior.DiaryTurn.Sources[0];
                if(prior.DiaryDay!=null)return prior.MessageId;
            }
            var retired=new HashSet<string>(earlier.Where(m=>m.DiaryTurn!=null && (m.DiaryTurn.Action=="edit" || m.DiaryTurn.Action=="forget")).SelectMany(m=>m.DiaryTurn.Sources));
            var matches=new List<string>();int best=0;
            var query=Terms(topic);
            var clues=new SubjectClues(topic);
            foreach(var row in earlier.Where(m=>m.Mine && !m.ConsoleEvent && m.DiaryDay!=null && !retired.Contains(m.MessageId))){
                string detail=row.DiaryFactText ?? (row.DiaryTurn!=null?row.DiaryTurn.Value:PersonalBooks.Payload(row.Text) ?? row.Text);
                if(string.IsNullOrEmpty(detail) || !clues.Fits(detail))continue;
                var name=NameAtEnd.Match(detail);
                var overlap=Terms(detail).Intersect(query).ToList();
                int score=0;
                if(name.Success && name.Groups[1].Length>=2 && topic.Contains(name.Groups[1].Value)){
                    if(!MentionsNamedSubject(topic,name.Groups[1].Value,detail.Substring(0,name.Index)))continue;
                    score=3;
                }
                else if(overlap.Any(t=>t.Length>=4) || overlap.Any(t=>t.Length>=2 && overlap.Any(v=>v.Length>=2 && !t.Contains(v) && !v.Contains(t))))score=2;
                else if(Regex.IsMatch(topic,"那[艘幅盏辆棵]|那[只座把本]|这[艘幅盏辆棵]") && overlap.Any(t=>t.Length>0))score=1;
                if(score==0 || score<best)continue;
                if(score>best){matches.Clear();best=score;}
                matches.Add(row.MessageId);
            }
            ambiguous=matches.Count>1;
            return matches.Count==1?matches[0]:"";
        }

        static bool MentionsNamedSubject(string topic,string name,string subject)
        {
            // A name may start a longer noun ("晚潮出版社"). Require a boundary,
            // a predicate, or an object designation present in the source.
            return Regex.Matches(topic,Regex.Escape(name)).Cast<Match>()
                .Any(m=>NamesSubjectAt(topic,m,subject));
        }

        static bool NamesSubjectAt(string topic,Match name,string subject)
        {
            string tail=topic.Substring(name.Index+name.Length);
            if(Regex.IsMatch(tail,@"^(?:$|[\s，,。？！?！的是否把]|怎么样|好了|做好|刷|补|修|完成|拿到|到没|还在|还好|有没有|弄好|做完|开了|到了)"))return true;
            var noun=Regex.Match(tail,@"^[\p{L}]{1,12}?(?=的|是否|怎么|有没|好了|做完|[，,。？?]|$)");
            return noun.Success && subject.Contains(noun.Value);
        }

        internal static string RenamedTopic(string before,string after,string topic)
        {
            var a=NameAtEnd.Match(before??"");var b=NameAtEnd.Match(after??"");
            if(!a.Success || !b.Success)return null;
            var old=a.Groups[1];var updated=b.Groups[1];
            if(old.Value==updated.Value || before.Remove(old.Index,old.Length)!=after.Remove(updated.Index,updated.Length))return null;
            string subject=before.Substring(0,a.Index);
            return Regex.Replace(topic,Regex.Escape(old.Value),m=>NamesSubjectAt(topic,m,subject)?updated.Value:m.Value);
        }

        internal static bool WrongReminderSubject(Message source,string topic)
        {
            string detail=source.DiaryFactText ?? (source.DiaryTurn==null?PersonalBooks.Payload(source.Text) ?? source.Text:source.DiaryTurn.Value);
            if(string.IsNullOrEmpty(detail) || string.IsNullOrEmpty(topic))return false;
            var name=NameAtEnd.Match(detail);
            return name.Success && topic.Contains(name.Groups[1].Value) && !MentionsNamedSubject(topic,name.Groups[1].Value,detail.Substring(0,name.Index));
        }
        internal static bool Directed(string text,Message last)
        {
            if(text.Contains("日记") || Forget.IsMatch(text) || Correction.IsMatch(text))return true;
            return last!=null && last.DiaryTurn!=null && (Clarify.IsMatch(text) || Pair.IsMatch(text));
        }
        internal static string Respond(Message u,List<Message> rows,Message last)
        {
            string text=u.Text.Trim();
            if(FollowUps.IsSchedule(text) || MemoryCycle.Control(text) || PreferenceMemory.IsEdit(text))return null;
            if(u.Scope!="companion" || u.RoleplaySessionId!=null || text.Length>650 || text.Length==0)return null;
            var prior=last==null?null:last.DiaryTurn;
            bool focus=prior!=null && !last.ContextBlocked && (prior.Action=="recall" || prior.Action=="omit" || prior.Action=="edit" || prior.Action.StartsWith("ask-"));
            var omit=Omit.Match(text);var forget=Forget.Match(text);var correction=Correction.Match(text);
            if(last!=null && last.ContextBlocked && prior!=null &&
                (correction.Success || Pair.IsMatch(text) || prior.Action.StartsWith("ask-") && Clarify.IsMatch(text) ||
                 forget.Success && Anaphora(forget.Groups["q"].Value) || omit.Success && Anaphora(omit.Groups["q"].Value)))
                return "你刚看到的那段日记已经有变动了。请再说一次要处理的具体内容。";
            if(correction.Groups["name"].Success && !focus && !Regex.IsMatch(text,"记错|说错|其实|应该"))return null;
            bool pairCorrection=focus && text.StartsWith("不是") && Pair.IsMatch(text);
            bool diary=text.Contains("日记"), pending=focus && prior.Action.StartsWith("ask-") && Clarify.IsMatch(text);
            if(diary && !pending && !correction.Success && !forget.Success && !omit.Success &&
                !Regex.IsMatch(text,"翻|记得|记了|写了|哪一|找找|里的|里那|看看|读给|日记那|日记里.{0,30}[呢吗？?]|日记[呢吗？?]"))return null;
            if(!diary && !RecallCue.IsMatch(text) && !pending && !forget.Success && !correction.Success && !pairCorrection)return null;
            if(Regex.IsMatch(text,@"^(?:如果|假如|要是|比如|举个例子|假设|他说|她说|朋友说|别|不要|不用|不必|不想)|(?:别|不要|不用|不想).{0,7}(?:提|翻|回忆|记|聊|说)|[“「].*(?:忘掉|忘记|更正)"))return null;
            var books=new PersonalBooks(rows,u.When,forget.Success || pending && prior.Action=="ask-forget");
            var all=books.Diary;
            string q=text, op="recall",value=null;
            List<DiaryPassage> choices=null;
            if(pending){
                op=prior.Action.Substring(4);value=prior.Value;
                var pool=all.Where(p=>prior.Sources.Contains(p.SourceId)).ToList();
                var ordinal=Regex.Match(text,@"^(?:我指的是|是)?第([一二三四五六七八九1-9])(?:条|个|段|页)[。！!]*$");
                if(ordinal.Success){
                    char c=ordinal.Groups[1].Value[0];int n=char.IsDigit(c)?c-'1':"一二三四五六七八九".IndexOf(c);
                    choices=pool.Where(p=>n<prior.Sources.Length && p.SourceId==prior.Sources[n]).ToList();
                }else choices=Locate(pool,text,op,u.When);
            }else{
                if(omit.Success){op="omit";q=omit.Groups["q"].Value;}
                if(forget.Success){op="forget";q=forget.Groups["q"].Value;}
                if(correction.Success || pairCorrection){op="edit";value=correction.Groups["value"].Success?correction.Groups["value"].Value.Trim():text;q=value;}
                bool point=focus && (prior.Action!="omit" || op=="forget") && (Anaphora(q) || pairCorrection || correction.Success && (text.Contains("它") || Pair.IsMatch(value??"")));
                if(point)choices=all.Where(p=>prior.Action=="edit"?p.SourceId==last.MessageId:prior.Sources.Contains(p.SourceId)).ToList();
                else{
                    IEnumerable<DiaryPassage> pool=all;
                    if(diary && op=="recall"){
                        string day=MentionedDay(text,u.When);
                        if(day!=null)pool=all.Where(p=>p.Day==day);
                        if(day!=null && Regex.IsMatch(text,@"(?:日记(?:写了什么|里有什么|呢)?|写了什么|记了什么)[？?。]*$"))choices=pool.ToList();
                    }
                    if(diary && op=="recall"){
                        bool photo=Regex.IsMatch(q,"照片|相片|题注"),book=Regex.IsMatch(q,"读书|读后感|短笺|读到");
                        if(photo!=book){
                            pool=pool.Where(p=>photo?p.AlbumId!=null:p.Heading.Contains("读"));
                            if(Regex.IsMatch(q,@"^(?:你|你的|翻翻|看看|翻一下|还记得)?日记(?:本)?里?(?:那张|那篇|那段|的|的那张)?(?:照片|相片|题注|读书短笺|读后感)(?:记了什么|写了什么|说了什么|呢|是什么)?[？?。]*$"))
                                choices=pool.ToList();
                        }
                    }
                    if(choices==null)choices=Locate(pool,q,op,u.When);
                }
            }
            if(choices.Count==0){
                if(op=="forget" || op=="omit"){
                    var candidates=pending?all.Where(p=>prior.Sources.Contains(p.SourceId)).ToList():Find(all,q,true);
                    var shown=candidates.OrderBy(p=>p.When).Take(6).ToList();
                    string hint=shown.Count==0?"请再说一次想移除的具体内容。":"你指的是下面哪一段？\n"+string.Join("\n",shown.Select((p,i)=>(i+1)+". "+p.Day+" · "+Clip(p.Topic)));
                    return Set(u,shown.Count==0?"miss":"ask-"+op,shown,null,"你说的线索没有完全对上，我先留着原记录。"+hint);
                }
                if(!diary && !pending && !(focus && (Anaphora(q) || correction.Success)) && !(op=="recall" && new SubjectClues(q).Explicit))return null;
                return Set(u,"miss",choices,null,"我翻了日记，没找到能对上的那一段。你还记得当时提过什么吗？");
            }
            if(choices.Count>1){
                var shown=choices.OrderBy(p=>p.When).Take(6).ToList();
                var lines=shown.Select((p,i)=>(i+1)+". "+p.Day+" · "+Clip(p.Topic));
                return Set(u,"ask-"+op,shown,value,"我想到了几段。你指的是哪一段？\n"+string.Join("\n",lines));
            }
            var page=choices[0];
            if(op=="omit")return Set(u,op,choices,null,"好，我把这段从日记里移除了。原来的聊天还在。");
            if(op=="forget")return Set(u,op,choices,null,"好，我把这件事从可回忆的经历和日记里撤下了。");
            if(op=="edit"){
                var src=rows.First(m=>m.MessageId==page.SourceId);
                if(!src.Mine || src.ConsoleEvent)return "这页保存的是我当时留下的作品和感受。你可以另说「记进日记：……」，把后来发生的事记在今天。";
                var pair=Pair.Match(value);var rename=Correction.Match(value);
                string revised=value;
                if(pair.Success){
                    string before=pair.Groups[1].Value;
                    int at=page.Topic.IndexOf(before,StringComparison.Ordinal);
                    if(at<0 || at!=page.Topic.LastIndexOf(before,StringComparison.Ordinal))return "我没法确定这页要改的是哪几个字。请告诉我更正后的完整一句。";
                    revised=page.Topic.Remove(at,before.Length).Insert(at,pair.Groups[2].Value);
                }else if(rename.Success && rename.Groups["new"].Success){
                    var name=NameAtEnd.Match(page.Topic);
                    if(!name.Success)return "这页没有明确写下名字。可以说「更正日记：……」，告诉我完整的一句。";
                    var old=name.Groups[1];revised=page.Topic.Remove(old.Index,old.Length).Insert(old.Index,rename.Groups["new"].Value);
                }
                if(string.IsNullOrWhiteSpace(revised) || revised.Length>600)return "请把更正后的内容写成六百字以内的一段。";
                u.DiaryDay=page.Day;
                var appointment=FollowUps.Pending(rows);
                string notice="";
                if(appointment!=null && appointment.FollowUpSourceId==page.SourceId){
                    string topic=RenamedTopic(page.Topic,revised,appointment.FollowUpTopic);
                    notice=topic==null?" 原先关联的回访也会撤下。":" 回访仍在原时间，我会问「"+topic+"」。";
                }
                return Set(u,op,choices,revised,"我改好了。那页现在记的是：「"+revised+"」"+notice);
            }
            string excerpt=page.Body;
            if(page.Topic!=null && (page.Heading=="你托我记下的" || page.Heading=="你后来更正的" || page.Heading=="今天想记住的事"))
                excerpt="那天你告诉我：「"+page.Topic+"」";
            if(text.StartsWith("我又") || text.StartsWith("我重新"))excerpt+=" 这次有什么不一样吗？";
            return Set(u,"recall",choices,null,"我翻到 "+page.Day+" 的那页了。"+excerpt);
        }

        internal static List<string> Sources(Message user,List<Message> rows)
        {
            var t=user.DiaryTurn;
            if(t==null || t.Action=="edit" || t.Action=="forget" || t.Action=="omit")return new List<string>();
            return rows.Where(m=>t.Sources.Contains(m.MessageId)).Select(IdentityLedger.Reference).ToList();
        }

        // Validate again inside the file lock. A second window may have removed the selected page.
        internal static HashSet<string> ValidateNew(List<Message> previous,List<Message> next)
        {
            var withdrawn=new HashSet<string>();
            var known=new HashSet<string>(previous.Select(m=>m.MessageId));
            foreach(var command in next.Where(m=>m.DiaryTurn!=null && !known.Contains(m.MessageId))){
                var t=command.DiaryTurn;
                if(!command.Mine || command.ConsoleEvent || command.Scope!="companion" || t.Sources==null)throw new InvalidDataException("日记操作来源无效。");
                if(t.Sources.Length==0)continue;
                var pages=new PersonalBooks(previous,DateTime.UtcNow,t.Action=="forget" || t.Action=="ask-forget").Diary;
                if(t.Sources.Any(id=>!pages.Any(p=>p.SourceId==id)))throw new DiaryConflictException();
                if(t.Action!="edit" && t.Action!="forget")continue;
                if(t.Sources.Length!=1)throw new InvalidDataException("需要确认一段日记。");
                var target=next.First(m=>m.MessageId==t.Sources[0]);
                withdrawn.Add(target.MessageId);
                if(t.Action=="edit"){
                    MemoryCycle.TransferDiaryFact(target,command);
                    var prior=FollowUps.Pending(next);
                    if(prior!=null && prior.FollowUpSourceId==target.MessageId){
                        string topic=RenamedTopic(pages.First(p=>p.SourceId==target.MessageId).Topic,t.Value,prior.FollowUpTopic);
                        if(topic!=null){
                            command.FollowUpTopic=topic;command.FollowUpDue=prior.FollowUpDue;
                            command.FollowUpState="pending";command.FollowUpSourceId=command.MessageId;
                        }
                    }
                }
                target.ContextBlocked=true;target.DiaryFactText=null;
                if(target.MemoryTier!=null){target.MemoryTier="removed";target.MemoryName=target.MemoryNote=target.MemoryDate=null;}
                if(target.Journal!=null){target.Journal=target.Journal.Copy();target.Journal.State="withdrawn";}
                var blocked=new HashSet<string>{target.MessageId};
                foreach(var row in next.Where(m=>known.Contains(m.MessageId))){
                    if((row.FollowUpSourceId!=null && blocked.Contains(row.FollowUpSourceId)) || (row.ContextSources??new string[0]).Any(r=>blocked.Contains(r.Split('@')[0]) || target.MemoryId!=null && r.StartsWith(target.MemoryId+"@",StringComparison.Ordinal)) ||
                       row.DiaryTurn!=null && row.DiaryTurn.Sources.Any(blocked.Contains)){
                        row.ContextBlocked=true;blocked.Add(row.MessageId);
                    }
                }
            }
            return withdrawn;
        }
    }
}
