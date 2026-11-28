using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal sealed class AlbumLeaf
    {
        internal Message Row, Source;
        internal string Key {get{return Row.Journal.Id;}}
        internal string Label {get{return Row.Journal.Saved.ToLocalTime().ToString("yyyy-MM-dd")+"  "+Row.Journal.Title;}}
    }
    internal sealed class DiaryPassage
    {
        internal string Day, Heading, Body, AlbumId, SourceId, Topic;
        internal DateTime When;
    }
    internal sealed class PersonalBooks
    {
        internal readonly List<AlbumLeaf> Album=new List<AlbumLeaf>();
        internal readonly List<DiaryPassage> Diary=new List<DiaryPassage>();
        static readonly Regex Note=new Regex(@"^(?:请|麻烦)?(?:帮我|替我)?(?:把(?:这件事|这句话|这段话))?(?:记[进入在]|写[进入在])(?:你[的那]?)?(?:今天的)?日记(?:本)?(?:里)?[：:,，]\s*(?<note>[\s\S]+)$|^(?:请|麻烦)?(?:帮我|替我)?把(?<note>[\s\S]+?)(?:记[进入]|写[进入])(?:你的)?(?:今天的)?日记(?:本)?(?:里)?[。！!]*$");
        internal static string Payload(string text)
        {
            var match=Note.Match((text??"").Trim());
            return match.Success?match.Groups["note"].Value.Trim():null;
        }
        static bool Available(Message m){return !m.ContextBlocked && (m.MemoryTier!="removed" || m.ArchiveRetired) && ScopePolicy.IsCompanion(m);}
        static string Day(DateTime t){return t.ToLocalTime().ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);}

        internal static string Respond(Message user,List<Message> rows)
        {
            var role=Roleplay.Current(rows);
            if(user.Scope!="companion" || !Available(user) || role!=null && role.Status!="ended")return null;
            string note=Payload(user.Text);
            if(string.IsNullOrWhiteSpace(note))return null;
            if(note.Length>600)return "这段超过一页便笺的篇幅了。挑出最想留下的六百字，我再记进日记。";
            user.DiaryDay=Day(user.When);
            return "好，我把你想留住的这件事记在今天的日记里了。";
        }

        // A stable local date lives with the original evidence. No second copy of a photo or chat is stored.
        internal static void DateNewPages(List<Message> rows,List<Message> previous)
        {
            var existing=previous.ToDictionary(m=>m.MessageId);
            var marked=new HashSet<string>(rows.Where(m=>m.DiaryConversation!=null).Select(m=>m.DiaryDay));
            for(int i=0;i<rows.Count;i++){
                var m=rows[i];
                if(m.DiaryDay!=null || !Available(m))continue;
                Message old;existing.TryGetValue(m.MessageId,out old);
                if(m.Reading!=null && old==null)m.DiaryDay=Day(m.When);
                else if(m.Journal!=null && m.Journal.State=="saved" && (old==null || old.Journal==null || old.Journal.State!="saved"))m.DiaryDay=Day(m.Journal.Saved);
                else if(i>0 && old==null && !m.Mine && !m.ConsoleEvent && !m.Proactive && m.Scope=="companion" && m.RoleplaySessionId==null && !m.DiaryEcho){
                    var source=rows[i-1];
                    if(!marked.Contains(Day(source.When)) && source.Mine && !source.ConsoleEvent && source.Scope=="companion" && source.RoleplaySessionId==null && Available(source)
                        && source.PhotoPreviews==null && !existing.ContainsKey(source.MessageId) && Milestone(source.Text)){
                        source.DiaryConversation=source.MessageId;source.DiarySourceRevision=source.Revision;source.DiaryDay=Day(source.When);marked.Add(source.DiaryDay);
                    }
                }
            }
        }
        static bool Milestone(string text)
        {
            if(string.IsNullOrWhiteSpace(text) || text.Length>180 || Regex.IsMatch(text,"[？?「“]|如果|假如|打算|希望|想象|台词|演[一场]|朋友说|听说|保密|私下|别留|别放|[别不莫].{0,6}(?:记|写|存)|不要|没能|差点|并没"))return false;
            return Regex.IsMatch(text,@"^(?:我)?(?:今天|刚刚|刚才|这周)(?:我|终于|总算|第一次|刚|已经).{0,45}(?:完成了|做完了|画完了|写完了|通过了|收到了|拿到了|学会了|收尾了|毕业了)");
        }
        internal PersonalBooks(List<Message> rows,DateTime now,bool includeOmitted=false,bool managePhotos=false)
        {
            var ids=rows.ToDictionary(m=>m.MessageId);
            var omitted=new HashSet<string>(rows.Where(m=>m.DiaryOmit!=null && m.ConsoleEvent && m.Mine && ScopePolicy.IsCompanion(m)).Select(m=>m.DiaryOmit));
            foreach(var row in rows.Where(m=>m.Mine && m.DiaryTurn!=null && m.DiaryTurn.Action=="omit" && ScopePolicy.IsCompanion(m)))
                omitted.UnionWith(row.DiaryTurn.Sources);
            foreach(var m in PhotoJournal.Pages(rows).Where(m=>Available(m) && m.Journal.State=="saved" && m.Journal.Saved<=now).OrderByDescending(m=>m.Journal.Saved)){
                var p=m.Journal;var src=ids[p.SourceId];
                if(p.Saved==default(DateTime) || (!managePhotos && PhotoJournal.Held(rows,p,now)) || !PhotoJournal.ImageValid(src.PhotoPreviews[p.PhotoIndex],src.ReadPath))continue;
                Album.Add(new AlbumLeaf{Row=m,Source=src});
                if(managePhotos && PhotoJournal.Held(rows,p,now))continue;
                Diary.Add(new DiaryPassage{SourceId=m.MessageId,When=p.Saved,Day=m.DiaryDay??Day(p.Saved),Heading=m.DiaryDay==null?"旧照片手记":"留下的一张照片",
                    Topic=p.Title+" "+p.Caption+(src.PhotoDescriptions!=null && p.PhotoIndex<src.PhotoDescriptions.Length?" "+src.PhotoDescriptions[p.PhotoIndex]:""),Body="我把《"+p.Title+"》放进了相册。给它留下的题注是「"+p.Caption+"」",AlbumId=p.Id});
            }
            foreach(var m in SlowReading.Pages(rows).Where(m=>Available(m) && m.When<=now)){
                var p=m.Reading;var book=SlowReading.Book(p.Book,rows);
                if(p.RevisitedId!=null && (!ids.ContainsKey(p.RevisitedId) || !Available(ids[p.RevisitedId])))continue;
                Diary.Add(new DiaryPassage{SourceId=m.MessageId,When=m.When,Day=m.DiaryDay??Day(m.When),Heading=m.DiaryDay==null?"旧读书短笺":"今天读到的",
                    Topic=book.Label+" "+p.Quote+" "+p.Feeling,Body="读"+book.Label+"，我划下了「"+p.Quote+"」\n"+p.Feeling});
            }
            foreach(var m in rows.Where(m=>m.DiaryDay!=null && m.Mine && !m.ConsoleEvent && Available(m) && m.When<=now)){
                var note=m.DiaryTurn!=null && m.DiaryTurn.Action=="edit"?m.DiaryTurn.Value:Payload(m.Text);if(string.IsNullOrWhiteSpace(note))continue;
                Diary.Add(new DiaryPassage{SourceId=m.MessageId,When=m.When,Day=m.DiaryDay,Heading=m.DiaryTurn!=null?"你后来更正的":"你托我记下的",Topic=note,Body="你说：「"+note+"」"});
            }
            foreach(var source in rows.Where(m=>m.DiaryConversation!=null && m.DiaryConversation==m.MessageId && Available(m) && m.When<=now)){
                // Routine promotion to long-term memory can change the revision without changing this experience.
                Diary.Add(new DiaryPassage{SourceId=source.MessageId,When=source.When,Day=source.DiaryDay,Heading="今天想记住的事",Topic=source.Text,
                    Body="你来告诉我：「"+source.Text+"」我想把你说起这件事的这一刻留在这里。"});
            }
            // A console correction blocks the original utterance. Expose only its corrected text.
            foreach(var m in rows.Where(m=>m.ContextBlocked && m.DiaryFactText!=null && m.DiaryDay!=null && ScopePolicy.IsCompanion(m) && m.When<=now &&
                (m.MemoryTier!="removed" || m.ArchiveRetired))){
                Diary.Add(new DiaryPassage{SourceId=m.MessageId,When=m.When,Day=m.DiaryDay,
                    Heading="你后来更正的",Topic=m.DiaryFactText,Body="你更正为：「"+m.DiaryFactText+"」"});
            }
            if(!includeOmitted)Diary.RemoveAll(p=>omitted.Contains(p.SourceId));
            Diary.Sort((a,b)=>a.When.CompareTo(b.When));
        }
    }

    public sealed partial class CompanionSession
    {
        internal PersonalBooks OpenBooks(){return new PersonalBooks(store.Load(),DateTime.UtcNow);}
        internal void OmitDiaryPassage(string sourceId)
        {
            lock(gate){
                if(disposed)throw new ObjectDisposedException("CompanionSession");
                var rows=store.Load();
                if(rows.Any(m=>m.DiaryOmit==sourceId))return;
                if(!new PersonalBooks(rows,DateTime.UtcNow).Diary.Any(p=>p.SourceId==sourceId))return;
                rows.Add(new Message(true,""){ConsoleEvent=true,DiaryOmit=sourceId});Commit(rows);
            }
        }
        internal PersonalBooks ManageBooks(){return new PersonalBooks(store.Load(),DateTime.UtcNow,false,true);}
        internal long BooksChangedAt {get{return store.BookWriteTime;}}
    }
}
