using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;

namespace WhaleChat
{
    // Only public catalog terms leave the device. Reading notes, profile and chat are kept local.
    internal static class WikiBooks
    {
        sealed class Collection
        {
            internal readonly string Lang,Prefix,Author,Genre,Theme,Terms,Region;
            internal Collection(string lang,string prefix,string author,string genre,string theme,string terms,string region)
            {Lang=lang;Prefix=prefix;Author=author;Genre=genre;Theme=theme;Terms=terms;Region=region;}
            internal string Api {get{return "https://"+Lang+".wikisource.org/w/api.php?format=json&formatversion=2&";}}
        }
        static readonly Collection[] Catalogs={
            new Collection("zh","聊齋志異/","蒲松龄","小说","追问缘由","疑|問|怪|夢|異|見|言|知","中国"),
            new Collection("zh","儒林外史/","吴敬梓","小说","体察人情","說|笑|人|朋友|父|親|客","中国"),
            new Collection("zh","徐霞客遊記/","徐霞客","纪行文学","留心景物","山|水|石|風|溪|雨|雲","中国"),
            new Collection("es","El ingenioso hidalgo Don Quijote de la Mancha (1608)/","米格尔·德·塞万提斯","小说","追问缘由","sancho|don quixote|quixote|escudero|cauallero","西班牙")
        };
        internal static ReadingDiscovery Idea(Message end,ReadingBook book,string profile,int attempt)
        {
            bool quixote=book.Id=="world-windmills-v1" || book.Download!=null && book.Download.Collection==Catalogs[3].Prefix;
            int index=quixote && NextChapter(book)!=null && attempt%3==0?3:((book.Theme=="留心景物"?2:book.Theme=="体察人情"?1:0)+attempt)%3;
            string question=quixote && index==3?"读到这里，桑丘和骑士接下来各会怎样看待同一件事？":
                index==2?"换一位远行的人，会留意到怎样的景物？":index==1?"换一个故事，我还能从人物说话的小地方看出他们怎样待人吗？":"换一个故事，最初以为的缘由，到后来还站得住吗？";
            string note=end.Reading.Feeling??"";
            if(!quixote && attempt==0){
                var questionInNote=Regex.Match(note,@"(?:^|[。！：:])([^。！？：:]{4,72}[？?])$");
                if(questionInNote.Success)question=questionInNote.Groups[1].Value;
                else if(Regex.IsMatch(note,"(清静|清響|清响|那份静).*(离开|難以久留|难以久留)"))
                    question="同是安静的地方，为什么有的让人想留下，有的反倒让人想走？";
                else if(Regex.IsMatch(note,"亲耳|听见漏掉|听见了什么"))
                    question="换一位讲述者，亲自听见的和听人说的，会让他得出同样的判断吗？";
            }
            return new ReadingDiscovery{Anchor=end.MessageId,Profile=profile,State="idea",Attempt=attempt,Route=index.ToString(CultureInfo.InvariantCulture),
                Question="读"+book.Label+"时，我划下「"+end.Reading.Quote+"」。"+question,
                Chapter=index==3?NextChapter(book):null};
        }
        static string NextChapter(ReadingBook book)
        {
            if(book.Download==null)return "IX";
            var match=Regex.Match(book.Title,@"Capitulo ([IVXLCDM]+)$");
            if(!match.Success)return "IX";
            return Following(match.Groups[1].Value);
        }
        static string Following(string chapter)
        {
            for(int n=1;n<52;n++)if(Roman(n)==chapter)return Roman(n+1);
            return null;
        }
        static string Roman(int n)
        {
            string result="";
            int[] values={50,40,10,9,5,4,1};string[] marks={"L","XL","X","IX","V","IV","I"};
            for(int i=0;i<values.Length;i++)while(n>=values[i]){result+=marks[i];n-=values[i];}
            return result;
        }

