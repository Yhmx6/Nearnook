using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    public static class MemoryCycle
    {
        static readonly CultureInfo Zh = CultureInfo.GetCultureInfo("zh-CN");
        static readonly Regex Pin = new Regex(@"^(?:请)?(?:永久记住|永远记住|一定要记住|更正记忆)[：:]\s*(?<key>[^=\r\n]{1,30})=(?<value>[^\r\n]{1,160})$");
        static readonly Regex Important = new Regex(@"^(?:这件事对我(?:非常|特别)重要[，,。]?)?(?:请)?(?:永远记住|永久记住|一定要记住)[，,：:]\s*(?<key>我(?:们)?的[\p{L}]{1,14}?)(?:是|叫)(?<value>[^，,。？！?!\r\n=]{1,80})[。！!]?$");
        static readonly Regex Birthday = new Regex(@"^(?:请记住[，,：:]?)?我的(?:阳历|公历)?生日是\s*(\d{1,2})月(\d{1,2})[日号][。！!]?$");
        static readonly Regex Milestone = new Regex(@"^(?<day>今天|昨天|前天)?我(?<after>今天|昨天|前天)?(?:终于|正式)?(?<event>毕业了|领证了|结婚了|成为爸爸了|成为妈妈了)[，,。](?:这对我(?:特别|非常)重要|这是我人生的大事)[。！!]?$");
    const string EventDay = "今天|昨天|前天|上(?:周|星期)[一二三四五六日天]";
    const string TimeOfDay = "(?:早上|上午|中午|下午|晚上)?";
    static readonly Regex Event = new Regex(
      @"^(?:(?<day>" + EventDay + ")" + TimeOfDay + "我|我(?:(?<after>" + EventDay + ")" + TimeOfDay + @")?)(?:终于|顺利|正式)?(?<verb>通过了|考过了|完成了|拿到了|考上了|搬到了)(?<item>[\p{L}\p{Nd}· ]{2,30})[。！!]?\z");
        static readonly Regex Calendar = new Regex(@"^(今天|明天|昨天|后天|前天)(?:是)?(?:几月几[日号]|几号|星期几|周几|几月几号星期几)$");
        const int Budget = 12000;
        static DateTime Day(DateTime utc) { return utc.ToLocalTime().Date; }
        static string Date(DateTime day) { return day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture); }
        static bool InWeek(Message m, DateTime now) { return m.When.ToUniversalTime() <= now.ToUniversalTime() && Day(m.When) >= Day(now).AddDays(-6); }
        static string Arg(string s,string cmd)
        {
            if (s.StartsWith(cmd+"：") || s.StartsWith(cmd+":")) return s.Substring(cmd.Length+1).Trim();
            return null;
        }
        public static bool Control(string s)
        {
            return Important.IsMatch(s) || Pin.IsMatch(s) || Birthday.IsMatch(s) || new[]{"永久记住","永远记住","一定要记住","更正记忆","忘记记忆","回看","回忆往事"}.Any(k=>Arg(s,k)!=null);
        }
        static int MatchScore(string q,string value)
        {
            if (string.IsNullOrEmpty(q) || string.IsNullOrEmpty(value)) return 0;
            if (value==q || (value.Length >= 2 && q.Contains(value))) return 100;
            if (q.Length >= 2 && value.Contains(q)) return 80;
            int score=0;
            for (int i=1;i<q.Length;i++)
                if (char.IsLetterOrDigit(q[i-1]) && char.IsLetterOrDigit(q[i]) && value.Contains(q.Substring(i-1,2))) score++;
            return score;
        }
        public static List<Message> Recent(List<Message> history,DateTime now,string query)
        {
            return SelectRecent(history,now,query,Budget);
        }
        static bool RecentLine(Message row,DateTime now)
        {
            return InWeek(row,now) && !row.ConsoleEvent && !row.DiaryEcho && row.DiaryTurn==null &&
                row.Growth==null && row.GrowthCommand==null;
        }
        // Supersession is a view over the ledger. A correction still needs the original
        // assertion to rebuild the timeline, but conversational recall must omit its old attribution.
        internal static HashSet<string> SupersededEverydayRows(List<Message> history,DateTime now)
        {
            var hidden=new HashSet<string>();
            if(!history.Any(m=>m.Everyday!=null && (m.Everyday.Action=="reassign" || m.Everyday.Action=="correct")))return hidden;
            var positions=new Dictionary<string,int>();
            var through=new Dictionary<string,int>();
            var lastMove=new Dictionary<string,string>();
            for(int i=0;i<history.Count;i++){
                var row=history[i];
                if(string.IsNullOrEmpty(row.MessageId))continue;
                positions[row.MessageId]=i;
                var move=row.Everyday;
                if(move==null || move.Action!="reassign" || move.ReplacesId==null || !row.Mine || row.ConsoleEvent ||
                    row.Scope!="companion" || !ScopePolicy.IsCompanion(row) || row.When>now)continue;
                int pos;
                if(!positions.TryGetValue(move.ReplacesId,out pos) || pos>=i)continue;
                var progress=history[pos];
                if(progress.Everyday==null || !progress.Mine || progress.Scope!="companion" || !ScopePolicy.IsCompanion(progress))continue;
                through[progress.MessageId]=i;
                if(progress.Everyday.QuestionId!=null)through[progress.Everyday.QuestionId]=i;
                string prior;
                if(lastMove.TryGetValue(progress.MessageId,out prior))through[prior]=i;
                lastMove[progress.MessageId]=row.MessageId;
                // Withdrawing either endpoint does not make the old attribution true again.
                // Also withhold the correction's own words if its evidence can no longer be used.
                if(row.ContextBlocked || row.MemoryTier=="removed" || !IdentityLedger.Usable(progress,history) ||
                    progress.MemoryTier=="removed" || move.Sources==null || move.Sources.Length!=1 ||
                    !positions.TryGetValue(move.Sources[0].Split('@')[0],out pos) ||
                    history[pos].MemoryTier=="removed" || !IdentityLedger.Usable(history[pos],history))
                    through[row.MessageId]=int.MaxValue;
            }
            foreach(var pair in EverydayHistory.CorrectedSteps(history.Where(m=>m.When<=now).ToList())){
                var correction=pair.Key;
                var old=pair.Value;
                through[old.MessageId]=int.MaxValue;
                if(old.Everyday.QuestionId!=null)through[old.Everyday.QuestionId]=int.MaxValue;
                int rootIndex;
                string owner=correction.Everyday.Sources[0].Split('@')[0];
                if(correction.ContextBlocked || correction.MemoryTier=="removed" || old.MemoryTier=="removed" ||
                    !IdentityLedger.Usable(old,history) || !positions.TryGetValue(owner,out rootIndex) ||
                    history[rootIndex].MemoryTier=="removed" || !IdentityLedger.Usable(history[rootIndex],history))
                    through[correction.MessageId]=int.MaxValue;
            }
            if(through.Count==0)return hidden;
            for(int i=0;i<history.Count;i++){
                var row=history[i];int stop;
                if(string.IsNullOrEmpty(row.MessageId))continue;
                through.TryGetValue(row.MessageId,out stop);
                foreach(string reference in row.ContextSources??new string[0]){
                    int parent;
                    if(reference!=null && through.TryGetValue(reference.Split('@')[0],out parent))stop=Math.Max(stop,parent);
                }
                // Older replies may lack source IDs. Use real adjacency before filtering,
                // preserving independent user messages even if their accompanying reply drops.
                if(!row.Mine && !row.ConsoleEvent && !row.Proactive && i>0 && history[i-1].Mine){
                    int parent;
                    if(through.TryGetValue(history[i-1].MessageId,out parent))stop=Math.Max(stop,parent);
                }
                if(i>=stop)continue;
                hidden.Add(row.MessageId);through[row.MessageId]=stop;
                if(row.MemoryId!=null)through[row.MemoryId]=stop;
                if(row.PreferenceId!=null)through[row.PreferenceId]=stop;
            }
            return hidden;
        }
        internal static List<Message> SelectRecent(List<Message> history,DateTime now,string query,int budget,bool scopedView=false,bool forEverydayHistory=false)
        {
            history=ScopePolicy.Companion(history);
            var hidden=forEverydayHistory?null:SupersededEverydayRows(history,now);
            bool scoped=scopedView || history.Any(m=>m.ScopedReset || m.ContextBlocked);
            int boundary=ContextBoundary(history,scoped);
            var turns=new List<List<Message>>();
            long total=0;
            // Pair by original adjacency before removing unusable rows. A valid user line
            // can survive the withdrawal of its answer; an orphan answer cannot change partners.
            for(int i=boundary+1;i<history.Count;i++){
                var row=history[i];
                if(!RecentLine(row,now) || hidden!=null && hidden.Contains(row.MessageId) || (scoped && !IdentityLedger.Usable(row,history)))continue;
                var pair=new List<Message>();
                if(row.Mine){
                    if(PreferenceMemory.IsEdit(row.Text) || PreferenceMemory.IsLookup(row.Text) || Control(row.Text))continue;
                    pair.Add(row);
                    if(i+1<history.Count){
                        var answer=history[i+1];
                        if(!answer.Mine && !answer.Proactive && RecentLine(answer,now) && (hidden==null || !hidden.Contains(answer.MessageId)) &&
                            (!scoped || IdentityLedger.Usable(answer,history))){pair.Add(answer);i++;}
                    }
                    if(pair.Count==1 && !scoped && !(i+1<history.Count && !history[i+1].Mine &&
                        hidden!=null && hidden.Contains(history[i+1].MessageId)))continue;
                }else if(row.Proactive)pair.Add(row);
                else continue;
                turns.Add(pair);
                total+=pair.Sum(m=>Dated(m,now).Length);
            }
            if(total<=budget)return turns.SelectMany(t=>t).ToList();
            turns.Reverse();
            var chosen=new HashSet<int>();
            int left=Math.Max(0,budget);
            int tail=0;
            while(tail<turns.Count)
            {
                int size=turns[tail].Sum(m=>Dated(m,now).Length);
                if (size>left || (tail>0 && left-size<3500)) break;
                chosen.Add(tail++); left-=size;
            }
            string q=query.Length>160?query.Substring(0,160):query;
            var older=Enumerable.Range(tail,turns.Count-tail).OrderByDescending(i=>MatchScore(q,turns[i][0].Text));
            foreach(int i in older)
            {
                int size=turns[i].Sum(m=>Dated(m,now).Length);
                if (size>left) continue;
                chosen.Add(i); left-=size;
            }
            return chosen.OrderByDescending(i=>i).SelectMany(i=>turns[i]).ToList();
        }
        internal static int ContextBoundary(List<Message> history,bool scoped)
        {
            return history.FindLastIndex(m=>!m.ScopedReset && (m.ResetsModelContext==true ||
                (!scoped && m.Mine && PreferenceMemory.IsEdit(m.Text) && m.ResetsModelContext!=false)));
        }
        static string Tier(string tier) { return tier=="permanent"?"永久":tier=="long"?"长期":"近期"; }
        public static string Label(Message m)
        {
            return Tier(m.MemoryTier)+" · "+m.MemoryName+"　"+m.MemoryNote+"（"+(m.MemoryTier=="permanent" && !Milestone.IsMatch(m.Text)?"记录日 ":"事件日 ")+m.MemoryDate+"）";
        }
        internal static IEnumerable<Message> Facts(List<Message> h)
        {
            h=ScopePolicy.Companion(h);

            return h.Where(m=>m.Mine && (m.MemoryTier=="long" || m.MemoryTier=="permanent"));
        }
        internal static bool Recallable(Message row,DateTime now,List<Message> history=null)
        {
            if(!ScopePolicy.IsCompanion(row) || !row.Mine || row.When>now || (row.ContextBlocked && (history==null || !IdentityLedger.MemoryUsable(row,history))) ||
                string.IsNullOrWhiteSpace(row.MemoryName) || string.IsNullOrWhiteSpace(row.MemoryNote))return false;
            return row.MemoryTier=="permanent" || row.MemoryTier=="long" && (Day(now)-Day(row.MemoryLastUsed??row.When)).Days<180;
        }
        internal static IEnumerable<Message> CurrentHits(IEnumerable<Message> selected,List<Message> history,DateTime now)
        {
            var current=history.Where(m=>Recallable(m,now,history) && IdentityLedger.MemoryUsable(m,history)).ToLookup(m=>m.MessageId);
            foreach(var hit in selected){
                var live=current[hit.MessageId].FirstOrDefault(m=>m.MemoryId==hit.MemoryId && m.Revision==hit.Revision &&
                    m.MemoryName==hit.MemoryName && m.MemoryNote==hit.MemoryNote && m.MemoryDate==hit.MemoryDate);
                if(live!=null)yield return live;
            }
        }
        internal static IEnumerable<Message> Recall(List<Message> h,string q)
        {
            return RecallAt(h,q,DateTime.UtcNow);
        }
        static IEnumerable<Message> RecallAt(List<Message> h,string q,DateTime now)
        {
            if(q.Length>180) q=q.Substring(0,180);
            var hidden=SupersededEverydayRows(h,now);
            return h.Where(m=>Recallable(m,now,h) && !hidden.Contains(m.MessageId) && IdentityLedger.MemoryUsable(m,h)).Select(m=>new {m,score=MatchScore(q,m.MemoryName)+MatchScore(q,m.MemoryNote)})
                .Where(x=>x.score>0).OrderByDescending(x=>x.score).ThenByDescending(x=>x.m.When).Take(3).Select(x=>x.m);
        }
        internal static string[] Remember(List<Message> h,string query,DateTime now,List<Message> selected=null)
        {
            return RecallForReply(null,h,query,now,selected);
        }
        internal static string[] RecallForReply(Message user,List<Message> h,string query,DateTime now,List<Message> selected)
        {
            var superseded=SupersededEverydayRows(h,now);
            var visible=superseded.Count==0?h:h.Where(m=>!superseded.Contains(m.MessageId)).ToList();
            var hits=selected==null?RecallAt(visible,query,now).ToList():CurrentHits(selected,visible,now).Distinct().Take(3).ToList();
            if(user!=null)user.LocalRecallSources=hits.Select(IdentityLedger.MemoryReference).ToArray();
            foreach(var hit in hits.Where(m=>m.MemoryTier=="long"))
            {
                var refreshed=hit.Copy(); refreshed.MemoryLastUsed=now; h[h.IndexOf(hit)]=refreshed;
            }
            return hits.Select(Label).ToArray();
        }
        static void Tag(Message m,string name,string note,string tier,DateTime date)
        {
            m.MemoryName=name; m.MemoryNote=note; m.MemoryTier=tier; m.MemoryDate=Date(date);
        }
    static DateTime EventDate(DateTime sourceDay,string expression)
    {
      if (expression.StartsWith("上",StringComparison.Ordinal))
      {
        int sourceWeekday=((int)sourceDay.DayOfWeek+6)%7;
        int targetWeekday="一二三四五六日".IndexOf(expression[expression.Length-1]);
        if (targetWeekday<0) targetWeekday=6; // 星期天
        return sourceDay.AddDays(-sourceWeekday-7+targetWeekday);
      }
      return sourceDay.AddDays(expression=="昨天"?-1:expression=="前天"?-2:0);
    }
    static bool Capture(Message m)
        {
            if(!ScopePolicy.IsCompanion(m))return false;

            var milestone=Milestone.Match(m.Text);
            if(milestone.Success)
            {
                string day=milestone.Groups["day"].Value+milestone.Groups["after"].Value;
                var occurred=Day(m.When).AddDays(day=="昨天"?-1:day=="前天"?-2:0);
                string name=milestone.Groups["event"].Value.TrimEnd('了');
                Tag(m,name,"用户把这件事视为人生大事","permanent",occurred);
                return true;
            }
            var ev=Event.Match(m.Text);
            if (ev.Success)
            {
                string item=ev.Groups["item"].Value.Trim();
                if (Regex.IsMatch(item,"希望|也许|可能|如果|好像|才怪|就好|的话|但是|想象|就能|[吗么吧]$")) return false;
                string day=ev.Groups["day"].Value+ev.Groups["after"].Value;
        string verb=ev.Groups["verb"].Value;
        if (verb=="考过了")
        {
          // “考过了两次” reports attempts and does not confirm a pass.
          if (!Regex.IsMatch(item,@"(?:考试|测验|考核)$|^科目[一二三四]$") ||
              Regex.IsMatch(item,@"[几数一二两三四五六七八九十百\d]+次")) return false;
          verb="通过了";
        }
        Tag(m,item,verb+item,"recent",EventDate(Day(m.When),day));
                return true;
            }
            if (m.Scene=="interview-closed" && !m.Text.Contains("取消")) { Tag(m,"面试","用户提到面试已经结束","recent",Day(m.When)); return true; }
            if (m.Scene=="repair") { Tag(m,"和好","双方谈到化解误会","recent",Day(m.When)); return true; }
            return false;
        }
        // Preserve the occurrence date and the stable identity when a diary correction
        // supersedes an event that was already registered in the ordinary archive.
        static string DayExpression(string text)
        {
            var match=Event.Match(text);
            if(!match.Success)match=Milestone.Match(text);
            return match.Success?match.Groups["day"].Value+match.Groups["after"].Value:"";
        }
        internal static void TransferDiaryFact(Message source,Message correction)
        {
            if(source.MemoryId==null || source.MemoryTier==null || source.MemoryTier=="removed")return;
            string original=source.DiaryFactText ?? (source.DiaryTurn==null?source.Text:source.DiaryTurn.Value);
            string expression=DayExpression(correction.DiaryTurn.Value);
            bool dateChanged=expression!="" && expression!=DayExpression(original??"");
            var revised=new Message(true,correction.DiaryTurn.Value){When=dateChanged?correction.When:source.When};
            bool structured=Capture(revised);
            correction.MemoryId=source.MemoryId;
            correction.Revision=source.Revision+1;
            correction.MemoryName=structured?revised.MemoryName:"更正的经历";
            correction.MemoryNote=structured?revised.MemoryNote:correction.DiaryTurn.Value;
            correction.MemoryDate=dateChanged && structured?revised.MemoryDate:source.MemoryDate;correction.MemoryTier=source.MemoryTier;
            correction.MemoryLastUsed=correction.When;
        }
        internal static void Record(Message user) {
            if(!ScopePolicy.IsCompanion(user))return ;
 if (user.MemoryTier==null) Capture(user); }
        public static bool Advance(List<Message> h,DateTime now)
        {
            bool changed=EverydayArchive.Synchronize(h,now);
            // Backfill only after the latest context reset so earlier forgotten facts cannot reappear.
            int boundary=h.FindLastIndex(m=>m.Mine && m.ResetsModelContext==true && !m.ScopedReset);
            var keys=new HashSet<string>();
            for(int i=0;i<h.Count;i++)
            {
                var m=h[i];
                if((m.DiaryTurn!=null && m.MemoryTier==null) || !ScopePolicy.IsCompanion(m) || !m.Mine || m.When.ToUniversalTime()>now.ToUniversalTime() || m.ContextBlocked) continue;
                if(m.MemoryTier==null && !m.ContextBlocked && i>boundary && Day(m.When)<Day(now).AddDays(-6))
                {
                    var copy=m.Copy();
                    if(Capture(copy)) { h[i]=m=copy; changed=true; }
                }
                if(m.MemoryTier=="permanent" && Milestone.IsMatch(m.Text))
                {
                    if(!keys.Add(m.MemoryDate+"|"+m.MemoryName+"|"+m.MemoryNote))
                    { var duplicate=m.Copy(); duplicate.ArchiveRetired=true; duplicate.MemoryTier="removed"; h[i]=duplicate; changed=true; }
                    continue;
                }
                if(m.MemoryTier!="long" && !(m.MemoryTier=="recent" && Day(m.When)<Day(now).AddDays(-6))) continue;
                DateTime lastUsed=m.MemoryLastUsed ?? m.When;
                if((Day(now)-Day(lastUsed)).Days>=180)
                {
                    var faded=m.Copy(); faded.ArchiveRetired=true; faded.MemoryTier="removed"; faded.MemoryName=faded.MemoryNote=faded.MemoryDate=null;
                    h[i]=faded; changed=true; continue;
                }
                string tier=keys.Add(m.MemoryDate+"|"+m.MemoryName+"|"+m.MemoryNote)?"long":"removed";
                if(m.MemoryTier==tier) continue;
                var promoted=m.Copy();
                promoted.ArchiveRetired=tier=="removed"; promoted.MemoryTier=tier;
                h[i]=promoted; changed=true;
            }
            return changed;
        }
        internal static bool Remove(List<Message> h,string name)
        {
            bool found=false;
            for(int i=0;i<h.Count;i++)
            {
                var m=h[i];
                if(m.MemoryName!=name || m.MemoryTier=="removed") continue;
                EverydayArchive.WithdrawSource(h,m);
                var copy=m.Copy();
                copy.MemoryTier="removed"; copy.MemoryName=copy.MemoryNote=copy.MemoryDate=null; h[i]=copy; found=true;
            }
            return found;
        }
        internal static string Clock(DateTime now)
        {
            return "设备本地时间 "+now.ToLocalTime().ToString("yyyy-MM-dd dddd HH:mm zzz",Zh)+
                "。按每条话的发生日期理解昨天、明天。计划到期只能说明时间已过，结果需要用户确认。早晚按当地钟表理解，用户位置、天气、是否入睡都需要依据。";
        }
        internal static string Dated(Message m,DateTime now)
        {
            string delivered=EmbodiedVoice.ContextText(m);
            return Day(m.When)==Day(now)?delivered:"["+m.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm")+"] "+delivered;
        }
        public static string Respond(Message u,List<Message> h) { return Respond(u,h,null); }
        internal static string Respond(Message u,List<Message> h,List<Message> selected)
        {
            if(!ScopePolicy.IsCompanion(u))return null;

            string text=u.Text.Trim();
            string clean=text.TrimEnd('。','？','?','！','!');
            var duration=Regex.Match(clean,@"^(\d{1,4}|半|一)(分钟|小时|天)(?:之)?后(?:是)?几点$");
            if(duration.Success)
            {
                string amount=duration.Groups[1].Value, unit=duration.Groups[2].Value;
                double n=amount=="半"?0.5:amount=="一"?1:int.Parse(amount);
                var future=u.When.ToUniversalTime().AddMinutes(n*(unit=="小时"?60:unit=="天"?1440:1)).ToLocalTime();
                return "按设备当地时间，是"+future.ToString("M月d日 HH:mm")+"。";
            }
            var units=Regex.Match(clean,@"^(\d{1,6}(?:\.\d{1,3})?|半|一)(小时|周|星期|千克|公斤|升|公里)(?:等于|是|有)?(?:几|多少)(分钟|天|克|毫升|米)$");
            if(units.Success)
            {
                string src=units.Groups[2].Value, dst=units.Groups[3].Value, amount=units.Groups[1].Value;
                decimal scale=src=="小时" && dst=="分钟"?60:(src=="周" || src=="星期") && dst=="天"?7:
                    ((src=="千克" || src=="公斤") && dst=="克") || (src=="升" && dst=="毫升") || (src=="公里" && dst=="米")?1000:0;
                if(scale>0)
                {
                    decimal n=amount=="半"?0.5m:amount=="一"?1:decimal.Parse(amount,CultureInfo.InvariantCulture);
                    return amount+src+"等于"+(n*scale).ToString("0.###",CultureInfo.InvariantCulture)+dst+"。";
                }
            }
            if(clean=="昨天我们聊了什么" || clean=="我们昨天聊了什么")
            {
                int boundary=h.FindLastIndex(m=>m.Mine && m.ResetsModelContext==true && !m.ScopedReset);
                var yesterday=Day(u.When).AddDays(-1);
                var excerpts=h.Skip(boundary+1).Where(m=>m.DiaryTurn==null && !m.ContextBlocked && m.Mine && Day(m.When)==yesterday && !Control(m.Text) && !PreferenceMemory.IsEdit(m.Text) &&
                    !PreferenceMemory.IsLookup(m.Text) && m.MemoryTier!="removed").Reverse().Take(3).Reverse();
                string found=string.Join("\n",excerpts.Select(PreferenceMemory.Source));
                return found.Length==0?"我没有找到昨天可回顾的对话。":found;
            }
            var cal=Calendar.Match(clean);
            if(cal.Success)
            {
                string day=cal.Groups[1].Value;
                int delta=day=="明天"?1:day=="昨天"?-1:day=="后天"?2:day=="前天"?-2:0;
                return day+"是"+Day(u.When).AddDays(delta).ToString("yyyy年M月d日，dddd",Zh)+"。";
            }
            if(clean=="现在几点" || clean=="现在几点了") return "现在是设备当地时间 "+u.When.ToLocalTime().ToString("HH:mm")+"。";
            if (clean=="我们上次聊天是什么时候" || clean=="我们多久没聊了" || clean=="上次是什么时候聊的")
            {
                var previous=h.LastOrDefault(m=>m.Mine && !m.ContextBlocked && !m.ConsoleEvent && m.When<=u.When && !Control(m.Text));
                if(previous==null) return "这是我能看到的第一段聊天。";
                int days=(Day(u.When)-Day(previous.When)).Days;
                return "上一次是"+previous.When.ToLocalTime().ToString("M月d日 HH:mm")+"，"+
                    (days==0?"也是今天。":days==1?"就在昨天。":"到今天隔了"+days+"个日历日。");
            }
            if(clean=="我的生日是哪天" || clean=="我的生日是几月几日" || clean=="你记得我的生日吗")
            {
                var b=Facts(h).LastOrDefault(m=>m.MemoryName=="生日");
                u.LocalRecallSources=b==null?new string[0]:new[]{IdentityLedger.MemoryReference(b)};
                return b==null?"我还没有记下你的生日。":"你告诉过我，你的生日是"+b.MemoryNote+"。";
            }
            string query=Arg(text,"回看");
            if(query!=null)
            {
                if(query.Length==0) return "想找哪件事？例如「回看：车票」。";
                int boundary=h.FindLastIndex(m=>m.Mine && m.ResetsModelContext==true && !m.ScopedReset);
                var hits=h.Skip(boundary+1).Where(m=>m.Mine && m.DiaryTurn==null && !m.ContextBlocked && !m.ConsoleEvent && InWeek(m,u.When) && !Control(m.Text) && !PreferenceMemory.IsLookup(m.Text) &&
                    !PreferenceMemory.IsEdit(m.Text) && m.MemoryTier!="removed" && m.Text.Contains(query)).Reverse().Take(3);
                u.LocalRecallSources=hits.Select(IdentityLedger.Reference).ToArray();
                string result=string.Join("\n",hits.Select(PreferenceMemory.Source));
                return result.Length==0?"近七天没有找到相符的原话。":result;
            }
            query=Arg(text,"回忆往事");
            if(query!=null)
            {
                string result=string.Join("\n",RecallForReply(u,h,query,u.When,selected));
                return result.Length==0?"长期和永久记忆里还没有找到这件事。":result;
            }
            string name=Arg(text,"忘记记忆");
            if(name!=null)
            {
                if(name.Length==0 || !Remove(h,name)) return "没有找到这个名称的记忆。";
                u.ResetsModelContext=true; return "已移除这项记忆。";
            }
            var pin=Pin.Match(text);
            var birthday=Birthday.Match(text);
            var important=Important.Match(text);
            string note=null;
            if(pin.Success)
            {
                name=pin.Groups["key"].Value.Trim(); note=pin.Groups["value"].Value.Trim();
                if(name.Length==0 || note.Length==0) return "请填写记忆名称和内容。";
            }
            else if(important.Success)
            {
                name=important.Groups["key"].Value; name=name.Substring(name.StartsWith("我们的")?3:2);
                note=important.Groups["value"].Value.Trim();
            }
            else if(birthday.Success)
            {
                int month=int.Parse(birthday.Groups[1].Value), day=int.Parse(birthday.Groups[2].Value);
                if(month<1 || month>12 || day<1 || day>DateTime.DaysInMonth(2000,month)) return "这个月日不在公历上，请再确认一下。";
                name="生日"; note=month+"月"+day+"日";
            }
            else if(Control(text)) return "可以这样写：「永久记住：纪念日=6月2日」。";
            else return null;
            if(name=="生日")
            {
                var md=Regex.Match(note,@"^(?:公历|阳历)?(\d{1,2})月(\d{1,2})[日号]?$");
                if(md.Success)
                {
                    int month=int.Parse(md.Groups[1].Value), day=int.Parse(md.Groups[2].Value);
                    if(month<1 || month>12 || day<1 || day>DateTime.DaysInMonth(2000,month))
                        return "这个月日不在公历上，请再确认一下。";
                }
            }
            bool corrected=Arg(text,"更正记忆")!=null;
            string tier="permanent", eventDay=null;
            if(corrected)
            {
                var old=h.LastOrDefault(m=>m.MemoryName==name && m.MemoryTier!="removed");
                if(old==null) return "没有找到可以更正的这项记忆。";
                tier=old.MemoryTier; eventDay=old.MemoryDate;
            }
            if(Remove(h,name)) u.ResetsModelContext=true;
            Tag(u,name,note,tier,Day(u.When));
            if(eventDay!=null) u.MemoryDate=eventDay;
            return "记下了："+Label(u)+"。";
        }
    }
}
