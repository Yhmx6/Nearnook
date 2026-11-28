using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    // A pending appointment lives on the message that created it.
    internal static class FollowUps
    {
        const string Help = "可以发“1分钟后问我简历改得怎么样了”，也可以发“查看约定”“暂停回访”“恢复回访”或“取消回访”。";
        static readonly Regex Schedule = new Regex(
            @"^(?:请|请你|你)?\s*(?<count>[0-9]{1,6}|[一二两三四五六七八九十]{1,3})\s*(?<unit>分钟|小时|天)(?:之)?后[，,\s]*(?:再)?(?:来)?问(?:问|一下)?我[：:，,\s]*(?<topic>[^\r\n]{1,120})\z");
        internal static bool IsSchedule(string text){return Schedule.IsMatch(text);}
        internal static bool Bind(Message appointment,List<Message> earlier,string topic)
        {
            var history=ScopePolicy.Companion(earlier);
            bool ambiguous;
            appointment.FollowUpSourceId=DiaryRecall.ReminderSource(history,topic,out ambiguous);
            var source=history.FirstOrDefault(m=>m.MessageId==appointment.FollowUpSourceId);
            if(source!=null && source.DiaryFactText!=null && source.SourceIds!=null)
                appointment.FollowUpAmendment=source.SourceIds.LastOrDefault();
            return !ambiguous;
        }
        internal static void Reconcile(List<Message> rows)
        {
            for(int i=0;i<rows.Count;i++){
                var m=rows[i];
                if(m.FollowUpState!="pending" || !ScopePolicy.IsCompanion(m))continue;
                if(string.IsNullOrEmpty(m.FollowUpSourceId) && !Bind(m,rows.GetRange(0,i),m.FollowUpTopic)){
                    m.FollowUpState="needs-clarification";continue;
                }
                var source=string.IsNullOrEmpty(m.FollowUpSourceId)?null:rows.FirstOrDefault(s=>s.MessageId==m.FollowUpSourceId);
                if(source!=null && DiaryRecall.WrongReminderSubject(source,m.FollowUpTopic)){
                    m.FollowUpSourceId="";m.FollowUpAmendment=null;source=null;
                }
                bool valid=source!=null && (source.MemoryTier!="removed" || source.ArchiveRetired) &&
                    (!source.ContextBlocked || (source.DiaryFactText!=null && m.FollowUpAmendment!=null &&
                     source.SourceIds!=null && source.SourceIds.LastOrDefault()==m.FollowUpAmendment));
                if(m.ContextBlocked || (m.FollowUpSourceId.Length>0 && !valid)){
                    m.FollowUpState="cancelled";m.ContextBlocked=true;
                }
            }
        }
        internal static Message Pending(List<Message> history)
        {
            history=ScopePolicy.Companion(history);

            return history.LastOrDefault(m => m.Mine && !m.ContextBlocked && m.FollowUpState == "pending" && m.FollowUpDue.HasValue);
        }
        internal static Message Current(List<Message> history)
        {
            var pending=Pending(history);
            if(pending!=null)return pending;
            var last=history.LastOrDefault(m=>m.Mine && m.FollowUpDue.HasValue && ScopePolicy.IsCompanion(m));
            return last!=null && last.FollowUpState=="needs-clarification"?last:null;
        }
        internal static bool Quiet(List<Message> history)
        {
            history=ScopePolicy.Companion(history);

            var row = history.LastOrDefault(m => m.Mine && m.QuietMode.HasValue);
            return row != null && row.QuietMode.Value;
        }
        static int Number(string text)
        {
            int n;
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out n)) return n;
            const string digits = "零一二三四五六七八九";
            text = text.Replace('两', '二');
            if (text.Length == 1 && text != "十") return digits.IndexOf(text[0]);
            if (!Regex.IsMatch(text, "^[一二三四五六七八九]?十[一二三四五六七八九]?$")) return 0;
            var parts = text.Split('十');
            return 10 * (parts[0].Length == 0 ? 1 : digits.IndexOf(parts[0][0])) +
                (parts[1].Length == 0 ? 0 : digits.IndexOf(parts[1][0]));
        }
        internal static string Describe(Message pending)
        {
            return pending.FollowUpDue.Value.ToLocalTime().ToString("M月d日 HH:mm") + " · " + pending.FollowUpTopic;
        }
        internal static string Respond(Message user,List<Message> next)
        {
            var current=Current(next);
            return Respond(user,next,current==null?null:current.MessageId);
        }
        internal static string Respond(Message user, List<Message> next,string displayedAppointmentId)
        {
            if(!ScopePolicy.IsCompanion(user))return null;

            string text = user.Text.TrimEnd('。', '！', '!', '？', '?').TrimEnd();
            if (text == "暂停回访" || text == "别打扰我" || text == "先安静一会儿" || text == "安静模式" || text == "恢复回访")
            {
                user.QuietMode = text != "恢复回访";
                return user.QuietMode.Value ? "好，我先安静待着。发“恢复回访”后我再来问。" : "好，回访已恢复。";
            }
            if (text == "查看约定" || text == "取消回访")
            {
                var pending=Current(next);
                if(pending==null)return "目前没有待回访的约定。";
                if(text=="取消回访" && displayedAppointmentId!=pending.MessageId){
                    user.ContextSources=new[]{pending.MessageId+"@input"};
                    return "回访约定已经更新，当前是 "+Describe(pending)+"。如果要取消这条，请在控制台确认。";
                }
                if(text=="查看约定" && pending.FollowUpState=="needs-clarification")
                    return "有一条旧约定没法确定指的是哪件事，已经暂停。你可以重新告诉我提醒时间和具体话题。";
                if (text == "查看约定") {user.ContextSources=new[]{pending.MessageId+"@input"};return (Quiet(next) ? "回访已暂停。原约定是 " : "我们的约定是 ") + Describe(pending);}
                next[next.LastIndexOf(pending)] = pending.WithFollowUpState("cancelled");
                return "好，这次约定取消了。";
            }
            var match = Schedule.Match(text);
            if (!match.Success) return text == "回访帮助" || (text.Contains("后问我") || text.Contains("后问问我")) ? Help : null;
            long amount = Number(match.Groups["count"].Value);
            string unit = match.Groups["unit"].Value;
            long minutes = amount * (unit == "天" ? 1440 : unit == "小时" ? 60 : 1);
            string topic = match.Groups["topic"].Value.Trim().TrimStart('：', ':').Trim();
            if (minutes < 1 || minutes > 7 * 1440 || topic.Length == 0)
                return "请约在 1 分钟至 7 天内，并告诉我到时想聊什么。";
            if(!Bind(user,next,topic)){user.FollowUpSourceId=null;return "这件事能对上不止一段经历。请带上名字或地点，再告诉我多久后提醒你。";}
            var old = Pending(next);
            if (old != null) next[next.LastIndexOf(old)] = old.WithFollowUpState("replaced");
            user.FollowUpDue = user.When.ToUniversalTime().AddMinutes(minutes);
            user.FollowUpTopic = topic;
            user.FollowUpState = "pending";
            return (old == null ? "记下了，" : "我把之前的约定换成了这件事，") + Describe(user) +
                (Quiet(next) ? "。现在是安静模式，恢复后再问。" : "。到时我会在这个窗口问你。");
        }
        internal static void Settle(List<Message> next, Message pending, DateTime now)
        {
            bool expired = now - pending.FollowUpDue.Value.ToUniversalTime() >= TimeSpan.FromDays(1);
            next[next.LastIndexOf(pending)] = pending.WithFollowUpState(expired ? "expired" : "delivered");
            if (!expired)
                next.Add(new Message(false, "你之前让我来问问：" + pending.FollowUpTopic + "？") { When = now, Proactive = true,ContextSources=new[]{pending.MessageId+"@input"} });
        }
    }
}
