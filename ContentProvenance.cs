using System;
using System.Collections.Generic;
using System.Linq;

namespace WhaleChat
{
    internal static class ContentProvenance
    {
        // Links that carry the content of a journal or reading page are hard dependencies.
        // Bookmarks and multi-source taste/reflection evidence retain their own policies.
        internal static void Reconcile(List<Message> rows)
        {
            if(!rows.Any(m=>m.ContextBlocked || m.JournalLink!=null || m.ReadingLink!=null || m.ReadingComment!=null || m.Discovery!=null || m.Reading!=null && m.Reading.RevisitedId!=null))return;
            var ids=rows.ToDictionary(m=>m.MessageId);
            var journals=rows.Where(m=>m.Journal!=null && !string.IsNullOrEmpty(m.Journal.Id)).ToLookup(m=>m.Journal.Id);
            var children=new Dictionary<string,List<Message>>();
            var blocked=new Queue<string>();
            var visited=new HashSet<string>();
            foreach(var m in rows){
                string reading=m.Reading==null?null:m.Reading.RevisitedId;
                foreach(var parent in new[]{reading,m.ReadingLink,m.ReadingComment,m.Discovery==null?null:m.Discovery.Anchor}){
                    if(string.IsNullOrEmpty(parent))continue;
                    Message source;
                    if(!ids.TryGetValue(parent,out source) || source.Reading==null ||
                        !ScopePolicy.IsCompanion(source) || source.MemoryTier=="removed")m.ContextBlocked=true;
                    AddDependent(children,parent,m);
                }
                if(m.JournalLink!=null){
                    var pages=journals[m.JournalLink].ToList();
                    if(pages.Count!=1 || pages[0].Journal.State!="saved" || !PhotoJournal.Valid(rows,pages[0].Journal))m.ContextBlocked=true;
                    else AddDependent(children,pages[0].MessageId,m);
                }
                foreach(var reference in m.ContextSources??new string[0]){
                    if(!string.IsNullOrEmpty(reference))AddDependent(children,reference.Split('@')[0],m);
                }
                if(m.ContextBlocked)
                    blocked.Enqueue(m.MessageId);
            }
            while(blocked.Count>0){
                string parent=blocked.Dequeue();
                List<Message> derived;
                if(!visited.Add(parent) || !children.TryGetValue(parent,out derived))continue;
                foreach(var child in derived){
                    child.ContextBlocked=true;
                    blocked.Enqueue(child.MessageId);
                }
            }
        }
        static void AddDependent(Dictionary<string,List<Message>> children,string parent,Message child)
        {
            List<Message> dependents;
            if(!children.TryGetValue(parent,out dependents))children[parent]=dependents=new List<Message>();
            dependents.Add(child);
        }
    }
}