        static readonly HttpClient Client=CreateClient();
        static HttpClient CreateClient()
        {
            ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            var c=new HttpClient(new HttpClientHandler{AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate,UseCookies=false,AllowAutoRedirect=false});
            c.Timeout=TimeSpan.FromSeconds(18);c.MaxResponseContentBufferSize=4*1024*1024;
            c.DefaultRequestHeaders.UserAgent.ParseAdd("WhaleChat/0.42 (desktop reading companion; MediaWiki catalog)");
            return c;
        }
        static readonly object RequestGate=new object();
        static DateTime nextRequestUtc;
        internal static string Request(string uri,CancellationToken token)
        {
            lock(RequestGate){
                var delay=nextRequestUtc-DateTime.UtcNow;
                if(delay>TimeSpan.Zero && token.WaitHandle.WaitOne(delay))token.ThrowIfCancellationRequested();
                nextRequestUtc=DateTime.UtcNow.AddMilliseconds(850);
            }
            using(var r=Client.GetAsync(uri,token).GetAwaiter().GetResult()){
                r.EnsureSuccessStatusCode();return r.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            }
        }
        static Dictionary<string,object> Json(string json)
        {
            var d=new JavaScriptSerializer{MaxJsonLength=4*1024*1024}.Deserialize<Dictionary<string,object>>(json);
            if(d==null || d.ContainsKey("error"))throw new FormatException("馆藏接口暂不可用");return d;
        }
        static string Plain(string s)
        {return Regex.Replace(WebUtility.HtmlDecode(Regex.Replace(s??"","<[^>]+>","")),@"\s+"," ").Trim();}
        static string Short(string s,int n){return s.Length<=n?s:s.Substring(0,n);}
        static IEnumerable<BookListing> Search(Collection c,string term,int offset,bool withinCollection,Func<string,CancellationToken,string> read,CancellationToken token)
        {
            var data=Json(read(c.Api+"action=query&list=search&srnamespace=0&srlimit=12&sroffset="+offset+"&srsearch="+Uri.EscapeDataString(term+(withinCollection?"prefix:"+c.Prefix:"")),token));
            var query=(Dictionary<string,object>)data["query"];
            foreach(Dictionary<string,object> r in (System.Collections.IEnumerable)query["search"]){
                var title=Convert.ToString(r["title"]);
                if(withinCollection && !title.StartsWith(c.Prefix,StringComparison.Ordinal) || title.Length>160 || Regex.IsMatch(title,"目錄|總目|序言|校勘|附錄|判決書|判决书|有限公司|消歧義"))continue;
                yield return new BookListing{Page=Convert.ToInt32(r["pageid"]),Title=title,Description=Short(Plain(Convert.ToString(r["snippet"])),160)};
            }
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]
        static extern int LCMapStringEx(string locale,uint flags,string src,int size,StringBuilder dest,int capacity,IntPtr version,IntPtr reserved,IntPtr handle);
        static string SimpleTitle(string title)
        {
            var buffer=new StringBuilder(title.Length*2+1);
            return LCMapStringEx("zh-CN",0x02000000,title,title.Length,buffer,buffer.Capacity,IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)>0?buffer.ToString():title;
        }
        static string OldAuthor(Dictionary<string,object> parsed)
        {
            object raw;if(!parsed.TryGetValue("categories",out raw))return null;
            var categories=((System.Collections.IEnumerable)raw).Cast<Dictionary<string,object>>().Select(x=>Convert.ToString(x["category"]));
            if(!categories.Any(name=>Regex.IsMatch(name,"古文觀止|北宋|南宋|先秦|唐[朝代文詩]|宋[朝代文詩]|明[朝代文詩]|清[朝代文詩]|元[朝代文詩]|漢[朝代文]|魏晉|南北朝")))return null;
            var author=Regex.Match((string)parsed["text"],"title=\"Author:([^\"<>]{1,60})\"");
            return author.Success?WebUtility.HtmlDecode(author.Groups[1].Value):null;
        }

