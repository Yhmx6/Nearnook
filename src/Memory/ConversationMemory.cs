using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;

namespace WhaleChat
{
    // Text-only success response of getChatMemory in PC2005-cloud/dsh-pet v0.4.9.
    [DataContract]
    public sealed class RecentChat
    {
        public const int DefaultRounds = 5;
        [DataMember(Name = "ok")] public bool Ok { get; private set; }
        [DataMember(Name = "rounds")] public int Rounds { get; private set; }
        [DataMember(Name = "messages")] public List<RecentMessage> Messages { get; private set; }

        public static List<Message> Window(List<Message> history, int rounds)
        {
            history=ScopePolicy.Companion(history);

            if (rounds < 0 || rounds > 200) throw new ArgumentOutOfRangeException("rounds");
            history = history.Where(m=>!m.ConsoleEvent).ToList();
            int count = Math.Min(history.Count, rounds * 2);
            return history.GetRange(history.Count - count, count);
        }
        public static RecentChat From(List<Message> history, int rounds)
        {
            return new RecentChat { Ok = true, Rounds = rounds,
                Messages = Window(history, rounds).Select(m => new RecentMessage(m)).ToList() };
        }
    }

    [DataContract]
    public sealed class RecentMessage
    {
        [DataMember(Name = "role")] public string Role { get; private set; }
        [DataMember(Name = "content")] public string Content { get; private set; }
        [DataMember(Name = "ts")] public long Timestamp { get; private set; }
        static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        public RecentMessage(Message message)
        {
            Role = message.Mine ? "user" : "assistant";
            Content = message.Text;
            Timestamp = (message.When.ToUniversalTime() - Epoch).Ticks / TimeSpan.TicksPerMillisecond;
        }
    }

    public static class PreferenceMemory
    {
        public static IEnumerable<Message> Entries(List<Message> history)
        {
            history=ScopePolicy.Companion(history);

            return history.Where(m => m.Mine && !m.Tentative && !string.IsNullOrEmpty(m.PreferenceKey)
                && !string.IsNullOrEmpty(m.PreferenceValue));
        }
        static bool SameKey(string left, string right)
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }
        static string Argument(string text, string verb)
        {
            if (text.StartsWith(verb + "：", StringComparison.Ordinal) ||
                text.StartsWith(verb + ":", StringComparison.Ordinal))
                return text.Substring(verb.Length + 1).Trim();
            return null;
        }
        static bool SingleLine(string text)
        {
            return text.IndexOfAny(new[] { '\r', '\n' }) < 0;
        }
    enum PreferenceMatch { Key, Item, Either }
    static readonly System.Text.RegularExpressions.Regex ForgetTaste = new System.Text.RegularExpressions.Regex(
      @"^(?:请|麻烦你)?(?:忘掉|忘记)我对(?<item>[\p{L}\p{Nd} ·-]{1,38})的(?:偏好|喜好)[。！!]?\z");

