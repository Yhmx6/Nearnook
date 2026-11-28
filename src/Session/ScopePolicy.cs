using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text.RegularExpressions;
namespace WhaleChat {
 public static class ScopePolicy {
  public static bool IsCompanion(Message m) {
   string scope=MessageScope.Effective(m);
   return m.RoleplayEvent==null && (scope=="companion" || scope=="out_of_character" || scope=="legacy-unscoped") && (m.ScopeSpans??new ScopeSpan[0]).All(s=>s!=null && (s.Scope=="companion" || s.Scope=="out_of_character"));
  }
  public static List<Message> Companion(IEnumerable<Message> rows){return rows.Where(IsCompanion).ToList();}
  public static List<Message> Merge(List<Message> all,List<Message> real) {
   var updated=real.ToDictionary(m=>m.MessageId);var ids=new HashSet<string>(all.Select(m=>m.MessageId));
   return all.Select(m=>updated.ContainsKey(m.MessageId)?updated[m.MessageId]:m).Concat(real.Where(m=>!ids.Contains(m.MessageId))).ToList();
  }
  public static Message Classify(string text,RoleplayState role,bool outside) {
   var m=new Message(true,text);string sid=role==null?null:role.SessionId;
   var markers=Regex.Matches(text,@"【(?<scope>戏外|剧情)】|(?:^|(?<=[。！？，,；;\n]))\s*(?<scope>戏外|剧情|戏内|回到剧情)(?:说一下)?[：:,，]").Cast<Match>().ToArray();
   bool hasStory=markers.Any(x=>x.Groups["scope"].Value!="戏外");
   bool storyBeforeFeedback=role!=null && role.Status=="active" && markers.Length>0 && markers[0].Index>0;
   if(hasStory || storyBeforeFeedback) {
    m.Scope="unknown";m.RoleplaySessionId=sid;var spans=new List<ScopeSpan>();
    if(markers[0].Index>0)spans.Add(new ScopeSpan{Start=0,Length=markers[0].Index,Scope=storyBeforeFeedback?"roleplay":"unknown",RoleplaySessionId=storyBeforeFeedback?sid:null});
    for(int i=0;i<markers.Length;i++){
     bool story=markers[i].Groups["scope"].Value!="戏外";
     int end=i+1<markers.Length?markers[i+1].Index:text.Length;
     spans.Add(new ScopeSpan{Start=markers[i].Index,Length=end-markers[i].Index,
       Scope=story?(sid==null?"unknown":"roleplay"):"out_of_character",RoleplaySessionId=story?sid:null});
    }
    m.ScopeSpans=spans.ToArray();return m;
   }
   string[] prefixes={"【戏外】","戏外：","戏外:","戏外说一下，","戏外说一下："};
   var prefix=prefixes.FirstOrDefault(p=>text.StartsWith(p,StringComparison.Ordinal));
   if(outside || prefix!=null){m.Scope="out_of_character";if(prefix!=null){m.ScopeOriginalText=text;m.Text=text.Substring(prefix.Length).Trim();}return m;}
   if(role!=null && role.Status=="active"){m.Scope="roleplay";m.RoleplaySessionId=sid;}return m;
  }
  internal static void Validate(Message m) {
   if(m.Proposal!=null && (m.Mine || !MessageScope.EligibleForNewGrowth(m) && !m.ContextBlocked || !IsCompanion(m)))
    throw new InvalidDataException("成长候选只能随有效伴侣回复保存。");
   if(m.Practice!=null && (!IsCompanion(m) || !m.ConsoleEvent || m.Goal==null || m.ActivityId==null))
    throw new InvalidDataException("自我练习需要伴侣本体的私人目标与活动记录。");
   if(IsCompanion(m))return;
   if(m.PreferenceKey!=null || m.PreferenceValue!=null || m.MemoryTier!=null || m.MemoryName!=null || m.MemoryNote!=null || m.Scene!=null || m.Branch!=null || m.PhotoTurn!=null || m.PhotoReason!=null || m.WishTopic!=null || m.WishQuote!=null || m.WishState!=null || m.FollowUpDue.HasValue || m.FollowUpTopic!=null || m.QuietMode.HasValue || m.OwnChoice!=null || m.Reflection!=null || m.Goal!=null || m.Experience!=null || m.Journal!=null || m.Reading!=null || m.ReadingLink!=null || m.FollowUpAmendment!=null || m.FollowUpSourceId!=null || m.ArchiveRetired || m.DiaryFactText!=null || m.DiaryDay!=null || m.DiaryConversation!=null || m.DiaryOmit!=null || m.DiaryTurn!=null || m.Everyday!=null || m.DiaryEcho || m.ReadingMute!=null || m.ReadingFrequency!=null || m.ReadingComment!=null || m.JournalLink!=null || m.ActivityId!=null || m.DecisionId!=null || m.PhotoHoldSource!=null || m.PhotoChange!=null || m.PhotoDescriptions!=null || m.PhotoCues!=null || m.PhotoAllowed.HasValue || m.JournalPaused.HasValue || m.ResetsModelContext.HasValue || m.Proactive)
    throw new InvalidDataException("剧情或归属不明的消息不能携带伴侣记忆、关系、目标或提醒。");
  }
  internal static void ValidateReferences(List<Message> rows) {
   var map=rows.ToDictionary(m=>m.MessageId);
   foreach(var m in rows.Where(IsCompanion)){
    var refs=(m.ContextSources??new string[0]).Concat(m.SourceIds??new string[0]);
    if(m.OwnChoice!=null)refs=refs.Concat(new[]{m.OwnChoice.SourceId});
    if(!string.IsNullOrEmpty(m.FollowUpSourceId))refs=refs.Concat(new[]{m.FollowUpSourceId});
    if(m.ReadingLink!=null)refs=refs.Concat(new[]{m.ReadingLink});
    if(m.ReadingComment!=null)refs=refs.Concat(new[]{m.ReadingComment});
    if(m.ActivitySourceId!=null)refs=refs.Concat(new[]{m.ActivitySourceId});
    foreach(var reference in refs){Message source;string id=reference.Split('@')[0];if(map.TryGetValue(id,out source)&&!IsCompanion(source))throw new InvalidDataException("伴侣事件不能以剧情或未归属消息作为直接学习来源。");}
   }
  }
 }
}
