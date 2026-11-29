using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace WhaleChat
{
    public sealed class SemanticRecall : IDisposable
    {
        const int Dim=1024;
        const double MinScore=0.64; // Initial threshold for Qwen3-Embedding-0.6B Q8_0, pending live calibration.
        const string Instruction="Instruct: Given a Chinese personal conversation query, retrieve past events that answer the query.\nQuery: ";
        readonly string cache;
        readonly ILocalVectors vectors;
        public string Status {get; private set;}
        public bool Installed {get {return vectors.Installed;}}
        internal ILocalVectors Vectors {get {return vectors;}}
        public SemanticRecall(string directory, ILocalVectors vectors)
        {
            cache=Path.Combine(directory,"qwen-06b-q8-v1-index");
            this.vectors=vectors;
            Status=Installed?"Qwen 已安装，回忆时启动。":"Qwen 未安装，使用本地文本检索。";
        }
        static bool Active(Message m, DateTime now,List<Message> history)
        {
            return (m.MemoryTier=="long" || m.MemoryTier=="permanent") && MemoryCycle.Recallable(m,now,history) && IdentityLedger.MemoryUsable(m,history);
        }
        static string Content(Message m) { return m.MemoryName+"。"+m.MemoryNote; }
        static string Hash(string text)
        {
            using(var sha=SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-","").ToLowerInvariant();
        }
        public void Prune(List<Message> rows)
        {
            PruneIndex(cache,rows);
        }
        internal static void PruneArchive(string directory,List<Message> rows)
        {
            PruneIndex(Path.Combine(directory,"qwen-06b-q8-v1-index"),rows);
        }
        static void PruneIndex(string cache,List<Message> rows)
        {
            try
            {
                if(!Directory.Exists(cache)) return;
                var live=new HashSet<string>(rows.Where(m=>Active(m,DateTime.UtcNow,rows)).Select(m=>Hash(Content(m))+".qv"));
                foreach(string file in Directory.GetFiles(cache,"*.qv"))
                    if(!live.Contains(Path.GetFileName(file))) File.Delete(file);
            }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }
        static bool Valid(float[] v)
        {
            return v!=null && v.Length==Dim && v.All(x=>!float.IsNaN(x) && !float.IsInfinity(x)) && v.Any(x=>x!=0);
        }
        float[] Read(string id)
        {
            try
            {
                var file=new FileInfo(Path.Combine(cache,id+".qv"));
                if(!file.Exists || file.Length!=Dim*4) return null;
                var v=new float[Dim];
                Buffer.BlockCopy(File.ReadAllBytes(file.FullName),0,v,0,Dim*4);
                return Valid(v)?v:null;
            }
            catch(IOException) { return null; }
            catch(UnauthorizedAccessException) { return null; }
        }
        void Write(string id,float[] vector)
        {
            Directory.CreateDirectory(cache);
            ChatStore.WriteVector(Path.Combine(cache,id+".qv"),vector);
        }
        // Encoding runs outside the archive lock. A late batch must validate the
        // saved sources while holding the same lock as deletion and cache pruning.
        void CacheBatch(List<Message> docs,string[] batch,float[][] values)
        {
            var source=docs.FirstOrDefault(m=>m.ReadPath!=null);
            Action<IEnumerable<Message>> write=live=>{
                var contents=new HashSet<string>(live.Select(Content));
                for(int j=0;j<batch.Length;j++)
                    if(contents.Contains(batch[j]))Write(Hash(batch[j]),values[j]);
            };
            if(source==null){write(docs);return;}
            CompanionProfiles.Locked(source.ReadPath,delegate{
                var saved=new ChatStore(source.ReadPath).Load();
                write(MemoryCycle.CurrentHits(docs,saved,DateTime.UtcNow));
                return true;
            });
        }
        static double Cosine(float[] a,float[] b)
        {
            double dot=0, aa=0, bb=0;
            for(int i=0;i<a.Length;i++) { double x=a[i], y=b[i]; dot+=x*y; aa+=x*x; bb+=y*y; }
            return dot/Math.Sqrt(aa*bb);
        }
        public static string Query(string text)
        {
            foreach(string cmd in new[]{"回忆往事：","回忆往事:","回忆：","回忆:"})
                if(text.StartsWith(cmd)) return text.Substring(cmd.Length).Trim();
            if(MemoryCycle.Control(text) || PreferenceMemory.IsEdit(text) || PreferenceMemory.IsLookup(text)) return null;
            if (text.StartsWith("说说") || text.StartsWith("聊聊") || text.Contains("上回") || text.TrimEnd('？','?').EndsWith("结果呢"))
                return text;
            if (text.StartsWith("我") && new[]{"哪","过什么","通过了吗","考得怎么样"}.Any(text.Contains))
                return text;
            return new[]{"还记得","记不记得","还记不记得","上次","以前那","之前那","那次","那回","那件事","曾经","哪次"}.Any(text.Contains)?text:null;
        }
        public async Task<List<Message>> Search(List<Message> history,string query,CancellationToken token)
        {
            return await Search(history,query,token,false).ConfigureAwait(false);
        }

        public static string TurnQuery(List<Message> history,string text)
        {
            history=ScopePolicy.Companion(history);

            if (Regex.IsMatch(text, @"^(?:(?:上次|上回|之前|那次)[，, ]*)?(?:我(?:的)?(?:朋友|同学|同事|室友)|朋友|同事|室友)(?:上次|上回|之前|的|搬|住|学|练|考)") &&
                !new[]{"我们","咱们","和我","跟我","陪我","帮我","我俩"}.Any(text.Contains)) return null;
            string query = Query(text);
            // Possessive questions about a completed event can omit an explicit recall cue.
            if(query==null && Regex.IsMatch(text,@"^(?:我(?:的|那)|咱们(?:的|那)|我们(?:的|那)).{1,40}(?:当时|最后|后来|那天).{0,24}(?:什么|哪|谁|几|多久|多少)") &&
                !Regex.IsMatch(text,@"打算|计划|要不要|适合|应该|怎么选|如果|假如"))query=text;
            if (query == null) return null;
            if ((text.StartsWith("回忆：") || text.StartsWith("回忆:")) && PreferenceRecall.Find(query,history).Count > 0)
                return null;
            return query;
        }

        // Only a unique clue in the stored summary can fill an empty vector result.
        // A partial title alone frequently refers to a different event on the same topic.
        internal const string NoEvidenceReply="我手头没有能确认这件事的记录。你还记得一点线索吗？";
        internal static bool NeedsEvidence(string query,IEnumerable<Message> recent)
        {
            if(!Regex.IsMatch(query,@"什么|哪|谁|多久|多少|几[个次天]|结果呢") ||
                !Regex.IsMatch(query,@"上次|上回|那次|那回|之前|当时|后来|最后|还记得|曾经") ||
                Regex.IsMatch(query,@"如果|假如|打算|要不要|应该|怎么选|你更喜欢|你会选"))return false;
            string clue=Regex.Replace(query,@"我们|咱们|我的|那次|那回|上次|上回|之前|当时|后来|最后|还记得|曾经|什么|哪里|哪个|是谁|多少|那个|那台|的是|结果呢|[，,。？！?\s]"," ");
            var words=new HashSet<string>();
            foreach(string part in clue.Split(' '))for(int i=1;i<part.Length;i++)words.Add(part.Substring(i-1,2));
            return !recent.Any(m=>m.Mine && !Regex.IsMatch(m.Text,@"[？?]|什么|哪[个里种]|是谁|还记得|吗[。！]?$") &&
                words.Any(w=>m.Text.Contains(w)));
        }

        static Message SummaryFallback(List<Message> ranked,List<Message> archive,string query)
        {
            if (ranked.Count == 0 || string.IsNullOrWhiteSpace(query)) return null;
            var clues = new HashSet<string>();
            for (int i = 1; i < Math.Min(query.Length,180); i++)
                if (char.IsLetterOrDigit(query[i-1]) && char.IsLetterOrDigit(query[i]))
                    clues.Add(query.Substring(i-1,2));
            clues.ExceptWith(new[]{"上次","之前","以前","那次","那回","上回","记得","我的","我们","那个","这个","什么","怎么","已经","了吗","了没","的是","结果","时候","记忆","后来","当时"});
            var supported = ranked.Where(m => !string.IsNullOrEmpty(m.MemoryNote) &&
                clues.Any(c => m.MemoryNote.Contains(c) &&
                    !archive.Any(other => other != m &&
                        ((other.MemoryName ?? "").Contains(c) || (other.MemoryNote ?? "").Contains(c))))).Take(2).ToList();
            return supported.Count == 1 ? supported[0] : null;
        }

        // A lower-scoring match needs two independent clues and a clear lead.
        // Keep these short Chinese descriptions out of the vector-only benchmark.
        static bool SupportsDescription(string query, Message row)
        {
            string content = Content(row);
            var strings = Regex.Match(query, @"([一二三四五六七八九十\d]+)(?:根|条)?弦");
            if (strings.Success && (query.Contains("学") || query.Contains("练")))
            {
                string count = strings.Groups[1].Value;
                bool described = content.Contains(count+"弦") || content.Contains(count+"根弦");
                // 古琴 is also called 七弦琴. An explicitly described seven-string
                // instrument elsewhere in the archive is a competing candidate.
                if (count == "七" || count == "7") described |= content.Contains("古琴");
                return described && new[]{"学","练","课","指法"}.Any(content.Contains);
            }
            if (!(query.Contains("搬") || query.Contains("住"))) return false;
            return new[]{"新家","搬家","搬到","住处","新租","住在","乔迁"}.Any(content.Contains)
                && new[]{"巷","街","路","小区","公寓","宿舍"}.Any(unit=>query.Contains(unit) && content.Contains(unit));
        }

        // Benchmarks request vector-only results on the identical active archive.
        public async Task<List<Message>> Search(List<Message> history,string query,CancellationToken token,bool vectorsOnly)
        {
            var ranked=await Rank(history,query,token,vectorsOnly).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            var source=ranked.FirstOrDefault(m=>m.ReadPath!=null);
            if(source==null)return ranked;
            var current=new ChatStore(source.ReadPath).Load();
            // The turn can promote a seven-day-old item before its atomic commit.
            // Its snapshot remains valid if nobody else changed the saved generation.
            if(current.Count>0 && current[0].ReadGeneration==source.ReadGeneration)return ranked;
            return MemoryCycle.CurrentHits(ranked,current,DateTime.UtcNow).ToList();
        }
        async Task<List<Message>> Rank(List<Message> history,string query,CancellationToken token,bool vectorsOnly)
        {
            DateTime now=DateTime.UtcNow;
            var lexical=MemoryCycle.Recall(history,query).Where(m=>m.MemoryTier=="permanent" || Active(m,now,history)).ToList();
            var hidden=MemoryCycle.SupersededEverydayRows(history,now);
            var docs=history.Where(m=>Active(m,now,history) && !hidden.Contains(m.MessageId)).ToList();
            if(vectorsOnly && !Installed) throw new InvalidOperationException("本地 Qwen 未就绪。");
            if(query.Length==0 || docs.Count==0) return vectorsOnly ? new List<Message>() : lexical;
            if(!Installed) return lexical;
            try
            {
                var exact=lexical.Where(m=>query.Contains(m.MemoryName) || (query.Length>=2 && m.MemoryNote.Contains(query))).ToList();
                if(!vectorsOnly && exact.Any(m=>query.Contains(m.MemoryName))) return exact;
                var indexed=new Dictionary<string,float[]>();
                var remaining=new List<string>();
                foreach(string doc in docs.Select(Content).Distinct())
                {
                    var v=Read(Hash(doc));
                    if(v==null) remaining.Add(doc); else indexed.Add(doc,v);
                }
                for(int i=0;i<remaining.Count;i+=8)
                {
                    token.ThrowIfCancellationRequested();
                    var batch=remaining.Skip(i).Take(8).ToArray();
                    var values=await vectors.Encode(batch,token).ConfigureAwait(false);
                    if(values==null || values.Length!=batch.Length || !values.All(Valid)) throw new InvalidDataException("索引向量无效");
                    for(int j=0;j<batch.Length;j++)
                    {
                        indexed[batch[j]]=values[j];
                        token.ThrowIfCancellationRequested();
                    }
                    CacheBatch(docs,batch,values);
                }
                string shortQuery=query.Length<=512?query:query.Substring(0,512);
                var result=await vectors.Encode(new[]{Instruction+shortQuery},token).ConfigureAwait(false);
                token.ThrowIfCancellationRequested();
                if(result==null || result.Length!=1 || !Valid(result[0])) throw new InvalidDataException("查询向量无效");
                var ranked=docs.Select(m=>new {row=m,score=Cosine(indexed[Content(m)],result[0])})
                    .OrderByDescending(hit=>hit.score).ThenByDescending(hit=>hit.row.When).ToList();
                var semantic=ranked.TakeWhile(hit=>hit.score>=MinScore).ToList();
                Status="本次已使用本地 Qwen 检索。";
                if(vectorsOnly) return semantic.Select(hit=>hit.row).Take(3).ToList();
                if (exact.Count == 0 && semantic.Count == 0)
                {
                    var match = SummaryFallback(lexical,MemoryCycle.Facts(history).ToList(),query);
                    if (match != null) return new List<Message>{match};
                    var best = ranked[0];
                    if (query.Contains("我") && query.Contains("哪") && best.score >= 0.50 &&
                        !new[]{"打算","计划","要不要","适合","应该"}.Any(query.Contains) &&
                        (ranked.Count == 1 || best.score - ranked[1].score >= 0.08) &&
                        SupportsDescription(query,best.row) && !ranked.Skip(1).Any(h=>SupportsDescription(query,h.row)))
                        return new List<Message>{best.row};
                }
                return exact.Concat(semantic.Select(hit=>hit.row)).Distinct().Take(3).ToList();
            }
            catch(OperationCanceledException) { if(token.IsCancellationRequested) throw; Status="Qwen 超时，本次使用文本检索。"; }
            catch(Exception e) { Status="Qwen 暂不可用，本次使用文本检索（"+e.GetType().Name+"）。"; }
            if(vectorsOnly) throw new InvalidOperationException(Status);
            return lexical;
        }
        public void Dispose() { vectors.Dispose(); }
    }
}
