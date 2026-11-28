using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal static class PreferenceLearning
    {
        static readonly Regex Statement = new Regex(
            @"^(?<self>我)?(?:现在|最近|已经|后来|其实|一直|平时|真的|越来越|又)?(?<stance>不再喜欢|不太喜欢|不喜欢|不再爱|不爱|讨厌|不想再|再也不想|最喜欢|更喜欢|很喜欢|喜欢|偏爱|爱好|爱|想|经常|习惯|通常|总是|平时|一般)(?<activity>喝|吃|听|玩|看)?(?<item>[\p{L}\p{Nd}][\p{L}\p{Nd} ·-]{0,38}?)了?[。！!]?\z");
        static readonly Regex Ambiguous = new Regex("如果|假如|的话|今天|这次|今晚|暂时|不过|因为|所以|还是|好像|可能|有点想|的时候|吗|么|吧|但|或者|以及|不代表|才怪|不如|而不是|以后再|的人");
        static readonly Regex Reversal = new Regex(@"^(?:我)?(?:现在|已经|最近)?(?:不再喜欢|不喜欢|不爱)(?<activity>喝|吃|听|玩|看)?(?:它|这个|那个)?了[。！!]?\z");
        static readonly Regex TiredOf = new Regex(@"^(?:我)?(?<item>[\p{L}\p{Nd}]{1,32})[，, ]*(?:我)?(?:已经)?(?:喝|吃|听|玩|看)腻了[。！!]?\z");
        static readonly Regex ChangedMind = new Regex(@"^我(?:以前|之前|原来)(?:很|最)?喜欢(?<object>[\p{L}\p{Nd}]{1,32})[，,]\s*(?:我)?(?:现在|最近|如今)(?:已经)?(?:不喜欢|不爱)了[。！!]?\z");
        static readonly Regex Drink = new Regex("茶|咖啡|牛奶|可乐|果汁|汽水|柠檬水|酸梅汤|啤酒|拿铁|美式");
    static readonly Regex LikeAgain = new Regex(
      @"^我(?:以前|之前|原来)(?:不喜欢|不爱|讨厌)(?<object>[\p{L}\p{Nd} ·-]{1,32})[，,]\s*(?:我)?现在(?:又|重新)喜欢了[。！!]?\z");
    public static bool Learn(Message user, List<Message> next)
        {
            if(!ScopePolicy.IsCompanion(user))return false;

      string statement = DialogueLearning.PreferenceEvidence(user.Text);
      if (!user.Mine || string.IsNullOrEmpty(statement) || statement.Length > 64 || Ambiguous.IsMatch(statement)) return false;
      var likeAgain = LikeAgain.Match(statement);
      if (likeAgain.Success) statement = "我喜欢" + likeAgain.Groups["object"].Value;
      var changedMind = ChangedMind.Match(statement);
            if (changedMind.Success) statement = "我不喜欢" + changedMind.Groups["object"].Value;
            var reversal = Reversal.Match(statement);
            if (reversal.Success)
            {
                if (next.Count < 2) return false;
                var last = next[next.Count - 2];
                if (!last.Mine || last.Tentative || last.PreferenceKey == "称呼" || string.IsNullOrEmpty(last.PreferenceValue)) return false;
                string activityHint = reversal.Groups["activity"].Value;
                if (activityHint.Length > 0 && TopicFor(activityHint) != last.PreferenceKey) return false;
                statement = "我不喜欢" + last.PreferenceValue;
            }
            var tired = TiredOf.Match(statement);
            if (tired.Success)
            {
                string target = tired.Groups["item"].Value.TrimEnd('我');
                if (target.Length > 1 && "喝吃听玩看".Contains(target[0]) &&
                    next.Any(r => r.Mine && Same(r.PreferenceValue, target.Substring(1)))) target = target.Substring(1);
                if (!next.Any(r => r.Mine && Same(r.PreferenceValue, target))) return false;
                statement = "我不喜欢" + target;
            }
            var m = Statement.Match(statement);
            if (!m.Success) return false;
            string item = m.Groups["item"].Value.Trim();
            if (item.Length == 0 || item == "了" || item == "它" || item == "那个" || item == "这个" ||
                item.Contains("喜欢") || item.Contains("讨厌") || item.Contains("我不")) return false;
            string stance = m.Groups["stance"].Value;
            bool dislike = stance.StartsWith("不") || stance.StartsWith("再也不") || stance == "讨厌";
            bool habit = stance == "经常" || stance == "习惯" || stance == "通常" || stance == "总是" || stance == "平时" || stance == "一般" || stance == "想";
            string activity = m.Groups["activity"].Value;
            if (habit && activity.Length == 0) return false;
            var known = next.LastOrDefault(r => r.Mine && r.PreferenceKey != "称呼" && Same(r.PreferenceValue, item));
            if (!m.Groups["self"].Success && !(dislike && known != null)) return false;
            string key = TopicFor(activity) ?? (known != null ? known.PreferenceKey : Drink.IsMatch(item) ? "饮品" : "喜好");
            return Store(user,next,key,item,dislike,habit);
        }
        static string TopicFor(string activity)
        {
            switch (activity)
            {
                case "喝": return "饮品";
                case "吃": return "食物";
                case "听": return "听的内容";
                case "玩": return "娱乐";
                case "看": return "看的内容";
                default: return null;
            }
        }

        internal static bool Store(Message user, List<Message> next, string key, string item, bool dislike, bool habit)
        {
            if(!ScopePolicy.IsCompanion(user))return false;

            var previous = next.LastOrDefault(r => r.Mine && Same(r.PreferenceKey, key) && Same(r.PreferenceValue, item));
            if (habit && previous != null && previous.Disliked) return false;
            bool changed = previous != null && previous.Disliked != dislike;
            int count = previous == null || changed ? 1 : Math.Max(1, previous.Mentions) + 1;
            user.PreferenceKey = key;
            user.PreferenceValue = item;
            user.Disliked = dislike;
            user.Mentions = count;
            user.Tentative = habit && count < 2 && (previous == null || previous.Tentative);
            if (previous != null)
            {
                int index = next.LastIndexOf(previous);
                next[index] = previous.WithoutPreference();
                if (changed) user.ResetsModelContext = true;
            }
            return true;
        }
        static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
    }
}
