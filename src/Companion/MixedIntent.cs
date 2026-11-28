using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal sealed class MixedIntent
    {
        [Flags] internal enum Limit { None=0, Photo=1, Book=2, Advice=4, Topic=8 }
        internal Limit Limits;
        internal string Quote, Field;
        internal int Start;
        internal bool PhotoToday;
        internal string PhotoClause;
        static readonly Regex Split = new Regex(@"(?:[，,；;。！？?!]+\s*(?:但是|不过|可是|只是|但)?|但是|不过|可是|只是|但)");
        const string When = @"(?:我)?(?:今天|今晚|这次|这回|现在|眼下|暂时|这一回)?";
        const string Stop = @"(?:也)?(?:请)?(?:你)?(?:就)?(?:先)?(?:别再|别|不要再|不要|不用再|不用|不必再|不必|不需要|不想让你|不希望你)(?:再|急着)?";
        const string Photo = @"(?:我(?:刚)?(?:发|拍)的)?(?:这(?:一)?[张组幅]|刚才那张|这两张|那张)?(?:照片|图片|图|作品)";
        const string Review = @"(?:点评|评价|评说|分析|评论|评一评|挑毛病)";
        const string Book = @"(?:给我)?(?:推荐|挑|选)(?:新|这本|那本|哪本)?书|替我(?:选|挑)书";
        const string Advice = @"(?:给我|给|提|发表)(?:什么|任何)?(?:建议|意见)|(?:给我)?出主意";
        static readonly Regex PhotoLimit = new Regex(@"^" + When + "(?:" + Stop + Review + "(?:一下)?" + Photo + "|" + Photo + When + Stop + Review + @")(?:了|吧|啦)?$");
        static readonly Regex BookLimit = new Regex(@"^" + When + Stop + "(?:" + Book + @")(?:了|吧)?$");
        static readonly Regex AdviceLimit = new Regex(@"^" + When + Stop + "(?:" + Advice + @")(?:了|吧)?$");
        const string Subject = @"(?:这件事|那件事|这个话题|那个话题|工作(?:的事|那件事)?|今天的事)";
        static readonly Regex PauseTopic = new Regex(@"^(?:" + Subject + "我" + When + @"不想(?:再)?(?:聊|谈|说)|(?:我)?" + When + @"不想(?:再)?(?:聊|谈|说)" + Subject + "|" + When + Stop + @"(?:追问|问)(?:我)?" + Subject + "|" + When + Stop + @"(?:这样做|这么做))(?:了|吧)?$");
        static readonly Regex LeavePhoto = new Regex("^" + Photo + When + Stop + @"(?:聊|谈)(?:构图|好坏|细节|色调)(?:了|吧)?$");
        static readonly Regex LeaveAdvice = new Regex(@"^(?:你的)?建议" + When + @"(?:就)?(?:先)?免了(?:吧)?$");
        static Limit Recognize(string clause)
        {
            if(PhotoLimit.IsMatch(clause) || LeavePhoto.IsMatch(clause) || PhotoReference.IsPause(clause))return Limit.Photo;
            if(BookLimit.IsMatch(clause))return Limit.Book;
            if(AdviceLimit.IsMatch(clause) || LeaveAdvice.IsMatch(clause))return Limit.Advice;
            return PauseTopic.IsMatch(clause)?Limit.Topic:Limit.None;
        }
        internal static string ObservationText(string text)
        {
            if(string.IsNullOrWhiteSpace(text))return "";
            if(Regex.IsMatch(text,@"[「『“""]|他说|她说|朋友说|同事说|听说|假如|如果|假设|举个例|故事里"))return "";
            // A privacy limit without an explicit change of subject covers the
            // whole passage. Independent subjects can be observed separately.
            var privacy=new Regex(@"保密|隐私|私密|别记|不要记|不用记|不许记|别存|不要存|当我没说|不留痕");
            var groups=Regex.Split(text,@"(?:[，,。；;]\s*)?(?:另外|还有一件事|说起别的)[，, ]*");
            var safe=new List<string>();
            foreach(string group in groups){
                if(privacy.IsMatch(group))continue;
                foreach(string part in Regex.Split(group,@"[，,。；;]+")){
                    string clause=part.Trim();
                    if(Recognize(clause)!=Limit.None || MemoryCycle.Control(clause) || PreferenceMemory.IsEdit(clause) ||
                        Regex.IsMatch(clause,@"(?:先|今天|暂时).{0,5}(?:不聊|别聊|不说)|(?:别|不要|不用).{0,5}(?:聊|谈|问|记)"))continue;
                    safe.Add(clause);
                }
            }
            string filtered=string.Join("，",safe.Where(p=>p.Length>0));
            return !privacy.IsMatch(text) && Read(text)==null && !Regex.IsMatch(text,@"先不聊|别聊|不说了")?text:filtered;
        }

        // Keep source offsets in the original UTF-16 string. Only one contiguous,
        // unambiguous feedback passage can be carried forward from a turn.
        internal static MixedIntent Read(string text)
        {
            if(string.IsNullOrWhiteSpace(text) || text.Length>1000)return null;
            var parts=new List<Tuple<int,string,Limit>>();
            int position=0;
            var result=new MixedIntent();
            foreach(var end in Split.Matches(text).Cast<Match>().Select(m=>new {index=m.Index,next=m.Index+m.Length}).Concat(new[]{new {index=text.Length,next=text.Length}})){
                if(end.index<text.Length && PhotoReference.JoinAtPause(text,position,end.index,end.next))continue;
                string raw=text.Substring(position,end.index-position);
                string clause=raw.Trim();
                if(clause.Length>0){
                    var kind=Recognize(clause);
                    // Clauses inside reported or quoted speech are never commands.
                    if(kind!=Limit.None && (IsQuoted(text,position) || end.index<text.Length && (text[end.index]=='?' || text[end.index]=='？')))kind=Limit.None;
                    parts.Add(Tuple.Create(position+raw.IndexOf(clause,StringComparison.Ordinal),clause,kind));
                    result.Limits|=kind;
                    if(kind==Limit.Photo)result.PhotoClause=clause;
                    if(kind==Limit.Photo && Regex.IsMatch(clause,"今天|今晚"))result.PhotoToday=true;
                }
                position=end.next;
            }
            if(result.Limits==Limit.None)return null;
            var remaining=parts.Where(p=>p.Item3==Limit.None).ToList();
            if(remaining.Count==0)return result;
            var first=remaining.First();var last=remaining.Last();
            int length=last.Item1+last.Item2.Length-first.Item1;
            // A question, quotation, or limit interrupting this passage makes it
            // unsuitable for durable evidence, while the clear stop still applies.
            if(parts.Any(p=>p.Item3!=Limit.None && p.Item1>first.Item1 && p.Item1<last.Item1) ||
               Regex.IsMatch(text,"[？?「」“”『』\"【】]"))return result;
            var quote=text.Substring(first.Item1,length);
            var field=SemanticLearning.WholeFeedback(quote);
            if(field!=null){result.Quote=quote;result.Field=field;result.Start=first.Item1;}
            return result;
        }
        static bool IsQuoted(string text,int at)
        {
            string left=text.Substring(0,at);
            return left.LastIndexOf('“')>left.LastIndexOf('”') || left.LastIndexOf('「')>left.LastIndexOf('」') ||
                left.LastIndexOf('『')>left.LastIndexOf('』') || left.Count(c=>c=='"')%2!=0;
        }
        internal string Reply
        {
            get {
                var clauses=new List<string>();
                if((Limits&Limit.Photo)!=0)clauses.Add("照片先不点评");
                if((Limits&Limit.Book)!=0)clauses.Add("这次先不推荐书");
                if((Limits&Limit.Advice)!=0)clauses.Add("这次先不给建议");
                if((Limits&Limit.Topic)!=0)clauses.Add("这件事我先停下");
                string answer="好，"+string.Join("，",clauses)+"。";
                if(Quote==null)return answer;
                if(SemanticLearning.PermitsDisagreement(Quote))return answer+"平时有不同看法，我会说出来。";
                return answer+"你说的“"+Quote+"”，我听明白了。";
            }
        }
    }
}
