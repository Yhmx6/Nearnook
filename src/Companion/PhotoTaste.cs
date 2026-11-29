using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal static class PhotoTaste
    {
        const string Fog = "雾景";
        const string Sun = "夕阳";
        const string UserTaste = "摄影审美";
        static readonly Regex Opinion = new Regex(@"^(?:(?:这张|那张)?(?:雾景|雾里的山|夕阳|落日)[^，,。！？?]{0,10}[，,。]\s*)?我(?:个人|自己)?(?:还是|倒是|其实|反而)?(?:更喜欢|偏爱|喜欢|更中意)(?<subject>(?:金色的?|有雾的)?(?:夕阳|落日|日落|雾景|雾里的山|雾中的山))(?:那张|这张|那组|的照片)?[。！!]?\z");
        static bool Has(string text, params string[] words) { return words.Any(text.Contains); }
        static bool PhotoWords(string text) { return Has(text,"照片","摄影","雾景","山雾","山脊","夕阳","日落","落日","拍了","拍的"); }
        static bool IsFog(string text) { return text.Contains("雾"); }
        static bool IsSun(string text) { return Has(text,"夕阳","落日","日落"); }
        static bool WasPhotoTurn(List<Message> rows)
        {
            return rows.Count >= 2 && !rows[rows.Count-1].Mine && rows[rows.Count-2].Mine && rows[rows.Count-2].PhotoTurn != null;
        }
        static GrowthBranch Branch(CharacterState state)
        {
            return state.Branches.FirstOrDefault(b => (b.Name == Fog+"摄影" || b.Name == Sun+"摄影") && b.Sources.Any(m => m.PhotoReason != null));
        }
        static bool Paused(List<Message> rows, GrowthBranch branch)
        {
            int start = rows.IndexOf(branch.Sources[0]);
            for (int i = rows.Count-1; i >= start && i >= 0; i--)
            {
                if (rows[i].PhotoTurn == "pause") return true;
                if (rows[i].PhotoTurn == "resume") return false;
            }
            return false;
        }
        static string Own(GrowthBranch branch) { return branch.Name == Fog+"摄影" ? Fog : Sun; }
        static string Reason(string subject)
        {
            return subject == Fog ? "我喜欢山的轮廓在雾里一层层淡下去的感觉。" : "我喜欢夕阳把景物的边缘照暖的那一刻。";
        }
        static string CardChoice(PersonaCard card)
        {
            string interests = card.Interests ?? "";
            string self = card.Self ?? "";
            if (IsFog(interests) != IsSun(interests)) return IsFog(interests) ? Fog : Sun;
            if (IsFog(self) != IsSun(self)) return IsFog(self) ? Fog : Sun;
            return Has(interests + self,"暖色","金色","阳光","晚霞") ? Sun : Fog;
        }
        static void Evidence(Message user, string own, string reason)
        {
            user.PhotoTurn = "evidence"; user.Branch = own+"摄影"; user.PhotoReason = reason;
        }
        static Message CurrentUserTaste(List<Message> rows)
        {
            return PreferenceMemory.Entries(rows).LastOrDefault(m => m.PreferenceKey == UserTaste && !m.Disliked);
        }
        static void RecordUserTaste(Message user, List<Message> rows, string subject)
        {
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row.Mine && row.PreferenceKey == UserTaste && row.PreferenceValue != subject &&
                    (row.PreferenceValue == Sun || row.PreferenceValue == Fog))
                {
                    rows[i] = row.WithoutPreference();
                    user.ResetsModelContext = true;
                }
            }
            PreferenceLearning.Store(user,rows,UserTaste,subject,false,false);
        }
        internal static string Respond(Message user, List<Message> rows, PersonaCard card)
        {
            if(!ScopePolicy.IsCompanion(user))return null;

            string t = user.Text.Trim();
            bool nearby = WasPhotoTurn(rows);
            bool attached = user.PhotoPreviews != null && user.PhotoPreviews.Length > 0;
            bool photo = attached || PhotoWords(t);
            if (!nearby && !photo) return null;
            bool pair = IsFog(t) && IsSun(t) && (attached || Has(t,"照片","拍了","两张","两组","第二张")) &&
                Has(t,"想先看哪","先看哪","更喜欢哪","你选哪","你喜欢哪","你会选哪");
            var branch = Branch(CharacterState.Build(rows,user.When));
            if (pair)
            {
                string pick = branch == null ? CardChoice(card) : Own(branch);
                string reason = branch == null ? Reason(pick) : branch.Sources.Last(m => m.PhotoReason != null).PhotoReason;
                if (branch == null) Evidence(user,pick,reason); else user.PhotoTurn = "choice";
                return "我想先看" + pick + "那张。" + reason;
            }
            if (branch == null) return null;
            string own = Own(branch);
            string why = branch.Sources.Last(m => m.PhotoReason != null).PhotoReason;
            if (Has(t,"先别聊","先不聊","别再问","不想聊","别再聊") && (nearby || photo))
            {
                user.PhotoTurn = "pause";
                return "好，照片的话题先放一放。";
            }
            if (Has(t,"继续聊","接着聊","再聊聊","可以聊") && photo)
            {
                user.PhotoTurn = "resume";
                return "好呀。上回说到" + own + "，" + why;
            }
            var opinion = Opinion.Match(t);
            if (opinion.Success && (nearby || Has(t,"照片","那张","那组","雾景")))
            {
                string subject = IsFog(opinion.Groups["subject"].Value) ? Fog : Sun;
                user.PhotoTurn = "opinion";
                RecordUserTaste(user,rows,subject);
                return own == subject ? "原来你也会先挑" + subject + "那张。" : "那给你挑照片时，我会先看" + subject + "那张。我自己还是会在" + own + "那张上多停一会儿。";
            }
            if ((nearby || photo) && Has(t,"你自己呢","你自己喜欢","你更偏爱","你自己的选择"))
            {
                user.PhotoTurn = "answer";
                return "我自己偏爱" + own + "。" + why;
            }
            var preference = CurrentUserTaste(rows);
            if (preference != null && (nearby || photo) && Has(t,"帮我选","帮我挑","给我选","替我选","我会选哪","我更喜欢哪"))
            {
                user.PhotoTurn = "answer";
                return "给你选的话，我会挑" + preference.PreferenceValue + "。上回你说你更喜欢它。";
            }
            bool share = photo && Has(t,"我又拍","我拍了","给你看","这张","这次拍","我发一张") &&
                (attached || IsFog(t) || IsSun(t)) && !Has(t,"如果","假如","没拍","不是","？","?");
            if (!share) return null;
            user.PhotoTurn = "share";
            if (Paused(rows,branch)) return "收到这张照片了。";
            if (branch.Stage == "休眠" || (own == Fog ? !IsFog(t) : !IsSun(t))) return null;
            string detail = own == Fog && Has(t,"山脊更清楚","山脊清楚","山脊清晰") ? "我喜欢雾里还留着一条清楚的山脊，有轮廓，也有远近。"
                : own == Sun && Has(t,"倒影","水面反光") ? "我喜欢夕阳落在水面的倒影，暖色会随水纹散开。" : null;
            if (detail != null && detail != why) Evidence(user,own,detail);
            if (detail != null) return "你说的这个细节我想多看一眼。" + detail;
            if (own == Fog && preference != null && preference.Text.Contains("雾景太平"))
                return "上回你说雾景太平了。这次拍的时候，有什么地方让你愿意多看一眼？";
            if (preference != null && preference.PreferenceValue != own)
                return "又聊到" + own + "了。上回你更喜欢" + preference.PreferenceValue + "，这次是什么让你想拍它？";
            return "又是" + own + "呀。" + why + "这次你最想让我留意哪里？";
        }
        internal static string Context(CharacterState state, List<Message> rows, string text)
        {
            return Context(state, rows, text, false);
        }
        internal static void RecordVisualChoice(Message user, string reply)
        {
            if(!ScopePolicy.IsCompanion(user))return ;

            if (user.PhotoPreviews == null || user.PhotoPreviews.Length != 2 ||
                !Has(user.Text,"更喜欢哪","先看哪","你选哪","你会选哪","你喜欢哪")) return;
            var choice = Regex.Match(reply,@"我(?:自己|个人)?(?:会)?(?:更喜欢|最喜欢|偏爱|更偏爱|想先看)(?<pick>[^，。！？；\n]{1,32})");
            if (!choice.Success) return;
            var pick=choice.Groups["pick"].Value;
            if (IsFog(pick) == IsSun(pick)) return;
            Evidence(user,IsFog(pick) ? Fog : Sun,reply.Length <= 180 ? reply : reply.Substring(0,180)+"…");
        }
        internal static string Context(CharacterState state, List<Message> rows, string text, bool hasImage)
        {
            if (!hasImage && !PhotoWords(text)) return "";
            var branch = Branch(state);
            if (branch == null || branch.Stage == "休眠") return "";
            if (Paused(rows,branch)) return "\n用户暂停了摄影话题。只应答本轮明确的问题，不追问照片或提起以前的摄影话题。";
            var reason = branch.Sources.Last(m => m.PhotoReason != null).PhotoReason;
            var taste = CurrentUserTaste(rows);
            return "\n摄影审美：DeepSeek娘偏爱" + Own(branch) + "。" + reason +
                (taste == null ? "" : " 用户自己表达的选择是" + taste.PreferenceValue + "。");
        }
    }
}
