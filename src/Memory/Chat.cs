using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.ComponentModel;
using System.Runtime.InteropServices;

namespace WhaleChat
{
    [DataContract]
    public sealed class Message
    {
        // One commit identifier is persisted on the first row. The read stamp follows
        // detached edits in memory; it is independent of evidence revisions.
        [DataMember(EmitDefaultValue=false)] internal string StoreGeneration;
        [DataMember(EmitDefaultValue=false)] internal string ExchangeSignature;
        internal string ReadGeneration,ReadPath;
        internal string[] LocalRecallSources; // Only used while assembling this turn's response.
        internal bool LegacyIdentity;
        // Historical suggestions are preserved on disk but never exposed as accepted facts.
        [DataMember(Name="SuggestedKey",EmitDefaultValue=false)] private string LegacySuggestedKey { get; set; }
        [DataMember(Name="SuggestedValue",EmitDefaultValue=false)] private string LegacySuggestedValue { get; set; }
        [DataMember(EmitDefaultValue=false)] public string Scope, RoleplaySessionId;
        [DataMember(EmitDefaultValue=false)] public SyncReceipt SyncRequest;
        [DataMember(EmitDefaultValue=false)] public string SyncRequestId;
        [DataMember(EmitDefaultValue=false)] public SyncDeviceReceipt SyncDevice;
        [DataMember(EmitDefaultValue=false)] public ScopeSpan[] ScopeSpans;
        [DataMember(EmitDefaultValue=false)] public LearningProposal Proposal;
        [DataMember(EmitDefaultValue=false)] public GrowthRevision Growth;
        [DataMember(EmitDefaultValue=false)] public string GrowthUse, GrowthCommand, GrowthTarget, GrowthProfile;
        [DataMember(EmitDefaultValue=false)] public string ScopeOriginalText;
        [DataMember(EmitDefaultValue=false)] public RoleplayState RoleplayEvent;
        [DataMember(EmitDefaultValue=false)] public PersonalGoal Goal;
        [DataMember(EmitDefaultValue=false)] public PracticePage Practice;
        [DataMember(EmitDefaultValue=false)] public string GrowthCorrection;
        [DataMember(EmitDefaultValue=false)] public ActionExperience Experience;
        [DataMember(EmitDefaultValue=false)] public JournalPage Journal;
        [DataMember(EmitDefaultValue=false)] public ReadingPage Reading;
        [DataMember(EmitDefaultValue=false)] public string DiaryDay;
        [DataMember(EmitDefaultValue=false)] public string DiaryConversation,DiaryOmit;
        [DataMember(EmitDefaultValue=false)] public string DiaryFactText;
        [DataMember(EmitDefaultValue=false)] public int DiarySourceRevision;
        [DataMember(EmitDefaultValue=false)] public DiaryTurn DiaryTurn;
        [DataMember(EmitDefaultValue=false)] public EverydayTurn Everyday;
        [DataMember(EmitDefaultValue=false)] public string EverydayArchiveRoot;
        [DataMember(EmitDefaultValue=false)] public bool DiaryEcho;
        [DataMember(EmitDefaultValue=false)] public ReadingDiscovery Discovery;
        [DataMember(EmitDefaultValue=false)] public string ReadingLink, ReadingMute, ReadingComment, ReadingFrequency;
        [DataMember(EmitDefaultValue=false)] public ReflectionNote Reflection;
        [DataMember(EmitDefaultValue=false)] public bool? PhotoAllowed, JournalPaused;
        [DataMember(EmitDefaultValue=false)] public string JournalLink;
        [DataMember(EmitDefaultValue=false)] public string PhotoHoldSource;
        [DataMember(EmitDefaultValue=false)] public PhotoChange PhotoChange;
        [DataMember(EmitDefaultValue=false)] public string[] PhotoDescriptions;
        [DataMember(EmitDefaultValue=false)] public string[][] PhotoCues;
        [DataMember(EmitDefaultValue = false)] public OwnChoiceEvidence OwnChoice { get; set; }
        [DataMember(EmitDefaultValue = false)] public string DecisionId, DecisionKind, DecisionReason, DecisionSourceId, DecisionOutcome;
        [DataMember(EmitDefaultValue = false)] public string ActivityId, ActivitySourceId, ActivityDescription, ActivitySubject, ActivityState, ActivityRunId;
        [DataMember(EmitDefaultValue = false)] public DateTime? ActivityDue;
        [DataMember(EmitDefaultValue = false)] public bool ActivityQuietAllowed;
        [DataMember(EmitDefaultValue = false)] public int ActivityAttempt, ActivitySourceRevision;
        [DataMember(EmitDefaultValue = false)] public string MessageId { get; set; }
        [DataMember(EmitDefaultValue = false)] public string MemoryId { get; set; }
        [DataMember(EmitDefaultValue = false)] public string PreferenceId { get; set; }
        [DataMember(EmitDefaultValue = false)] public string Owner { get; set; }
        [DataMember(EmitDefaultValue = false)] public int Revision { get; set; }
        [DataMember(EmitDefaultValue = false)] public string[] SourceIds { get; set; }
        [DataMember(EmitDefaultValue = false)] public string[] ContextSources { get; set; }
        [DataMember(EmitDefaultValue = false)] public bool ContextBlocked { get; set; }
        [DataMember(EmitDefaultValue = false)] public bool ScopedReset { get; set; }
        [DataMember(EmitDefaultValue = false)] public string RequestId { get; set; }
        [DataMember(EmitDefaultValue = false)] public string RequestSignature { get; set; }
        [DataMember(EmitDefaultValue = false)] public bool ConsoleEvent { get; set; }
        [DataMember] public bool Mine { get; set; }
        [DataMember] public string Text { get; set; }
        [DataMember(EmitDefaultValue=false)] public int SpokenLength { get; set; }
        [DataMember(EmitDefaultValue=false)] public string SpeechState { get; set; }
        [DataMember(EmitDefaultValue=false)] public bool SpeechInterrupted { get; set; }
        [DataMember(EmitDefaultValue=false)] public string SpeechRunId { get; set; }
        [DataMember] public DateTime When { get; set; }
        [DataMember(EmitDefaultValue = false)] public string PreferenceKey { get; set; }
        [DataMember(EmitDefaultValue = false)] public string PreferenceValue { get; set; }
        [DataMember(EmitDefaultValue = false)] public bool? ResetsModelContext { get; set; }
        [DataMember(EmitDefaultValue = false)] public int Mentions { get; set; }
        [DataMember(EmitDefaultValue = false)] public bool Disliked { get; set; }
        [DataMember(EmitDefaultValue = false)] public bool Tentative { get; set; }
        [DataMember(EmitDefaultValue = false)] public string FollowUpTopic { get; set; }
        [DataMember(EmitDefaultValue = false)] public DateTime? FollowUpDue { get; set; }
        [DataMember(EmitDefaultValue = false)] public string FollowUpState { get; set; }
        [DataMember(EmitDefaultValue=false)] public string FollowUpSourceId { get; set; }
        [DataMember(EmitDefaultValue=false)] public string FollowUpAmendment { get; set; }
        [DataMember(EmitDefaultValue = false)] public bool? QuietMode { get; set; }
        [DataMember(EmitDefaultValue = false)] public bool Proactive { get; set; }
        internal Message WithFollowUpState(string state)
        {
            var copy = (Message)MemberwiseClone();
            copy.FollowUpState = state;
            return copy;
        }
        [DataMember(EmitDefaultValue = false)] public string Scene { get; set; }
        [DataMember(EmitDefaultValue = false)] public string Branch { get; set; }
        [DataMember(EmitDefaultValue = false)] public string PhotoTurn { get; set; }
        [DataMember(EmitDefaultValue = false)] public string WishTopic { get; set; }
        [DataMember(EmitDefaultValue = false)] public string WishQuote { get; set; }
        [DataMember(EmitDefaultValue = false)] public string WishState { get; set; }
        [DataMember(EmitDefaultValue = false)] public string WishFocus { get; set; }
        [DataMember(EmitDefaultValue = false)] public DateTime? WishAsked { get; set; }
        [DataMember(EmitDefaultValue = false)] public bool WishPrompted { get; set; }
        [DataMember(EmitDefaultValue = false)] public string PhotoReason { get; set; }
        [DataMember(EmitDefaultValue = false)] public string[] PhotoPreviews { get; set; }
        [DataMember(EmitDefaultValue = false)] internal string[] PhotoIds;
        internal Message WithoutBranch()
        {
            var copy = (Message)MemberwiseClone();
            copy.Branch = null;
            return copy;
        }
        [DataMember(EmitDefaultValue = false)] public string MemoryTier { get; set; }
        [DataMember(EmitDefaultValue = false)] public string MemoryName { get; set; }
        [DataMember(EmitDefaultValue = false)] public string MemoryNote { get; set; }
        [DataMember(EmitDefaultValue = false)] public string MemoryDate { get; set; }
        [DataMember(EmitDefaultValue = false)] public DateTime? MemoryLastUsed { get; set; }
        [DataMember(EmitDefaultValue=false)] public bool ArchiveRetired { get; set; }
        internal Message Copy() { return (Message)MemberwiseClone(); }
        public string DisplayValue { get { return Disliked ? "不喜欢" + PreferenceValue : PreferenceValue; } }
        internal Message WithoutPreference()
        {
            var copy = (Message)MemberwiseClone();
            copy.PreferenceKey = copy.PreferenceValue = null;
            copy.Disliked = copy.Tentative = false;
            copy.Mentions = 0;
            return copy;
        }
        public Message(bool mine, string text)
        {
            Scope = "companion";
            MessageId = "msg_" + Guid.NewGuid().ToString("N");
            Revision = 1;
            Mine = mine;
            Text = text;
            When = DateTime.UtcNow;
        }
    }

