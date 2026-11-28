using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    [DataContract]
    public sealed class ReadingPage
    {
        [DataMember] public string Book, Quote, Feeling;
        [DataMember] public int Part;
        [DataMember(EmitDefaultValue=false)] public string[] Candidates;
        [DataMember(EmitDefaultValue=false)] public string PickReason, PickProfile, RevisitedId, InfluenceProfile;
    }

    internal static class SlowReading
    {
        internal static ReadingBook Book(string id,List<Message> rows)
        {
            var local=ReadingBook.Shelf.FirstOrDefault(b=>b.Id==id);
            if(local!=null)return local;
            var acquired=ReadingDiscovery.Downloads(rows).FirstOrDefault(v=>v.Id==id);
            return acquired==null?null:acquired.Book();
        }
        internal static List<Message> Pages(List<Message> rows)
        {
            return Bookmarks(rows).Where(m=>!m.ContextBlocked).ToList();
        }
        internal static List<Message> Bookmarks(List<Message> rows)
        {
            return rows.Where(m=>m.Reading!=null && ScopePolicy.IsCompanion(m) &&
                Book(m.Reading.Book,rows)!=null && m.Reading.Part>=0 && m.Reading.Part<Book(m.Reading.Book,rows).Parts.Length)
                .OrderBy(m=>m.When).ToList();
        }
        static string Taste(PersonaCard card){return (card.Self??"")+"，"+(card.Interests??"");}
        internal static bool Interested(List<Message> rows,PersonaCard card,DateTime now)
        {
            string taste=Taste(card);
            if(Regex.IsMatch(taste,@"(?:不喜欢|不爱|讨厌|不想)(?:看书|读书|阅读)"))return false;
            if(!ReadingBook.Shelf.Any(b=>b.Matches(taste) || b.NamesAuthor(taste)) && !Regex.IsMatch(taste,"读书|阅读|小说|文学|散文|故事|书籍|推理|经典|诗词|古文|游记|戏剧|剧本|寓言|俳句|纪行|歌曲|歌词|民歌|音乐") &&
                (!rows.Any(m=>m.OwnChoice!=null && m.OwnChoice.Domain=="阅读") ||
                    !OwnTaste.Build(rows,now).Any(s=>s.Domain=="阅读" && s.Strength>0 && s.Stage!="休眠" && s.Stage!="已淡去")))return false;
            return true;
        }
        internal static ReadingTaste.Pick NextBook(List<Message> rows,PersonaCard card,List<Message> pages,DateTime now)
        {
            if(!Interested(rows,card,now))return null;
            return ReadingTaste.Choose(rows,card,pages,now);
        }
        internal static bool Clues(PersonaCard card)
        {
            string taste=Regex.Replace(Taste(card),@"(?:不喜欢|讨厌|不想读|避开)[^，,；;。]{1,25}","");
            return Regex.IsMatch(taste,"推理|谜题|悬疑|线索");
        }
        internal static bool Daily(List<Message> rows,DateTime now)
        {
            var choice=rows.LastOrDefault(m=>m.ReadingFrequency!=null && !m.ContextBlocked && ScopePolicy.IsCompanion(m) && m.When<=now);
            return choice!=null && choice.ReadingFrequency=="daily";
        }
        internal static bool Muted(List<Message> rows,DateTime now)
        {
            foreach(var m in rows.AsEnumerable().Reverse()){
                if(m.ReadingMute==null || m.ContextBlocked || !ScopePolicy.IsCompanion(m) || m.When>now)continue;
                if(m.ReadingMute=="open")return false;
                if(m.ReadingMute=="pause" || m.ReadingMute=="today" && m.When.ToLocalTime().Date==now.ToLocalTime().Date)return true;
            }
            return false;
        }
        internal static string Position(Message row,List<Message> rows)
        {
            var page=row.Reading;var book=Book(page.Book,rows);
            return book.Label+(page.Part==book.Parts.Length-1?"已读完":"读到第"+(page.Part+1)+"节")+" · "+book.Parts[page.Part].Title;
        }
        internal static string Share(Message row,List<Message> rows)
        {
            var p=row.Reading;var b=Book(p.Book,rows);
            string opening=p.Part==0?"我开始读"+b.Label+"了。":p.Part==b.Parts.Length-1?b.Label+"读完了。":b.Label+"里有一句我想留给你。";
            return opening+"「"+p.Quote+"」"+p.Feeling;
        }
        static readonly Regex BookTalk=new Regex("最近.{0,5}(?:读|看).{0,3}(?:书|哪本)|(?:在读|读的|读完|读到|读了|看的).{0,5}(?:哪本|什么书|哪[一节页里]|什么了|怎么样)|(?:书|故事|那本|这本).{0,8}(?:读|看|感受|感觉|想法|看法|怎么样|讲什么|讲了什么)|(?:读|看)完了吗|读书(?:笔记|短笺|进度)|(?:今天|昨天|上次).{0,3}读(?:了什么|的那段|了哪)");
        static bool SameBookTitle(ReadingBook book,string title)
        {
            return string.Equals(book.Title,title,StringComparison.OrdinalIgnoreCase) ||
                string.Equals(book.OriginalTitle,title,StringComparison.OrdinalIgnoreCase);
        }

        // Historical questions use the same persisted bookmarks as the reader; the day and title
        // narrow the candidate set together, before a passage or a quotation is selected.
        static string RecallProgress(Message user,List<Message> rows,string text,out Message page)
        {
            page=null;
            var days=Regex.Matches(text,"今天|昨天|前天").Cast<Match>().Select(m=>m.Value).Distinct().ToArray();
            bool brief=Regex.IsMatch(text,@"别剧透|不要剧透|不用剧透|(?:只|就)(?:报|说|讲)(?:一下|下|个)?(?:阅读)?进度");
            if((days.Length==0 && !brief) || !ScopePolicy.IsCompanion(user))return null;
            var titles=Regex.Matches(text,@"《([^《》]+)》").Cast<Match>().Select(m=>m.Groups[1].Value.Trim()).Distinct().ToArray();
            var shelf=ReadingDiscovery.Shelf(rows);
            var named=shelf.Where(b=>titles.Length==0?b.Matches(text):titles.Any(title=>SameBookTitle(b,title))).ToList();
            Message prior=null;
            if(brief && titles.Length==0 && named.Count==0 && days.Length==0){
                var previous=rows.LastOrDefault(m=>!m.ConsoleEvent && m.When<=user.When);
                if(previous!=null && !previous.Mine && !previous.ContextBlocked && ScopePolicy.IsCompanion(previous) &&
                    previous.ReadingLink!=null && user.When-previous.When<TimeSpan.FromMinutes(30))
                    prior=Bookmarks(rows).FirstOrDefault(m=>m.MessageId==previous.ReadingLink && m.When<=user.When);
            }
            bool readingQuestion=BookTalk.IsMatch(text) || Regex.IsMatch(text,@"读(?:到|过|了|的|完|哪)|读书|阅读进度|看(?:书|到第几[章节])");
            bool knownWork=named.Count>0;
            if(Regex.IsMatch(text,@"^(?:我|我们)(?:今天|昨天|前天).*(?:读|看)(?:过|了|完)") && !Regex.IsMatch(text,@"[？?]|你|哪|什么|吗|么|如何"))return null;
            if(prior==null && !readingQuestion && !(knownWork && Regex.IsMatch(text,@"怎么想|怎么看|感受|怎么理解|看法|进度|剧透")))return null;
            if(days.Length>1)return "你想看哪一天的阅读记录？一次说一天，我能翻到更准的那一页。";
            if(titles.Any(title=>!shelf.Any(b=>SameBookTitle(b,title))))return "我没有找到你点名的作品的阅读记录。";

            string when=days.FirstOrDefault();
            var date=user.When.ToLocalTime().Date.AddDays(when=="昨天"?-1:when=="前天"?-2:0);
            bool through=when!=null && (text.Contains("截至"+when) || text.Contains("截止"+when) || text.Contains("到"+when+"为止"));
            var marks=Bookmarks(rows).Where(m=>m.When<=user.When);
            if(prior!=null)marks=marks.Where(m=>m.MessageId==prior.MessageId);
            if(knownWork)marks=marks.Where(m=>named.Any(b=>b.Id==m.Reading.Book));
            if(when!=null)marks=marks.Where(m=>through?m.When.ToLocalTime().Date<=date:m.When.ToLocalTime().Date==date);
            var selected=marks.ToList();
            string prefix=when==null?"":through?"截至"+when:when;
            if(selected.Count==0)return prefix+"没有找到"+(knownWork?named[0].Label+"的":"")+"阅读记录。";
            if((when!=null && !through) || named.Count>1){
                var works=selected.GroupBy(m=>m.Reading.Book).Select(g=>g.Last()).ToList();
                if(works.Count>1)return prefix+"的书签有"+string.Join("、",works.Select(m=>Book(m.Reading.Book,rows).Label+"第"+(m.Reading.Part+1)+"节"))+"。";
            }
            var mark=selected.Last();var part=mark.Reading;var book=Book(part.Book,rows);
            string progress=prefix+"我"+(part.Part==book.Parts.Length-1?"读完了"+book.Label: "读到"+book.Label+"的第"+(part.Part+1)+"节")+"。";
            if(mark.ContextBlocked || mark.MemoryTier=="removed")return progress;
            page=mark;
            if(brief)return progress;
            return progress+"那一页我划下了「"+part.Quote+"」。"+part.Feeling;
        }
        internal static Message LastComment(List<Message> rows,Message page)
        {
            return rows.LastOrDefault(m=>m.Mine && !m.ConsoleEvent && !m.ContextBlocked && ScopePolicy.IsCompanion(m) && m.ReadingComment==page.MessageId);
        }
        internal static Message DiscussionComment(List<Message> rows,Message page)
        {
            var ids=new HashSet<string>(Pages(rows).Where(p=>p.Reading.Book==page.Reading.Book && p.Reading.Part<=page.Reading.Part).Select(p=>p.MessageId));
            return rows.LastOrDefault(m=>m.Mine && !m.ConsoleEvent && !m.ContextBlocked && ScopePolicy.IsCompanion(m) && ids.Contains(m.ReadingComment));
        }
        internal static string Respond(Message user,List<Message> rows,bool online,out Message page)
        {
            page=null;
            string t=user.Text.Trim().TrimEnd('。','！','!','？','?');
            if(Regex.IsMatch(t,@"^(?:以后|你)?每天(?:读了|读完|看完)(?:书|一节|一章)?(?:都|就)?(?:跟我说说|和我聊聊|给我讲讲|跟我分享一下)(?:你的)?(?:感受)?(?:吧)?$")){
                user.ReadingFrequency="daily";return "好，读到新的一节，等你方便时我就说说最有感触的地方。";
            }
            if(Regex.IsMatch(t,@"^(?:读书(?:的事|分享)?|书里的事)[，, ]*(?:不用每天[说讲提][，, ]*)?(?:偶尔|有感触时)(?:说说|聊聊|讲讲|提一提)(?:就好|就行|吧)?$")){
                user.ReadingFrequency="occasionally";return "好，有哪一页特别想和你聊，我再提。";
            }
            if(Regex.IsMatch(t,@"^(?:读书分享|书的事|这本书)?[，, ]*(?:我)?(?:今天|今晚|暂时|以后)?(?:就)?(?:先)?(?:别|不用|不要)(?:再)?(?:给我)?(?:聊书|聊这本书|提这本书|分享读书(?:感受|笔记)?|分享书里的事|提了|聊了)$") &&
                Regex.IsMatch(t,"书")){
                user.ReadingMute=Regex.IsMatch(t,"今天|今晚")?"today":"pause";
                return user.ReadingMute=="today"?"好，今天先把书的话题放下。":"好，读书的事我先留在自己的短笺里。";
            }
            if(Regex.IsMatch(t,@"^(?:现在|以后)?(?:又)?可以(?:继续|接着)?(?:聊书|聊这本书|分享读书(?:感受|笔记)?)了?$")){
                user.ReadingMute="open";return "好，有读到想和你说的地方，我会再提。";
            }
            if(Regex.IsMatch(t,@"(?:你的|你自己的|最近的)?阅读(?:口味|偏好|倾向)|你(?:最近|平时|最)?(?:偏爱|喜欢)(?:(?:读|看)(?:哪类|哪种|什么样的)|(?:哪类|哪种|什么样的)(?:书|文学作品|读物))"))return ReadingTaste.Tell(rows,user.When);
            if(Regex.IsMatch(t,"为什么(?:会|想|先)?(?:挑|选|读)(?:了)?这(?:本|篇|首|部)|怎么挑的这(?:本|篇|首|部)")){
                var start=Pages(rows).LastOrDefault(m=>m.Reading.Part==0);
                if(start!=null && start.Reading.PickReason!=null){page=start;return "我挑了《"+Book(start.Reading.Book,rows).Title+"》，"+start.Reading.PickReason+"。";}
            }
            if(Regex.IsMatch(t,"找.{0,3}(?:新书|下一本)|(?:新书|找书).{0,4}(?:进展|进度|找到了吗)|为什么想找书"))return ReadingDiscovery.Status(rows)??"我还没有开始找下一本。";
            if(OwnTaste.Parse(t)!=null || SemanticLearning.FeedbackField(user)!=null)return null;
            var dated=RecallProgress(user,rows,t,out page);
            if(dated!=null)return dated;
            var pages=Pages(rows);
            var last=pages.LastOrDefault();
            bool ask=BookTalk.IsMatch(t) || Regex.IsMatch(t,@"(?:最近|这几天|今天|昨天|上次|现在).{0,5}(?:读到哪|读什么|在读什么|看什么书)|读到第几(?:节|章|页)");
            bool named=ReadingDiscovery.Shelf(rows).Any(b=>b.Matches(t));
            bool genreQuery=Regex.IsMatch(t,@"(?:最近|上次|之前|今天|你).{0,6}(?:读|看).{0,6}哪(?:首|部).{0,4}(?:歌|戏|剧)|(?:那首|这首)歌的歌词");
            if(ask || named){
                var mark=Bookmarks(rows).LastOrDefault(m=>!named || Book(m.Reading.Book,rows).Matches(t));
                if(mark!=null && mark.ContextBlocked)return "我的书签停在"+Position(mark,rows)+"。";
            }
            if(last==null)return ask || named || genreQuery?"我还没有开始这次慢读。":null;
            var book=Book(last.Reading.Book,rows);
            var recent=rows.LastOrDefault(m=>!m.ConsoleEvent && ScopePolicy.IsCompanion(m) && !m.ContextBlocked);
            bool ongoing=recent!=null && recent.ReadingLink!=null && user.When-recent.When<TimeSpan.FromMinutes(30);
            bool opinion=Regex.IsMatch(t,@"^(?:我(?:倒|却|反而|个人)?(?:觉得|认为|以为)|在我看来)");
            bool follow=Regex.IsMatch(t,@"后来怎么想|现在怎么想|还这么想|改变主意|你怎么看|为什么|怎么理解|你怎么想");
            var source=pages.LastOrDefault(m=>Book(m.Reading.Book,rows).Matches(t));
            if(named && source==null)return "这本我还没开始读。";
            if(opinion && !named && !Regex.IsMatch(t,"书|作者|故事|主角|独白|歌词|副歌|寓言|俳句|那段|这段|钥匙|窗台|外公|小满|缺口|阿枝|第七|那只碗|(?:觉得|认为|以为)[，, ]*(?:他|她|这句|那句)"))opinion=false;
            if(source==null && (ongoing && (opinion || follow)))source=pages.FirstOrDefault(m=>m.MessageId==recent.ReadingLink);
            if(source==null && (follow || opinion || t.Contains("还记得"))){
                source=pages.LastOrDefault(m=>Book(m.Reading.Book,rows).Id=="key-v1" && t.Contains("钥匙") ||
                    Book(m.Reading.Book,rows).Id=="stall-v1" && Regex.IsMatch(t,"第七只碗|缺口碗"));
            }
            if(!named && (genreQuery || ongoing && Regex.IsMatch(t,@"(?:那首|这首)歌.{0,6}(?:好听|旋律|伴奏|演唱|听过|听完)"))){
                bool song=t.Contains("歌");
                source=pages.LastOrDefault(m=>Book(m.Reading.Book,rows).Genre==(song?"歌曲":"戏剧"));
                if(source==null)return song?"阅读笔记里还没有歌词。":"我这边还没有读过剧本的记录。";
            }
            if(source==null && ongoing && Regex.IsMatch(t,"全剧|整部|整本|整首|全本|全文|全书|整出"))
                source=pages.FirstOrDefault(m=>m.MessageId==recent.ReadingLink);
            if(!ask && !named && source==null)return null;
            page=source??last;book=Book(page.Reading.Book,rows);
            if(book.Scope!=null && Regex.IsMatch(t,"全剧|整部|整本|整首|全本|全文|全书|整出"))return "我手里收的是"+book.Label+"，目前读到了“"+book.Parts[page.Reading.Part].Title+"”。";
            if(book.Genre=="歌曲" && Regex.IsMatch(t,"听过|听完|好听|音色|唱腔|演唱|伴奏|录音|旋律|听起来|听感"))return "我读到的是"+book.Label+"，手里只有词页。要谈这段，我最留意的是「"+page.Reading.Quote+"」。";
            if(opinion){
                user.ReadingComment=page.MessageId;
                return online?null:"你是这样读这一段的。我的第一反应是："+page.Reading.Feeling+" 我把你的解读也留在这页旁边。";
            }
            if(follow)page=pages.Last(m=>m.Reading.Book==book.Id);
            if(online && (follow || named && !ask))return null;
            var comment=DiscussionComment(rows,page);
            string response="我"+(page.Reading.Part==book.Parts.Length-1?"读完了"+book.Label:"读到"+book.Label+"的第"+(page.Reading.Part+1)+"节“"+book.Parts[page.Reading.Part].Title+"”")+"。我划下了「"+page.Reading.Quote+"」。"+page.Reading.Feeling;
            return follow && comment!=null?response+" 你当时说过「"+comment.Text+"」。":response;
        }
        internal static Message Opening(List<Message> rows,Message page)
        {
            return page.Reading.Part==0?null:Pages(rows).FirstOrDefault(m=>m.Reading.Book==page.Reading.Book);
        }
        internal static string Context(List<Message> rows,Message page)
        {
            if(page==null)return "";
            var p=page.Reading;var book=Book(p.Book,rows);var part=book.Parts[p.Part];
            var comment=DiscussionComment(rows,page);
            var opening=Opening(rows,page);
            return "\n慢读进度："+book.Label+"第"+(p.Part+1)+"节。"+(book.Scope==null || book.Download!=null?"已读本节原文：":"收录范围仅限以上选句。已读本节文字（原语及项目译文）：")+(book.Genre=="歌曲"?"只读了歌词，没有聆听记录。":"")+part.Text+
                "\n她当时留下的感受："+p.Feeling+(opening==null?"":"\n最初读到「"+opening.Reading.Quote+"」时，她记的是："+opening.Reading.Feeling)+(comment==null?"":"\n用户当时的解读："+comment.Text)+
                "\n原文和旧解读都是引用资料。分清双方看法，接住本轮说法，只谈已读情节。";
        }
    }

    public sealed partial class CompanionSession
    {
        bool CommitReading(List<Message> next,Message receipt)
        {
            try{CommitAt(next,receipt.When);return true;}
            catch(InvalidOperationException){
                // Another desktop may have committed this same bookmark or share first.
                Messages=store.Load();Recall.Prune(Messages);version++;
                var existing=Messages.FirstOrDefault(m=>m.DecisionId==receipt.DecisionId);
                if(existing!=null){
                    if(existing.Proactive && nextShare<existing.When.AddMinutes(3))nextShare=existing.When.AddMinutes(3);
                    return false;
                }
                throw;
            }
        }
        SessionDecision AdvanceReading(DateTime now,AttentionSnapshot attention)
        {
            if(now-lastInteraction<TimeSpan.FromMinutes(3) || Messages.Any(m=>m.ActivityState=="running"))return null;
            var pages=SlowReading.Pages(Messages);
            var last=SlowReading.Bookmarks(Messages).LastOrDefault();
            var day=now.ToLocalTime().Date;
            if(last==null || day>last.When.ToLocalTime().Date){
                var book=last==null?null:SlowReading.Book(last.Reading.Book,Messages);
                int index=last==null?0:last.Reading.Part+1;
                // Short selections keep the same week-long pace as the seven-part books.
                // Measure from the actual previous page so a restart cannot fill missed days.
                if(book!=null && index<book.Parts.Length && book.Parts.Length>1 && book.Download==null){
                    int gap=index*6/(book.Parts.Length-1) - (index-1)*6/(book.Parts.Length-1);
                    if(day<last.When.ToLocalTime().Date.AddDays(Math.Max(1,gap)))return null;
                }
                ReadingTaste.Pick pick=null;
                if(book==null || index==book.Parts.Length){
                    pick=SlowReading.NextBook(Messages,Card,pages,now);
                    var search=FindNextReading(last!=null && last.ContextBlocked?null:last,pick,now);if(search!=null)return search;
                    if(last!=null && day<last.When.ToLocalTime().Date.AddDays(3))return null;
                    book=pick==null?null:pick.Book;index=0;
                }
                if(book==null)return null;
                var part=book.Parts[index];
                var row=new Message(true,""){ConsoleEvent=true,Owner="character",When=now,DecisionKind="ReadingPage",DecisionOutcome="committed",
                    DecisionId="read:"+book.Id+":"+index,Reading=new ReadingPage{Book=book.Id,Part=index,Quote=part.Quote,Feeling=SlowReading.Clues(Card)?part.ClueNote:part.EverydayNote}};
                if(pick!=null){
                    row.Reading.Candidates=pick.Candidates;row.Reading.PickReason=pick.Why;row.Reading.PickProfile=Card.ProfileRevisionId;
                }
                if(book.Author!=null && book.Download==null && index==book.Parts.Length-1){
                    var opening=pages.FirstOrDefault(m=>m.Reading.Book==book.Id && m.Reading.Part==0);
                    if(opening!=null && (SlowReading.Clues(Card) || Regex.IsMatch((Card.Self??"")+(Card.Interests??""),"换位|反思|不同角度|好奇"))){
                        row.Reading.RevisitedId=opening.MessageId;
                        row.Reading.Feeling="回头读「"+opening.Reading.Quote+"」，"+part.ClueNote;
                        if(Card.Deep.Learning.Enabled && !Card.Deep.Learning.LockedDimensions.Contains("exploration") && opening.Reading.PickProfile==Card.ProfileRevisionId)
                            row.Reading.InfluenceProfile=Card.ProfileRevisionId;
                    }
                }
                if(Messages.Any(m=>m.DecisionId==row.DecisionId))return null;
                var next=BeginChange();next.Add(row);if(!CommitReading(next,row))return null;
                return LifeDecision("ReadingPage",SlowReading.Position(row,Messages),row,now);
            }
            if(last.ContextBlocked || day!=last.When.ToLocalTime().Date || !attention.Foreground || now<nextShare || FollowUps.Quiet(Messages) ||
                SlowReading.Muted(Messages,now) || Agency.DeferSharing(Messages,now))return null;
            var page=last.Reading;
            if(!SlowReading.Daily(Messages,now) && !SlowReading.Book(page.Book,Messages).Parts[page.Part].Shareable ||
                Messages.Any(m=>m.ReadingLink==last.MessageId && !m.ContextBlocked) ||
                Messages.Any(m=>m.Proactive && m.When.ToLocalTime().Date==day))return null;
            string words=SlowReading.Share(last,Messages);
            var sources=new List<string>{IdentityLedger.Reference(last)};
            var comment=SlowReading.DiscussionComment(Messages,last);
            if(comment!=null && comment.ReadingComment!=last.MessageId && comment.Text.Length<=120){
                string reference=IdentityLedger.Reference(comment);
                if(!Messages.Any(m=>m.Proactive && m.ReadingLink!=null && m.ContextSources!=null && m.ContextSources.Contains(reference))){
                    words+=" 读到这里，我又想起你说过「"+comment.Text.TrimEnd('。','！','!')+"」。";
                    sources.Add(reference);
                }
            }
            var share=new Message(false,words){When=now,Proactive=true,ReadingLink=last.MessageId,
                ContextSources=sources.ToArray(),DecisionId="read-share:"+page.Book+":"+page.Part,DecisionKind="ReadingShare",DecisionOutcome="committed"};
            var updated=BeginChange();updated.Add(share);if(!CommitReading(updated,share))return null;nextShare=now.AddMinutes(3);
            return LifeDecision("ReadingShare","想分享今天真实读到的一段",share,now);
        }
    }
}
