using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace WhaleChat
{
    [DataContract]
    public sealed class BookListing
    {
        [DataMember] public int Page;
        [DataMember] public string Title, Description;
        [DataMember(EmitDefaultValue=false)] public string Preview, EligibleAuthor;
    }

    [DataContract]
    public sealed class DownloadedText
    {
        [DataMember] public string Id,Title,Collection,Author,Url,Theme,Genre,Region,Why;
        [DataMember] public string[] Sections;
        ReadingBook resolved;
        internal ReadingBook Book()
        {
            if(resolved==null){
                var parts=Sections.Select((text,i)=>{
                    var first=Regex.Match(text,@"^.{2,}?[。！？.!?](?:[」”]|$|\s)?").Value.Trim();
                    string quote=first.Length>0 && first.Length<=160?first:text.Substring(0,Math.Min(text.Length,90));
                    if(quote.Length<text.Length && quote.Length>0 && char.IsLetter(quote[quote.Length-1]) && quote[quote.Length-1]<256 && char.IsLetter(text[quote.Length])){
                        int space=quote.LastIndexOf(' ');if(space>0)quote=quote.Substring(0,space);
                    }
                    string note=i==0?"我先留住这一句，往下读时再看看最初的问题。":
                        i==Sections.Length-1?"这一组选段读到这里了。我把这句留作下次找书时的线索。":"这一页我想多停一会儿，先把划下的地方记住。";
                    return new ReadingPart("正文选段 "+(i+1),text,quote,note,note,i==0 || i==Sections.Length-1,true);
                }).ToArray();
                resolved=new ReadingBook(Id,Title,Author,Url,Theme,"馆藏"+Genre,Genre+" "+Region+(Region=="中国"?" 古文":""),parts)
                    {Scope="的馆藏选段",Publisher="维基文库 · 固定修订",Genre=Genre,Region=Region,Download=this};
            }
            return resolved;
        }
    }

    [DataContract]
    public sealed class ReadingDiscovery
    {
        [DataMember] public string Anchor,Profile,State,Question,Route;
        [DataMember] public int Attempt;
        [DataMember(EmitDefaultValue=false)] public BookListing[] Listings;
        [DataMember(EmitDefaultValue=false)] public DownloadedText Volume;
        [DataMember(EmitDefaultValue=false)] public string Detail,Chapter;

        internal static IEnumerable<DownloadedText> Downloads(List<Message> rows)
        {
            return rows.Where(m=>m.Discovery!=null && m.Discovery.Volume!=null && !m.ContextBlocked && ScopePolicy.IsCompanion(m)).Select(m=>m.Discovery.Volume);
        }
        internal static IEnumerable<ReadingBook> Shelf(List<Message> rows)
        {return ReadingBook.Shelf.Concat(Downloads(rows).Select(v=>v.Book()));}

        internal static HashSet<string> AuthorsToRevisit(List<Message> rows)
        {
            var authors=new HashSet<string>();
            var pages=SlowReading.Pages(rows).ToLookup(m=>m.Reading.Book);
            foreach(var row in rows.Where(m=>m.Discovery!=null && m.Discovery.Volume!=null && !m.ContextBlocked && ScopePolicy.IsCompanion(m))){
                var d=row.Discovery;var v=d.Volume;
                if(d.Listings==null || !d.Listings.Any(b=>!string.IsNullOrWhiteSpace(b.EligibleAuthor) && b.EligibleAuthor!=v.Author))continue;
                if(pages[v.Id].Select(m=>m.Reading.Part).Distinct().Count()==v.Sections.Length)authors.Add(v.Author);
            }
            return authors;
        }

        internal static string Status(List<Message> rows)
        {
            var row=rows.LastOrDefault(m=>m.Discovery!=null && !m.ContextBlocked && ScopePolicy.IsCompanion(m));
            if(row==null)return null;
            var d=row.Discovery;
            if(!rows.Any(m=>m.MessageId==d.Anchor && !m.ContextBlocked))return null;
            if(d.Volume!=null){
                bool started=SlowReading.Pages(rows).Any(m=>m.Reading.Book==d.Volume.Id);
                return d.Question+" 我留下了《"+d.Volume.Title+"》的正文选段。"+(started?"已经有读书短笺了。":"等下次有空再开始读。");
            }
            if(d.State=="listed")return d.Question+" 目录里找到了"+string.Join("、",d.Listings.Select(c=>"《"+c.Title+"》"))+"，我还在挑。";
            if(d.State=="idea")return d.Question+" 我想去找一找。";
            return d.Question+(d.Detail==null?" 我想带着这个问题去找一找。":" "+d.Detail);
        }
    }

    public sealed partial class CompanionSession
    {
        internal Func<string,CancellationToken,string> BookRequest=WikiBooks.Request;
        Task<ReadingDiscovery> searchTask;
        CancellationTokenSource searchCancel;
        FileStream searchLease;
        string searchKey;

        void StopBookSearch()
        {
            if(searchCancel!=null){
                var cancel=searchCancel;cancel.Cancel();
                if(searchTask!=null)searchTask.ContinueWith(t=>{var observed=t.Exception;cancel.Dispose();},TaskScheduler.Default);
                else cancel.Dispose();
            }
            if(searchLease!=null)searchLease.Dispose();
            searchLease=null;searchTask=null;searchKey=null;searchCancel=null;
        }

        SessionDecision SaveSearch(ReadingDiscovery d,DateTime now,string step)
        {
            var row=new Message(true,""){Owner="character",ConsoleEvent=true,When=now,DecisionKind="BookSearch",
                DecisionId="find:"+d.Anchor+":"+d.Profile+":"+d.Attempt+":"+step,DecisionSourceId=d.Anchor,DecisionOutcome=d.State,Discovery=d};
            var next=BeginChange();next.Add(row);bool added=CommitReading(next,row);
            var decision=LifeDecision("BookSearch",ReadingDiscovery.Status(Messages),row,now);decision.Changed=added;return decision;
        }
        SessionDecision FindNextReading(Message last,ReadingTaste.Pick pick,DateTime now)
        {
            if(last==null || !SlowReading.Interested(Messages,Card,now))return null;
            var book=SlowReading.Book(last.Reading.Book,Messages);
            if(book==null || last.Reading.Part!=book.Parts.Length-1)return null;
            var profile=Card.ProfileRevisionId;
            var previous=Messages.LastOrDefault(m=>m.Discovery!=null && m.Discovery.Anchor==last.MessageId && m.Discovery.Profile==profile && !m.ContextBlocked);
            var d=previous==null?null:previous.Discovery;
            if(d==null || d.State=="unavailable" || d.State=="declined"){
                if(d==null && pick!=null && pick.Candidates.Length>1 && book.Id!="world-windmills-v1" &&
                    !(last.Reading.RevisitedId!=null && pick.Book.Theme!=book.Theme))return null;
                if(d!=null && now<previous.When.AddDays(d.State=="declined"?3:1))return null;
                int attempt=d==null?0:d.Attempt+1;
                var idea=WikiBooks.Idea(last,book,profile,attempt);
                if(d!=null && d.State=="unavailable"){
                    idea.Question=d.Question;idea.Route=d.Route;idea.Chapter=d.Chapter;
                    if(d.Listings!=null && d.Listings.Length>0){idea.State="listed";idea.Listings=d.Listings;}
                }
                return SaveSearch(idea,now,"idea");
            }
            if(d.State=="shelved")return null;
            string step=d.State=="idea"?"catalog":"preview";
            string key=previous.DecisionId;
            if(searchTask!=null && searchKey!=key)StopBookSearch();
            var wait=new SessionDecision{Kind="Wait",Reason="正在私下找书",When=now,NextEvaluation=now.AddSeconds(2)};
            if(searchTask==null){
                try{searchLease=new FileStream(Path.Combine(store.DataDirectory,"book-search.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None);}
                catch(IOException){return wait;}
                try{
                    var disk=store.Load();
                    if(disk.Count!=Messages.Count || !disk.Any(m=>m.DecisionId==key && !m.ContextBlocked)){
                        Messages=disk;Recall.Prune(Messages);version++;StopBookSearch();return wait;
                    }
                    searchKey=key;searchCancel=new CancellationTokenSource();
                    var token=searchCancel.Token;var fetch=BookRequest;
                    var seen=new HashSet<string>(Messages.Where(m=>m.Discovery!=null && m.Discovery.Volume!=null).Select(m=>m.Discovery.Volume.Id));
                    var card=Card;var authors=ReadingDiscovery.AuthorsToRevisit(Messages);
                    searchTask=Task.Run(()=>WikiBooks.Advance(d,seen,authors,card,fetch,token),token);
                }catch{StopBookSearch();throw;}
                return wait;
            }
            if(!searchTask.IsCompleted)return wait;
            try{
                var result=searchTask.GetAwaiter().GetResult();
                if(CompanionProfiles.Read(store.CardPath).ProfileRevisionId!=profile){ReloadProfile();return wait;}
                return SaveSearch(result,now,step);
            }finally{StopBookSearch();}
        }
    }
}