    // The conversation belongs to the character. The desktop window is one client.
    public interface IReplyProvider
    {
        string Reply(string text, IList<Message> history);
    }

    public sealed class LocalDemo : IReplyProvider
    {
        public string Reply(string text, IList<Message> history)
        {
            var last = history.Count == 0 ? null : history[history.Count - 1];
            if (text.Contains("晚安")) return "晚安。今天就聊到这儿，睡个好觉。";
            if (text.Contains("累") || text.Contains("烦")) return "我在呢。你是想说说怎么了，还是想安静待一会儿？";
            if (text.Contains("安静")) return "好，那我在旁边待着。";
            if (text.Contains("高兴") || text.Contains("开心")) return "嗯？这听起来有个故事。是哪一刻让你这么开心？";
            if (text.Contains("聊聊今天")) return "好啊。从今天你最想留住的那一小会儿说起？";
            if (text.Contains("打个招呼") || text.Contains("你好")) return "嗨，我浮上来啦。今天过得怎么样？";
            if (text.Contains("喜欢什么")) return "我喜欢听雨，尤其是落在窗台上、声音忽远忽近的那种。你呢？";
            if (last != null && last.Text.Contains("听雨") && text.Contains("也")) return "原来我们在这件事上是一伙的。";
            string[] replies = { "我在听。你想从哪儿接着说？", "嗯，接着说吧。", "这件事里，你最在意哪一部分？" };
            int previous = last == null ? -1 : Array.IndexOf(replies, last.Text);
            return replies[(previous + 1) % replies.Length];
        }
    }

