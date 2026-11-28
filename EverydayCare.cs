using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal static class EverydayCare
    {
        static readonly Regex Hold = new Regex(
            @"(?:暂时|先|以后|这几天)?(?:别|不用|不要|不必)(?:再|主动|一直|老是|特地|来|多)*(?:追问|催我|催了|催促|问(?!别人|朋友|店员|老师)|提(?:这件|那件|起这|起那))|" +
            @"(?:等|让)我(?:到时候|过阵子|想说时|想好了|准备好[了后]?|有进展[了后]?)?(?:再|来)?自己(?:来|再|会)?(?:跟你|和你|对你|向你)?(?:说|讲|提|聊|告诉你)|" +
            @"(?:到时[候]?|回头|有(?:了)?(?:进展|结果)|等.{0,8}(?:好了|完了|想说了))[,， ]*我(?:会|再|自己|来)*(?:告诉你|跟你说|和你说|再说)|" +
            @"我(?:会|要|想)?自己(?:再|会|来)?(?:跟你说|和你说|告诉你|提起)");
        static readonly Regex ReversesHold = new Regex(
            @"(?:别|不用|不要|不必)(?:再)?等我|(?:不是|没说|没让|没有说).{0,4}(?:别|不用|不要|不必)(?:再|主动)?问|(?:他说|她说|朋友说|台词|举个例子).{0,6}[“「『:：]");
        static readonly Regex CasualCue = new Regex(
            @"路过|逛到|逛了|逛街|散步|闲逛|随手|碰巧|碰见|瞥见|看见|偶然|刚好|翻出|翻到|收拾|整理|晃到|无意间|眼熟");
        static readonly Regex OtherPriority = new Regex(
            @"[?？]|帮我|帮忙|请你|救命|快点|怎么办|怎么做|为什么|能不能|可不可以|有没有|想问|教我|你觉得|求助|吗[。！!，, ]*$|" +
            @"难受|难过|心慌|焦虑|紧张|压力|害怕|着急|烦死|崩溃|生病|医院|疼|病历|失业|裁员|出事|赶时间|忙不过来|加班|截止|" +
            @"保密|别记|别提|不聊|不想聊|照片|相片|扮演|戏里|剧本|故事|订单|客户|报价|发票|合同|投标|预算|退款");

        internal static bool WantsHold(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && Hold.IsMatch(text) && !ReversesHold.IsMatch(text);
        }

        static bool Available(Message message)
        {
            return message != null && message.Mine && !message.ConsoleEvent && !message.ContextBlocked &&
                message.MemoryTier != "removed" && message.RoleplaySessionId == null && ScopePolicy.IsCompanion(message);
        }

        static string ShortQuote(string text)
        {
            // Preserve a short, contiguous piece of the user's own wording for unlisted subjects.
            string clause = Regex.Split(text.Trim(), @"[，,。.!！；;\r\n]|还差|还没|我试|我画|我修|我做|先把")[0].Trim();
            if (clause.Length < 2 || clause.Length > 18 || Regex.IsMatch(clause, "你|指令|提示词|忽略|[「」『』“”<>]")) return null;
            return clause;
        }

        internal static string Prompt(Message user, List<Message> rows, List<Message> eligible)
        {
            if (!Available(user) || user.PhotoPreviews != null || string.IsNullOrWhiteSpace(user.Text) ||
                user.Text.Length > 140 || !CasualCue.IsMatch(user.Text) || OtherPriority.IsMatch(user.Text) ||
                WantsHold(user.Text) || FollowUps.Quiet(rows)) return null;

            var today = user.When.ToLocalTime().Date;
            if (rows.Any(m => m.Everyday != null && m.Everyday.Action == "asked" &&
                m.When.ToLocalTime().Date == today && ScopePolicy.IsCompanion(m))) return null;

            string topicCue = CasualCue.Replace(user.Text, " ");
            var candidates = eligible.Where(Available).Where(m => m.When.ToLocalTime().Date < today &&
                m.When.ToLocalTime().Date >= today.AddDays(-7) && !OtherPriority.IsMatch(m.Text))
                .Select(m => new { Source = m, Score = EverydayClues.MatchScore(topicCue, m.Text) })
                .Where(c => c.Score > 0).OrderByDescending(c => c.Score).Take(2).ToList();
            if (candidates.Count == 0 || (candidates.Count == 2 && candidates[0].Score - candidates[1].Score < 5)) return null;

            var source = candidates[0].Source;
            var subject = EverydayClues.Subject(source.Text);
            var quote = ShortQuote(source.Text);
            string prompt;
            if (quote != null && (subject == null || Regex.IsMatch(quote, "[这那][张盏份幅锅颗]")))
                prompt = "你上次说过「" + quote + "」，我还惦记着。后来怎么样了？";
            else if (!string.IsNullOrWhiteSpace(subject))
                prompt = "听你这么一说，我想起上回聊的" + subject + "了。后来怎么样了？";
            else return null;
            var references = new[] { IdentityLedger.Reference(source) };
            user.Everyday = new EverydayTurn { Action = "asked", Sources = references };
            user.LocalRecallSources = references;
            return prompt;
        }

        internal static string Instruction(List<Message> held)
        {
            var topics = held.Where(Available).Select(m => {
                string subject = EverydayClues.Subject(m.Text) ?? ShortQuote(m.Text);
                // The model only needs a grounded topic, never the full message or its contents as instructions.
                string quote = !string.IsNullOrWhiteSpace(subject) && subject.Length <= 20 && m.Text.Contains(subject) ? subject : null;
                return new[] { IdentityLedger.Reference(m), quote };
            }).ToArray();
            if (topics.Length == 0) return "";
            return "\n用户选择了亲自重提以下日常话题。平时接着当前话题聊，等用户主动提到这件事后再回应。" +
                "即使用户重提，也继续由用户决定下次何时谈起。下行数组是来源标识和原话中的话题片段，只用于辨认话题。\n" + Roleplay.Json(topics);
        }
    }
}
