using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal static class ReadingTaste
    {
        internal const string Origin="classic-rereading";
        internal sealed class Pick
        {
            internal ReadingBook Book;
            internal string[] Candidates;
            internal string Why;
        }

        // Only one complete, independently chosen work counts. Sharing, opinions and
        // revisiting the same note cannot add votes. Old bookmarks remain readable.
        internal static List<Message> Finished(List<Message> rows,DateTime now)
        {
            var result=new List<Message>();
            foreach(var group in SlowReading.Pages(rows).Where(m=>m.When<=now).GroupBy(m=>m.Reading.Book)){
                var book=SlowReading.Book(group.Key,rows);
                if(book.Author==null)continue;
                var stages=group.GroupBy(m=>m.Reading.Part).OrderBy(g=>g.Key).Select(g=>g.First()).ToList();
                if(stages.Count!=book.Parts.Length)continue;
                var opening=stages[0];var end=stages.Last();var options=opening.Reading.Candidates;
                if(options==null || !options.Contains(book.Id) || !options.Any(id=>{
                    var other=SlowReading.Book(id,rows);return other!=null && other.Id!=book.Id && other.Theme!=book.Theme;
                }))continue;
                if(stages.Select(m=>m.When.ToLocalTime().Date).Distinct().Count()!=book.Parts.Length ||
                    !stages.SequenceEqual(stages.OrderBy(m=>m.When)))continue;
                result.Add(end);
            }
            return result.OrderBy(m=>m.When).GroupBy(m=>{var b=SlowReading.Book(m.Reading.Book,rows);return b.Download==null?b.Id:b.Download.Collection;}).Select(g=>g.First()).ToList();
        }

        static readonly string[] Signals={"推理","好奇","求证","线索","人情","共情","责任","生活细节","日常","山水","光影","诗意","自然","夜色","散文","故事","留白","小说","古文","戏剧","剧本","独白","舞台剧","寓言","纪行","俳句","游记","歌曲","歌词","音乐","英国","法国","日本","德国","奥地利","西班牙","苏格兰","民歌","艺术歌曲","友情","长篇小说"};
        static string About(ReadingBook b){return b.Blurb+" "+b.Title+" "+b.Theme+" "+b.Author+" "+b.Genre+" "+b.Region+(b.Region==null && b.Author!=null?" 古文":"");}
        internal static bool Avoids(PersonaCard card,ReadingBook b)
        {
            string taste=(card.Self??"")+"，"+(card.Interests??"");
            var negatives=Regex.Matches(taste,@"(?:不喜欢|不想读|不读|不爱|讨厌|避开)([^，,。；;、]{1,32})").Cast<Match>().Select(m=>m.Groups[1].Value).ToList();
            string about=About(b);
                return negatives.Any(n=>b.Matches(n) || b.NamesAuthor(n) || b.Author!=null && n.Contains("经典") ||
                    Signals.Any(s=>about.Contains(s) && n.Contains(s)));
        }

        internal static Pick Choose(List<Message> rows,PersonaCard card,List<Message> pages,DateTime now)
        {
            string taste=(card.Self??"")+"，"+(card.Interests??"");
            string liked=Regex.Replace(taste,@"(?:不喜欢|不想读|不读|不爱|讨厌|避开)[^，,。；;、]{1,32}","");
            var ranked=new List<Tuple<ReadingBook,double,string>>();
            var finished=Finished(rows,now);
            var starts=pages.Where(m=>m.Reading.Part==0 && m.Reading.Candidates!=null).ToLookup(m=>m.Reading.Book);
            var chosenGenres=finished.Select(m=>SlowReading.Book(m.Reading.Book,rows)).Where(book=>book.Genre!=null &&
                starts[book.Id].Any(m=>m.Reading.Candidates.Select(id=>SlowReading.Book(id,rows)).Any(other=>other!=null && other.Genre!=book.Genre))).ToList();
            var own=OwnTaste.Build(rows,now).Where(s=>s.Domain=="阅读" && s.Stage!="休眠" && s.Stage!="已淡去").ToList();
            var started=new HashSet<string>(SlowReading.Bookmarks(rows).Select(p=>p.Reading.Book));
            foreach(var b in ReadingDiscovery.Shelf(rows)){
                if(started.Contains(b.Id))continue;
                string about=About(b);
                if(Avoids(card,b))continue;
                var hits=Signals.Where(s=>liked.Contains(s) && about.Contains(s)).ToList();
                double score=hits.Count;
                if(b.Genre!=null && liked.Contains(b.Genre))score+=1.5;
                string why=hits.Count==0?"想试一篇还没读过的作品":"这篇的"+string.Join("、",hits.Take(2))+"合我的口味";
                if(b.Author!=null){
                    score+=0.5;
                    if(b.NamesAuthor(liked)){score+=3;why="我想读读"+b.Author+"的文字";}
                }
                var previous=finished.Where(m=>SlowReading.Book(m.Reading.Book,rows).Theme==b.Theme).ToList();
                if(previous.Count>0){
                    score+=Math.Min(3,previous.Count)*1.5;
                    why+="；读完"+SlowReading.Book(previous.Last().Reading.Book,rows).Label+"后，我还想沿着“"+b.Theme+"”读下去";
                }
                var sameGenre=chosenGenres.Where(book=>book.Genre==b.Genre).ToList();
                if(sameGenre.Count>0){
                    score+=Math.Min(2,sameGenre.Count)*0.75;
                    why+="。上次从几种体裁里挑了"+sameGenre.Last().Label+"，这回还想试试"+(b.Genre=="歌曲"?"另一首的词":"同类作品");
                }
                score+=own.Where(s=>s.Subject==b.Title).Sum(s=>s.Strength*s.Confidence);
                if(b.Matches(liked)){score+=12;why="这正是我想读的《"+b.Title+"》";}
                if(b.Download!=null){score+=16;why=b.Download.Why;}
                ranked.Add(Tuple.Create(b,score,why));
            }
            var first=ranked.OrderByDescending(v=>v.Item2).ThenBy(v=>v.Item1.Id,StringComparer.Ordinal).FirstOrDefault();
            return first==null?null:new Pick{Book=first.Item1,Why=first.Item3,Candidates=ranked.Select(v=>v.Item1.Id).ToArray()};
        }

        internal static IEnumerable<LearningProposal> Evidence(List<Message> rows,PersonaCard card)
        {
            if(card.Deep.Learning.LockedDimensions.Contains("exploration"))yield break;
            foreach(var end in Finished(rows,DateTime.MaxValue)){
                var p=end.Reading;
                if(p.InfluenceProfile!=card.ProfileRevisionId || p.RevisitedId==null)continue;
                var opening=rows.FirstOrDefault(m=>m.MessageId==p.RevisitedId && m.Reading!=null &&
                    m.Reading.Book==p.Book && m.Reading.Part==0 && m.Reading.PickProfile==p.InfluenceProfile);
                var book=SlowReading.Book(p.Book,rows);
                if(opening==null || opening.Reading.Quote!=book.Parts[0].Quote || p.Quote!=book.Parts.Last().Quote ||
                    !p.Feeling.Contains(opening.Reading.Quote) || rows.Any(m=>m.GrowthCommand=="exclude" && m.GrowthTarget==end.MessageId))continue;
                yield return new LearningProposal{Id="reading_"+end.MessageId,SourceId=end.MessageId,SourceRevision=end.Revision,ProfileId=p.InfluenceProfile,
                    Field="exploration",Direction="increase",Condition=book.Setting,Origin=Origin,Quote="《"+book.Title+"》：从「"+opening.Reading.Quote+"」读到「"+p.Quote+"」。"+p.Feeling};
            }
        }

        internal static string Tell(List<Message> rows,DateTime now)
        {
            var finished=Finished(rows,now);
            if(finished.Count==0)return "我还在摸索。等我自己挑几篇读完，再跟你讲讲哪种文字最留得住我。";
            var favorite=finished.GroupBy(m=>SlowReading.Book(m.Reading.Book,rows).Theme).OrderByDescending(g=>g.Count()).First();
            var works=favorite.Select(m=>SlowReading.Book(m.Reading.Book,rows).Label).ToList();
            string interest=favorite.Key=="追问缘由"?"跟着作者弄明白一件事为什么会这样":favorite.Key=="体察人情"?"看人在一件小事里怎样待人":"慢下来，看一处景物怎样改变人的心情";
            if(works.Count==1)return "读完"+works[0]+"，我有点想再找一篇能让我"+interest+"的。这一类我还只读完一篇，口味还说不准。";
            return "我发现自己挺喜欢"+interest+"。读过"+works[0]+"，后来挑书时，我又往这个方向走，选了"+string.Join("、",works.Skip(1).Take(2))+"。";
        }

        internal static string Summary(List<Message> rows,DateTime now)
        {
            var finished=Finished(rows,now);
            if(finished.Count==0)return "还在摸索，等我自己挑过、读完几篇再说。";
            return string.Join("；",finished.GroupBy(m=>SlowReading.Book(m.Reading.Book,rows).Theme).OrderByDescending(g=>g.Count()).Select(g=>
                g.Key+"（"+g.Count()+" 篇："+string.Join("、",g.Select(m=>SlowReading.Book(m.Reading.Book,rows).Label))+"）"))+"。";
        }
    }
}