    public sealed class ChatStore
    {
        [Flags]
        private enum MoveFlags : uint { ReplaceExisting = 1, WriteThrough = 8 }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool MoveFileEx(string source, string destination, MoveFlags flags);
        private readonly string file;
        public ChatStore(string file) { this.file = Path.GetFullPath(file); }
        internal string StorePath {get{return file;}}
        public string DataDirectory { get { return Path.GetDirectoryName(Path.GetFullPath(file)); } }
        internal long BookWriteTime {get{return File.GetLastWriteTimeUtc(file).Ticks;}}
        public string CardPath { get { return Path.Combine(Path.GetDirectoryName(file), "persona.json"); } }
        public string ModelSettingsPath { get { return Path.Combine(Path.GetDirectoryName(file), "model-settings.json"); } }
        internal static FileStream OpenJson(string path)
        {
            // Archives edited by Windows PowerShell may start with a UTF-8 BOM.
            var stream=File.OpenRead(path);
            try {
                if(stream.ReadByte()!=0xef || stream.ReadByte()!=0xbb || stream.ReadByte()!=0xbf) stream.Position=0;
                return stream;
            } catch { stream.Dispose(); throw; }
        }
        public List<Message> Load()
        {
            FileStream stream;
            try { stream = OpenJson(file); }
            catch (FileNotFoundException) { return new List<Message>(); }
            catch (DirectoryNotFoundException) { return new List<Message>(); }
            using (var input = stream)
            {
                var rows = (List<Message>)new DataContractJsonSerializer(typeof(List<Message>)).ReadObject(input);
                if (rows == null || rows.Exists(m => m == null || m.Text == null))
                    throw new InvalidDataException("聊天记录格式有误。");
                string generation=rows.Count==0?null:rows[0].StoreGeneration;
                bool legacy=rows.Count>0 && string.IsNullOrEmpty(rows[0].MessageId);
                if(rows.Count>0 && (string.IsNullOrEmpty(generation) || legacy)){
                    rows[0].StoreGeneration=null;
                    input.Position=0;
                    using(var hash=SHA256.Create())generation="legacy-"+Convert.ToBase64String(hash.ComputeHash(input));
                }
                foreach(var row in rows){row.ReadGeneration=generation;row.ReadPath=file;row.LegacyIdentity=legacy;}
                IdentityLedger.Ensure(rows);
                ContentProvenance.Reconcile(rows);
                FollowUps.Reconcile(rows);
                return rows;
            }
        }
        public void Save(List<Message> rows){SaveAt(rows,DateTime.UtcNow);}
        // A desktop turn retains its user message ID across a storage retry.
        // Sign the intent and selected targets; replay returns the already committed archive.
        public void SaveExchange(List<Message> rows,string userId)
        {
            if(string.IsNullOrWhiteSpace(userId))throw new ArgumentException("缺少对话操作 ID。");
            CommitRows(rows,DateTime.UtcNow,userId);
        }
        static string ExchangeDigest(Message user)
        {
            var values=new[]{user.Text,user.Scope,user.ScopeOriginalText,user.RoleplaySessionId,Roleplay.Json(user.ScopeSpans),
                Roleplay.Json(user.PhotoPreviews == null ? null : user.PhotoPreviews.Select(p => MediaStore.ToBase64(p,user.ReadPath)).ToArray()),Roleplay.Json(user.PhotoChange),Roleplay.Json(user.DiaryTurn),
                user.DiaryTurn==null?user.FollowUpSourceId:null,user.DiaryTurn==null?user.FollowUpTopic:null,Roleplay.Json(user.ContextSources)};
            if(user.Everyday!=null)values=values.Concat(new[]{Roleplay.Json(user.Everyday)}).ToArray();
            using(var sha=SHA256.Create())
                return Convert.ToBase64String(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(Roleplay.Json(values))));
        }
        internal void SaveAt(List<Message> rows,DateTime utc){CommitRows(rows,utc,null);}
        void CommitRows(List<Message> rows,DateTime utc,string userId)
        {
            lock (IdentityLedger.WriteGate) CompanionProfiles.Locked(file,delegate {
                return CompanionProfiles.Locked(CardPath,delegate {
                var previous=Load();
                string exchange=null;
                if(userId!=null){
                    var user=rows.SingleOrDefault(m=>m.Mine && !m.ConsoleEvent && m.MessageId==userId);
                    if(user==null)throw new InvalidDataException("无法定位本次对话。");
                    exchange=ExchangeDigest(user);
                    var saved=previous.FirstOrDefault(m=>m.MessageId==userId);
                    if(saved!=null){
                        if(saved.ExchangeSignature!=exchange)throw new InvalidOperationException("同一对话操作的内容或对象发生了变化。");
                        rows.Clear();rows.AddRange(previous);return true;
                    }
                }
                string baseline=previous.Count==0?null:previous[0].ReadGeneration;
                var byId=previous.ToDictionary(m=>m.MessageId);
                foreach(var m in rows){
                    if(m.ReadGeneration==null){
                        if(byId.ContainsKey(m.MessageId))throw new ConversationConflictException();
                        continue;
                    }
                    bool sameStore=string.Equals(m.ReadPath,file,StringComparison.OrdinalIgnoreCase);
                    if(previous.Count==0 && !sameStore)continue; // import into a new archive
                    if(!sameStore || m.ReadGeneration!=baseline)throw new ConversationConflictException();
                }
                GrowthEngine.ValidatePrior(previous,rows);
                var next = IdentityLedger.PrepareAt(previous,rows,utc);
                if(next.Any(m=>m.Reading!=null && m.Reading.InfluenceProfile!=null || m.Proposal!=null || m.Growth!=null || m.GrowthCommand!=null || m.GrowthUse!=null)){
                    var profile=CompanionProfiles.Read(CardPath);
                    GrowthEngine.Advance(next,previous,profile,utc);
                    DevelopmentDirection.Reconcile(next,previous,profile);
                }
                PersonalBooks.DateNewPages(next,previous);
                if(userId!=null)next.First(m=>m.MessageId==userId).ExchangeSignature=exchange;
                if(next.Count>0){
                    // Preserve the legacy top-level array and byte-stable no-op saves.
                    bool migrated=previous.Count>0 && previous[0].StoreGeneration==null;
                    foreach (var row in next.Where(m=>m.PhotoPreviews!=null)) {
                        Message prior; byId.TryGetValue(row.MessageId,out prior);
                        MediaStore.Store(row,file,prior);
                    }
                    bool changed=migrated || next.Count!=previous.Count || !previous.Zip(next,MessageGraph.Equal).All(equal=>equal);
                    if(changed){
                        if(migrated){
                            string backup=file+(previous[0].LegacyIdentity?".pre-identity.bak":".pre-generation.bak");
                            if(!File.Exists(backup))File.Copy(file,backup,false);
                        }
                        next[0].StoreGeneration=Guid.NewGuid().ToString("N");
                        WriteJson(file,next);
                        if(previous.Any(m=>m.MemoryTier=="long"))SemanticRecall.PruneArchive(DataDirectory,next);
                    }
                    foreach(var m in next){m.ReadGeneration=next[0].StoreGeneration;m.ReadPath=file;m.LegacyIdentity=false;}
                }else if(!File.Exists(file))WriteJson(file,next);
                rows.Clear(); rows.AddRange(next);
                return true;
                });
            });
        }
        public List<Message> PreviewMigration() { return Load(); }
        public void ReviseMemory(string requestId, string id, int expectedRevision, string value, bool forget, bool dislike)
        {
            lock (IdentityLedger.WriteGate) {
                var rows = Load();
                if (IdentityLedger.Revise(rows, requestId, id, expectedRevision, value, forget, dislike)) Save(rows);
            }
        }
        public void ExportRecent(string destination, List<Message> rows)
        {
            string path = Path.GetFullPath(destination);
            if (string.Equals(path, Path.GetFullPath(file), StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, Path.GetFullPath(CardPath), StringComparison.OrdinalIgnoreCase)
                || string.Equals(path, Path.GetFullPath(ModelSettingsPath), StringComparison.OrdinalIgnoreCase))
                throw new IOException("请选择与聊天记录和模型配置不同的文件名。");
            WriteJson(destination, RecentChat.From(rows, RecentChat.DefaultRounds));
        }
        internal static void WriteJson<T>(string destination, T data)
        {
            AtomicWrite(destination,stream=>new DataContractJsonSerializer(typeof(T)).WriteObject(stream,data));
        }
        internal static void WriteVector(string destination,float[] vector)
        {
            var bytes=new byte[vector.Length*sizeof(float)];
            Buffer.BlockCopy(vector,0,bytes,0,bytes.Length);
            AtomicWrite(destination,stream=>stream.Write(bytes,0,bytes.Length));
        }
        static void AtomicWrite(string destination,Action<FileStream> write)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            string temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    write(output);
                    output.Flush(true);
                }
                if (!MoveFileEx(temp, destination, MoveFlags.ReplaceExisting | MoveFlags.WriteThrough))
                    throw new IOException("文件写入失败。", new Win32Exception(Marshal.GetLastWin32Error()));
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
