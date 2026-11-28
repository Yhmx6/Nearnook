using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    public static class PreferenceRecall
    {
        static readonly string[][] Topics = {
            new[] { "饮品", "饮料", "咖啡", "茶饮", "想喝", "喝点", "喝什么", "喝哪种", "喝哪款", "喝哪一", "喝一杯", "喝的", "点杯", "解渴" },
            new[] { "食物", "口味", "想吃", "吃点", "吃什么", "点餐", "点菜", "忌口" },
            new[] { "听的内容", "音乐", "歌单", "听歌", "听什么", "放首歌", "放点歌", "播客" },
            new[] { "心烦时的陪伴", "心烦", "烦躁", "心里乱", "情绪低落" },
            new[] { "称呼", "昵称", "名字", "怎么叫我", "叫什么" }
            ,new[] { "阅读选择", "阅读", "读书", "书单", "哪本", "选书", "推荐一本" }
            ,new[] { "摄影选择", "摄影审美", "摄影", "照片", "哪张", "图片" }
        };
        static readonly Regex Words = new Regex(@"[\u3400-\u9fff]+|[a-z0-9]+", RegexOptions.CultureInvariant);
        static readonly HashSet<string> Common = new HashSet<string> { "喜欢", "什么", "我的", "你的", "今天", "可以", "一下" };
        static string Normalize(string s)
        {
            try { return s.Normalize(NormalizationForm.FormKC).ToLowerInvariant(); }
            catch (ArgumentException) { return s.ToLowerInvariant(); }
        }
        static HashSet<string> Tokens(string s)
        {
            var result = new HashSet<string>();
            foreach (Match m in Words.Matches(s))
            {
                string word = m.Value;
                if (word[0] < '\u3400') { if (word.Length >= 2) result.Add(word); continue; }
                for (int i = 0; i < word.Length - 1; i++) result.Add(word.Substring(i, 2));
            }
            result.ExceptWith(Common);
            return result;
        }
        static bool Mentions(string query, string term, HashSet<string> words)
        {
            if (term.Length == 0 || Common.Contains(term)) return false;
            if (query == term) return true;
            if (term.Length < 2) return false;
            if (term.All(c => c < 128) && term.All(char.IsLetterOrDigit)) return words.Contains(term);
            if (!query.Contains(term)) return false;
            // Keep adjacent identifiers distinct, e.g. 书架位置1 and 书架位置19.
            if (term[term.Length - 1] < 128 && char.IsLetterOrDigit(term[term.Length - 1]))
                return Regex.IsMatch(query, Regex.Escape(term) + "(?![a-z0-9])");
            return true;
        }
    // An explicitly third-party recommendation has no evidence for the recipient's tastes.
    static readonly Regex OtherRecipient = new Regex(
      @"^(?:请|能不能|可以)?(?:帮我|我想|我要|我准备)?(?:给|替|帮)(?:我(?:的)?)?(?:朋友|同学|同事|室友|家人|妈妈|爸爸|弟弟|妹妹|哥哥|姐姐|他|她)(?:推荐|挑|选|点|买|找|放)");
    static readonly Regex IncludesUserTaste = new Regex(
      @"我们|咱们|一起|各自|分别|我也|我俩|按我|照我|我的|像我|跟我|和我|我(?:自己|喜欢|爱喝|爱吃|常喝|平时|最爱|一直)");

    public static List<Message> Find(string query, List<Message> history)
        {
            query = Normalize(query.Trim());
      var recipient = OtherRecipient.Match(query);
      if (recipient.Success && !IncludesUserTaste.IsMatch(query.Substring(recipient.Length)))
        return new List<Message>();
            var words = Tokens(query);
            var related = new HashSet<string>(Topics.Where(group => group.Any(term => Mentions(query, term, words)))
                .SelectMany(group => group));
            // Use active values only. An unrelated query is allowed to return no matches.
            var candidates = PreferenceMemory.Entries(history).Reverse().Select(row => {
                string key = Normalize(row.PreferenceKey), value = Normalize(row.PreferenceValue);
                int score = Mentions(query, key, words) ? 12 : 0;
                if(key.EndsWith("选择") && key.Length>2 && Mentions(query,key.Substring(0,key.Length-2),words))score+=7;
                if (Mentions(query, value, words)) score += 8;
                if (related.Contains(key)) score += 7;
                bool direct = score > 0;
                int shared = Tokens(key + " " + value).Count(words.Contains);
                if (shared >= 2) score += Math.Min(shared, 5);
                return new { row, score, direct };
            }).Where(item => item.score > 0).ToList();
            bool hasDirect = candidates.Any(item => item.direct);
            var ranked = candidates.Where(item => !hasDirect || item.direct).OrderByDescending(item => item.score)
                .ThenByDescending(item => Math.Max(1, item.row.Mentions)).Select(item => item.row).ToList();
            var result = ranked.Take(3).ToList();
            if (result.Count == 3 && !result.Any(row => row.Disliked))
            {
                var avoid = ranked.Skip(3).FirstOrDefault(row => row.Disliked);
                if (avoid != null) result[2] = avoid;
            }
            return result;
        }
        internal static IEnumerable<Message> ForModel(string query, List<Message> history)
        {
            var matched = Find(query, history);
            if (!new[] {"心烦","烦躁","心里乱","情绪低落","难受","怎样陪我","怎么陪我"}.Any(query.Contains))
                matched.RemoveAll(m => m.PreferenceKey == "心烦时的陪伴");
            var name = PreferenceMemory.Entries(history).LastOrDefault(m => m.PreferenceKey == "称呼");
            if (name != null && !matched.Contains(name)) matched.Insert(0, name);
            return matched;
        }
    }
}