        static string[] Passages(string html)
        {
            string body=Regex.Replace(html,@"(?is)<(style|script|table|sup|aside|figure)\b[^>]*>.*?</\1\s*>","");
            // Scans sometimes carry the opening letter as an image (e.g. the 1608 Quixote).
            body=Regex.Replace(body,@"(?is)<img\b[^>]*?\balt=""([A-Za-zÀ-ÿ])""[^>]*>","$1");
            var parts=new List<string>();
            foreach(Match p in Regex.Matches(body,@"(?is)<p\b[^>]*>(.*?)</p\s*>")){
                string text=Plain(p.Groups[1].Value);
                if(text.Length<15 || Regex.IsMatch(text,@"(?i)公有領域|公有领域|著作權|版权|維基文庫|维基文库|public domain|creativecommons|wikisource|mw-parser|licencia|dominio público"))continue;
                string block="";
                foreach(Match sentence in Regex.Matches(text,@"[^。！？.!?]+[。！？.!?]+[」』”’]?|[^。！？.!?]+$")){
                    var line=sentence.Value.Trim();if(line.Length==0 || line.Length>650)continue;
                    block+=(block.Length>0 && line[0]<256?" ":"")+line;
                    if(block.Length>=58){parts.Add(block);block="";}
                    if(parts.Count==7)return parts.ToArray();
                }
                if(block.Length>10)parts.Add(block);
                if(parts.Count==7)break;
            }
            return parts.ToArray();
        }
        static ReadingDiscovery CopyState(ReadingDiscovery d)
        {return new ReadingDiscovery{Anchor=d.Anchor,Profile=d.Profile,Question=d.Question,Route=d.Route,Attempt=d.Attempt,Listings=d.Listings,Detail=d.Detail,Chapter=d.Chapter};}
        internal static ReadingDiscovery Advance(ReadingDiscovery prior,HashSet<string> seen,HashSet<string> authors,PersonaCard card,Func<string,CancellationToken,string> read,CancellationToken token)
        {
            var result=CopyState(prior);var c=Catalogs[int.Parse(prior.Route,CultureInfo.InvariantCulture)];
            try{
                if(prior.State=="idea"){
                    var found=new List<BookListing>();
                    // Search the wider catalogue by interest, including authors and titles unknown at build time.
                    if(c.Lang=="zh"){
                        string keyword=c.Theme=="留心景物"?"intitle:記 遊 山":c.Theme=="体察人情"?"intitle:送 序 友":"intitle:記 聞 見";
                        var outside=Search(c,keyword,(prior.Attempt/3+seen.Count/3)*6,false,read,token);
                        found.AddRange(outside.Where(b=>!ReadingBook.Shelf.Any(local=>SimpleTitle(b.Title.Split('/')[0])==local.Title)).Take(2));
                    }
                    if(c.Lang=="es" && prior.Chapter!=null)
                        found.AddRange(Search(c,"intitle:\"Capitulo "+prior.Chapter+"\" ",0,true,read,token).Where(b=>b.Title.EndsWith(" "+prior.Chapter,StringComparison.Ordinal)));
                    int skip=seen.Count(id=>id.StartsWith("ws-"+c.Lang+"-",StringComparison.Ordinal));
                    try{
                        if(c.Lang=="es" && prior.Chapter!=null){
                            var following=Following(prior.Chapter);
                            if(following!=null)found.AddRange(Search(c,"intitle:\"Capitulo "+following+"\" ",0,true,read,token)
                                .Where(b=>b.Title.EndsWith(" "+following,StringComparison.Ordinal)));
                        }else{
                            var batch=Search(c,"",prior.Attempt/3*12,true,read,token).ToList();
                            if(batch.Count==0 && prior.Attempt>=3)batch=Search(c,"",0,true,read,token).ToList();
                            found.AddRange(batch);
                        }
                    }catch(Exception){token.ThrowIfCancellationRequested();if(found.Count==0)throw;}
                    if(c.Lang!="es" && found.All(b=>seen.Contains("ws-"+c.Lang+"-"+b.Page)) && skip>0)
                        found.AddRange(Search(c,"",Math.Max(12,skip/12*12),true,read,token));
                    result.Listings=found.GroupBy(b=>b.Page).Select(g=>g.First()).Where(b=>!seen.Contains("ws-"+c.Lang+"-"+b.Page)).Take(4).ToArray();
                    result.State=result.Listings.Length>0?"listed":"declined";
                    if(result.State=="declined")result.Detail="这批目录里还没有未读的合适作品。";
                    return result;
                }
                // Clone listings before appending preview evidence. The catalog receipt is immutable.
                result.Listings=prior.Listings.Select(b=>new BookListing{Page=b.Page,Title=b.Title,Description=b.Description}).ToArray();
                int best=0;bool hadFailure=false;
                foreach(var b in result.Listings){
                    token.ThrowIfCancellationRequested();
                    try{
                        var data=Json(read(c.Api+"action=parse&prop=text%7Crevid%7Ccategories&pageid="+b.Page,token));
                        var parsed=(Dictionary<string,object>)data["parse"];
                        if(Convert.ToInt32(parsed["pageid"])!=b.Page || (string)parsed["title"]!=b.Title)continue;
                        bool inCollection=b.Title.StartsWith(c.Prefix,StringComparison.Ordinal);
                        string author=inCollection?c.Author:OldAuthor(parsed);
                        if(author==null)continue;
                        long revision=Convert.ToInt64(parsed["revid"]);if(revision<=0)continue;
                        var parts=Passages((string)parsed["text"]);if(parts.Length<2)continue;
                        b.Preview=Short(parts[0],100);
                        var cues=c.Terms.Split('|').Where(k=>parts.Take(2).Any(p=>p.IndexOf(k,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
                        int score=cues.Count*2+cues.Count(k=>b.Description.IndexOf(k,StringComparison.OrdinalIgnoreCase)>=0);
                        score+=cues.Count(k=>prior.Question.IndexOf(k,StringComparison.OrdinalIgnoreCase)>=0);
                        if(cues.Count>0 && card.Interests!=null && card.Interests.Contains(author))score+=3;
                        if(c.Lang=="es" && prior.Chapter!=null && b.Title.EndsWith(" "+prior.Chapter,StringComparison.Ordinal))score+=12;
                        if(score==0)continue;
                        var v=new DownloadedText{Id="ws-"+c.Lang+"-"+b.Page,Title=b.Title,Collection=inCollection?c.Prefix:b.Title.Split('/')[0],Sections=parts,Region=c.Region,Genre=inCollection?c.Genre:"古典文学",Theme=c.Theme,
                            Author=author,Url="https://"+c.Lang+".wikisource.org/w/index.php?oldid="+revision,
                            Why=prior.Question+" 试读《"+b.Title+"》时，我划下了「"+b.Preview+"」，想沿着它往下读"};
                        if(ReadingTaste.Avoids(card,v.Book()))continue;
                        b.EligibleAuthor=author;
                        if(authors.Contains(author)){
                            score+=2;v.Why+="。上次有别的作者可挑，我选了"+author+"的文字，也真的读完了选段";
                        }
                        if(score<=best)continue;
                        best=score;result.Volume=v;
                    }catch(OperationCanceledException){if(token.IsCancellationRequested)throw;hadFailure=true;}
                    catch(Exception){hadFailure=true;}
                }
                result.State=result.Volume!=null?"shelved":hadFailure?"unavailable":"declined";
                result.Detail=result.Volume!=null?null:hadFailure?"看到目录了，正文暂时没取齐。":"我看过这批候选，暂时没有想接着读的选段。";
            }catch(OperationCanceledException){if(token.IsCancellationRequested)throw;result.State="unavailable";result.Detail="找书时连接超时，先记下这个问题。";}
            catch(Exception error){result.State="unavailable";result.Detail="目录暂不可用，等以后再找。";System.Diagnostics.Trace.TraceInformation("Book catalog: {0}",error.GetBaseException().Message);}
            return result;
        }
    }
}