    static bool Unpin(List<Message> next, string key, PreferenceMatch match = PreferenceMatch.Key)
        {
            bool removed = false;
            for (int i = 0; i < next.Count; i++)
            {
                Message previous = next[i];
        if (!previous.Mine || string.IsNullOrEmpty(previous.PreferenceKey)) continue;
        bool matchesKey = match != PreferenceMatch.Item && SameKey(previous.PreferenceKey,key);
        bool matchesItem = match != PreferenceMatch.Key && SameKey(previous.PreferenceValue,key) &&
          (match != PreferenceMatch.Item || DialogueLearning.IsTasteCategory(previous.PreferenceKey));
        if (matchesKey || matchesItem)
                {
                    next[i] = previous.WithoutPreference();
                    removed = true;
                }
            }
            return removed;
        }
        public static string Source(Message entry)
        {
            if (entry.ConsoleEvent) return "控制台手动添加";
            return entry.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)
                + "  ·  " + entry.Text;
        }
        // next is an uncommitted list. Replace old records, never mutate shared history.
        public static string Respond(Message user, List<Message> next, IReplyProvider provider)
        {
            return LocalResponse(user, next, true) ?? provider.Reply(user.Text, MemoryCycle.Recent(next,user.When,user.Text).AsReadOnly());
        }
        internal static bool IsEdit(string text)
        {
      return Argument(text, "记住") != null || Argument(text, "忘记") != null ||
        text.StartsWith("以后叫我", StringComparison.Ordinal) || ForgetTaste.IsMatch(text.Trim());
        }
        internal static bool IsLookup(string text)
        {
            return Argument(text, "回想") != null || Argument(text, "回忆") != null || text.TrimEnd('？', '?', '。') == "你还记得我叫什么吗";
        }
        internal static string LocalResponse(Message user, List<Message> next, bool offlineGreeting, List<Message> selected=null)
        {
            if(!ScopePolicy.IsCompanion(user))return null;

            string text = user.Text;
            string topic = Argument(text, "回忆");
            if (topic != null)
            {
                if (topic.Length == 0) return "你想回忆哪件事？可以发“回忆：我想喝点什么”。";
                var entries = PreferenceRecall.Find(topic, next);
                var memoirs = MemoryCycle.RecallForReply(user,next,topic,user.When,selected).ToList();
                user.LocalRecallSources=user.LocalRecallSources.Concat(entries.Select(IdentityLedger.PreferenceReference)).ToArray();
                if (entries.Count == 0 && memoirs.Count == 0) return "偏好本里还没找到和这句话相关的记录。";
                return string.Join("\n\n", entries.Select(m => m.PreferenceKey + " · " + m.DisplayValue + "\n" + Source(m)).Concat(memoirs));
            }
            if (IsEdit(text)) user.ResetsModelContext = false;
            string pair = Argument(text, "记住");
            const string nickname = "以后叫我";
            if (text.StartsWith(nickname, StringComparison.Ordinal))
                pair = "称呼=" + text.Substring(nickname.Length).Trim().TrimEnd('。', '！', '!');
            if (pair != null)
            {
                int split = pair.IndexOfAny(new[] { '=', '＝' });
                string key = split < 0 ? "" : pair.Substring(0, split).Trim();
                string value = split < 0 ? "" : pair.Substring(split + 1).Trim();
                if (key.Length == 0 || key.Length > 32 || value.Length == 0 || value.Length > 160 || !SingleLine(pair))
                    return "可以这样告诉我：记住：饮品=无糖乌龙。每次记一项，名称最多 32 字，内容最多 160 字。";
                var same = Entries(next).LastOrDefault(m => SameKey(m.PreferenceKey, key) && SameKey(m.PreferenceValue, value) && !m.Disliked);
                user.Mentions = same == null ? 1 : Math.Max(1, same.Mentions) + 1;
                user.ResetsModelContext = Unpin(next, key);
                user.PreferenceKey = key;
                user.PreferenceValue = value;
                return SameKey(key, "称呼") ? "好呀，" + value + "。以后我就这样叫你。" : "记下了，你的" + key + "是“" + value + "”。";
            }
            string lookup = Argument(text, "回想");
      var taste = ForgetTaste.Match(text.Trim());
      if (taste.Success)
      {
        string item = taste.Groups["item"].Value.Trim();
        if (item.Length == 0) return "你想让我忘记哪一项偏好？";
        bool removed = Unpin(next,item,PreferenceMatch.Item);
        user.ResetsModelContext = removed;
        return removed ? "好，我已移除你对“" + item + "”的偏好记录。" : "没有找到你对“" + item + "”的偏好记录。";
      }
            string forget = Argument(text, "忘记");
            bool asksName = text.TrimEnd('？', '?', '。') == "你还记得我叫什么吗";
            if (asksName) lookup = "称呼";
            if (lookup != null || forget != null)
            {
                string key = lookup ?? forget;
                if (key.Length == 0) return "你想说哪一项？可以发“回想：称呼”或“忘记：称呼”。";
                if (forget != null)
                {
                    bool removedNote = MemoryCycle.Remove(next,key);
          user.ResetsModelContext = Unpin(next, key, PreferenceMatch.Either) || removedNote;
                    if (removedNote) return "已移除这项记忆。原聊天仍可查阅。";
                    return user.ResetsModelContext == true ? "我把“" + key + "”从偏好本里拿掉了。原聊天仍可查阅。" : "我还没有记下“" + key + "”这项偏好。";
                }
                var found = Entries(next).Where(m => SameKey(m.PreferenceKey, key) || SameKey(m.PreferenceValue, key))
                    .OrderByDescending(m => Math.Max(1, m.Mentions)).ThenByDescending(m => m.When).ToList();
                user.LocalRecallSources=found.Select(IdentityLedger.PreferenceReference).ToArray();
                if (found.Count == 0) return "我还没有记下“" + key + "”这项偏好。";
                return string.Join("\n\n", found.Select(m => m.PreferenceKey + " · " + m.DisplayValue + "\n你当时说：" + Source(m)));
            }
            if (offlineGreeting && (text == "你好" || text == "你好！" || text == "打个招呼"))
            {
                Message name = Entries(next).LastOrDefault(m => SameKey(m.PreferenceKey, "称呼"));
                if (name != null) return "嗨，" + name.PreferenceValue + "。今天过得怎么样？";
            }
            return null;
        }
    }
}
