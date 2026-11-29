using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace WhaleChat
{
    // Materialized summaries are derived records with stable memory identity.
    // Original user messages stay immutable; every summary retains its source IDs.
    internal static class EverydayArchive
    {
        static DateTime Day(Message m){return m.When.ToLocalTime().Date;}
        static string Input(Message m){return m.MessageId+"@input";}
        static List<Message> Log(List<Message> rows,DateTime now)
        {
            var real=ScopePolicy.Companion(rows);
            return real.Skip(MemoryCycle.ContextBoundary(real,true)+1).Where(m=>m.When<=now && m.EverydayArchiveRoot==null).ToList();
        }
        static bool Allowed(Message m,List<Message> rows)
        {
            return m.Mine && !m.ConsoleEvent && m.MemoryTier!="removed" && !m.ContextBlocked && IdentityLedger.Usable(m,rows);
        }
        internal static List<Message> ConversationView(List<Message> rows,DateTime now)
        {
            var recent=MemoryCycle.SelectRecent(rows,now,"",int.MaxValue,true,true);
            var roots=new HashSet<string>(rows.Where(m=>m.EverydayArchiveRoot!=null && MemoryCycle.Recallable(m,now,rows) && IdentityLedger.MemoryUsable(m,rows)).Select(m=>m.EverydayArchiveRoot));
            // An old opening also remains available while a confirmed update is recent.
            foreach(var row in recent.Where(m=>m.Everyday!=null && m.Everyday.Sources!=null &&
                new[]{"update","finish","correct","reassign"}.Contains(m.Everyday.Action)))roots.UnionWith(row.Everyday.Sources);
            var forgotten=new HashSet<string>(rows.Where(m=>m.EverydayArchiveRoot!=null && m.MemoryTier=="removed" && !m.ArchiveRetired).Select(m=>m.EverydayArchiveRoot));
            roots.ExceptWith(forgotten);
            if(roots.Count==0)return recent;
            var ids=new HashSet<string>(recent.Select(m=>m.MessageId));
            var log=Log(rows,now);
            foreach(var row in log.Where(m=>Allowed(m,rows))){
                if(roots.Contains(Input(row)) || row.Everyday!=null && row.Everyday.Sources!=null && row.Everyday.Sources.Any(roots.Contains)){
                    ids.Add(row.MessageId);
                    if(row.Everyday!=null && row.Everyday.QuestionId!=null)ids.Add(row.Everyday.QuestionId);
                    if(row.Everyday!=null && row.Everyday.ReplacesId!=null)ids.Add(row.Everyday.ReplacesId);
                }
            }
            // Include original owners needed to reconstruct reassigned progress.
            foreach(var row in log.Where(m=>ids.Contains(m.MessageId) && m.Everyday!=null))
                foreach(string id in row.Everyday.Sources??new string[0])if(!forgotten.Contains(id))ids.Add(id.Split('@')[0]);
            return log.Where(m=>ids.Contains(m.MessageId) && !forgotten.Contains(Input(m)) && Allowed(m,rows)).ToList();
        }
        internal static void WithdrawSource(List<Message> rows,Message archive)
        {
            if(archive.EverydayArchiveRoot==null)return;
            int index=rows.FindIndex(m=>Input(m)==archive.EverydayArchiveRoot);
            if(index<0)return;
            var root=rows[index].Copy();root.ContextBlocked=true;rows[index]=root;
        }
        static string Hash(string value)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-","").ToLowerInvariant();
        }
        static string Title(string text){return text.Length<=44?text:text.Substring(0,44);}
        internal static bool Synchronize(List<Message> rows,DateTime now)
        {
            var log=Log(rows,now);
            var valid=log.Where(m=>Allowed(m,rows)).ToList();
            var roots=valid.Where(m=>(m.Everyday==null || m.Everyday.Action=="open-held") && EverydayContinuity.UsableOpening(m)).ToDictionary(Input);
            var timeline=new EverydayHistory(valid,roots,log);
            bool changed=false;DateTime cutoff=now.ToLocalTime().Date.AddDays(-6);
            var hidden=MemoryCycle.SupersededEverydayRows(rows,now);
            foreach(var pair in roots){
                string root=pair.Key;var start=pair.Value;
                var archives=rows.Where(m=>m.EverydayArchiveRoot==root).ToList();
                // A user deletion is a tombstone. Automatic replacements alone may regenerate.
                if(archives.Any(m=>m.MemoryTier=="removed" && !m.ArchiveRetired))continue;
                var fact=timeline.Detail(root);string detail=timeline.Description(root);
                if(fact==null || string.IsNullOrWhiteSpace(detail))continue;
                if(archives.Count==0 && (Day(start)>=cutoff || timeline.Days(root).Any(d=>d>=cutoff)))continue;
                var supports=timeline.Supports(root).ToArray();
                if(hidden.Contains(start.MessageId) || hidden.Contains(fact.MessageId) && supports.Length==0)continue;
                var dependencies=new[]{Input(start),Input(fact)}.Concat(supports).Distinct().ToArray();
                if(dependencies.Any(r=>!IdentityLedger.ReferenceUsable(r,rows)))continue;
                string note="事项起始："+start.Text+"\n最新确认："+detail;
                string date=Day(fact).ToString("yyyy-MM-dd");
                string identity="daily_"+Hash(root+"|"+date+"|"+note+"|"+string.Join("|",dependencies));
                if(archives.Any(m=>m.MessageId==identity))continue;
                var active=archives.Where(m=>m.MemoryTier!="removed" && !m.ContextBlocked).ToList();
                foreach(var archive in active){
                    var retired=archive.Copy();retired.ArchiveRetired=true;retired.MemoryTier="removed";retired.ContextBlocked=true;
                    rows[rows.IndexOf(archive)]=retired;
                }
                var entry=new Message(true,"日常事项归档") {MessageId=identity,MemoryId="memory_daily_"+start.MessageId,
                    Revision=archives.Select(m=>m.Revision).DefaultIfEmpty(0).Max()+1,When=fact.When,
                    Scope="companion",ConsoleEvent=true,EverydayArchiveRoot=root,MemoryTier="long",
                    MemoryName=Title(start.Text),MemoryNote=note,MemoryDate=date,MemoryLastUsed=now,
                    ContextSources=dependencies,SourceIds=dependencies.Select(r=>r.Split('@')[0]).ToArray()};
                rows.Add(entry);changed=true;
            }
            return changed;
        }
    }
}
