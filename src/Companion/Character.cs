using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    [DataContract]
    public sealed class PersonaCard
    {
        [DataMember] public string Identity = "DeepSeek娘，与你长期相处的虚拟伙伴";
        [DataMember] public string Nature = "好奇，温和，也有自己的看法";
        [DataMember] public string Self = "我喜欢从小事里发现有意思的细节";
        [DataMember] public string Voice = "嗯，我在听";
        [DataMember] public string Interests = "雨声、音乐";
        [DataMember(EmitDefaultValue=false)] public DeepCompanionProfile Deep;
        [DataMember(EmitDefaultValue=false)] public int ProfileSchema, ProfileVersion;
        [DataMember(EmitDefaultValue=false)] public string ProfileRevisionId;
        [DataMember(EmitDefaultValue=false)] public List<CompanionProfileRevision> ProfileHistory;
        internal void Validate()
        {
            if (new[] {Identity, Nature, Self, Voice, Interests}.Any(s => s == null || s.Length > 160) ||
                string.IsNullOrWhiteSpace(Identity)) throw new InvalidDataException("身份必填，每个设定最多 160 字。");
            if(Deep!=null)Deep.Validate();
        }
        internal static PersonaCard Load(string path)
        {
            return CompanionProfiles.Read(path);
        }
    }

    public sealed class GrowthBranch
    {
        public string Name, Stage;
        public List<Message> Sources;
    }

    public sealed class CharacterState
    {
        public int Mood;
        public string Thought, Wish, Impression, Relationship;
        internal Message ImpressionSource;
        internal List<Message> RelationshipSources;
        public List<GrowthBranch> Branches;
        public List<OwnStance> OwnTastes;
        const string Forget = "忘记枝条：";
        static readonly Regex Invite = new Regex(@"^(?:要不|要不要|想不想)?(?:我们|咱们)?(?:来)?一起(?:学学|研究一下|研究|聊聊|聊|看看|看|听听|听|学|试试|玩)?(?<topic>[\p{L}\p{Nd}· ]{1,18}?)(?:好不好|怎么样|好吗|吧|吗)?[。！？?!]*$");

        static readonly Regex PhotoChoice = new Regex(@"^我(?:今天)?拍了(?<a>[\p{L}]{1,8}?)(?:和|跟)(?<b>[\p{L}]{1,8}?)两组照片[，,。 ]*(?:你)?(?:更)?想(?:先)?看哪(?:一)?组[？?。]?$");
        static bool Has(string s, params string[] terms) { return terms.Any(s.Contains); }
        internal static string Scene(string s)
        {
            if (s.StartsWith("她说") || s.StartsWith("他说") || s.Contains("“") || s.Contains("如果")) return null;
            if (Has(s,"面试结束了","我面完了","我面试完了","面试取消了")) return "interview-closed";
            if (Has(s,"我明天要面试","我明天有面试","我明天去面试","我明天有个面试")) return "interview-plan";
            if (Has(s, "以后先听我说", "以后先别给建议", "以后先别分析")) return "listen-always";
            if (Has(s, "以后可以给建议", "以后可以直接给建议")) return "advice";
            if (Has(s, "今天先听我说", "先听我说", "今天别分析", "今天先别分析", "今天别给建议")) return "listen";
            if (Has(s, "我有点难过", "我今天很难过", "我有点低落", "我很难过")) return "concern";
            if (Has(s, "对不起，刚才", "我们和好吧", "刚才是我误会你了")) return "repair";
            if (Has(s, "你误会我了", "你没听懂我的意思", "你又误会了")) return "misunderstood";
            if (Has(s, "谢谢你陪我", "谢谢你听我说", "很高兴认识你", "跟你聊天很开心")) return "warm";
            if (Has(s, "我拍到了", "我做到了", "我终于完成了", "我们成功了")) return "celebrate";
            return null;
        }
        internal static string Invitation(string text)
        {
            var m = Invite.Match(text.Trim());
            if (!m.Success) return null;
            var name = m.Groups["topic"].Value.Trim();
            return name.Length < 2 || Has(name,"不要","别再","不想") ? null : name;
        }
        internal static string ForgetBranch(Message user, List<Message> history)
        {
            if(!ScopePolicy.IsCompanion(user))return null;

            if (!user.Text.StartsWith(Forget, StringComparison.Ordinal)) return null;
            string name = user.Text.Substring(Forget.Length).Trim();
            bool found = false;
            for (int i = 0; i < history.Count; i++)
                if (history[i].Branch == name)
                {
                    var cleared = history[i].WithoutBranch();
                    cleared.PhotoReason = cleared.PhotoTurn = null;
                    cleared.WishQuote = cleared.WishState = cleared.WishTopic = cleared.WishFocus = null;
                    cleared.WishAsked = null;
                    history[i] = cleared;
                    foreach(var evidence in history.Where(m=>m.OwnChoice!=null && m.OwnChoice.SourceId==cleared.MessageId).ToList())
                        OwnTaste.Revoke(history,evidence.OwnChoice.Id);
                    found = true;
                }
            if (found) user.ResetsModelContext = true;
            return found ? "好，这条枝和它在近况里的依据都移除了。" : "没有找到这个名字的枝条。";
        }
        internal static void Record(Message user, string answer)
        {
            if(!ScopePolicy.IsCompanion(user))return ;

            var choice = PhotoChoice.Match(user.Text);
            if (choice.Success)
            {
                string a = choice.Groups["a"].Value, b = choice.Groups["b"].Value;
                bool pickedA = Has(answer,"先看" + a,"更喜欢" + a,"更想看" + a);
                bool pickedB = Has(answer,"先看" + b,"更喜欢" + b,"更想看" + b);
                if (pickedA != pickedB) user.Branch = (pickedA ? a : b) + "摄影";
                return;
            }
            var topic = Invitation(user.Text);
            if (topic != null && answer.Contains(topic) && Has(answer,"想","好呀","愿意","一起","感兴趣") &&
                !Has(answer,"不想","不太想","不愿意","没兴趣","不感兴趣","不喜欢","算了","下次吧"))
                user.Branch = topic;
        }
        static int Impact(string scene)
        {
            switch (scene)
            {
                case "warm": case "celebrate": case "repair": return 2;
                case "misunderstood": return -2;
                case "concern": return -1;
                default: return 0;
            }
        }
        static double Fade(DateTime from, DateTime to, double hours)
        {
            return Math.Pow(0.5, Math.Max(0, (to-from).TotalHours)/hours);
        }
        internal static bool GlobalStyle(Message row)
        {
            return (row.Scene == "listen-always" || row.Scene == "advice") && DialogueLearning.Style(row.Text) == null;
        }
        public static CharacterState Build(List<Message> history, DateTime now)
        {
            history=ScopePolicy.Companion(history);

            var state = new CharacterState();
            state.OwnTastes=OwnTaste.Build(history,now);
            var events = history.Where(m => m.Mine && m.When<=now && (!m.ContextBlocked || m.Scene=="forgotten") && (m.Scene != null || m.Branch != null)).ToList();
            double mood = 6;
            DateTime last = events.Count == 0 ? now : events[0].When;
            foreach (var row in events)
            {
                mood = Math.Max(1, Math.Min(10, 6 + (mood-6)*Fade(last,row.When,8) + Impact(row.Scene)));
                last = row.When;
            }
            state.Mood = (int)Math.Round(Math.Max(1,Math.Min(10,6+(mood-6)*Fade(last,now,8)+Agency.MoodEffect(history,now))),MidpointRounding.AwayFromZero);
            state.Branches = new List<GrowthBranch>();
            foreach (var group in events.Where(m => m.Branch != null).GroupBy(m => m.Branch))
            {
                var rows = new List<Message>();
                var dates = new HashSet<DateTime>();
                foreach (var source in group)
                {
                    if (rows.Count > 0 && (source.When - rows[rows.Count-1].When).TotalDays >= (dates.Count >= 3 ? 180 : 60))
                    {
                        rows.Clear();
                        dates.Clear();
                    }
                    rows.Add(source);
                    dates.Add(source.When.ToLocalTime().Date);
                }
                int days = dates.Count;
                double age = (now-rows.Last().When).TotalDays;
                if (age >= (days >= 3 ? 180 : 60)) continue;
                state.Branches.Add(new GrowthBranch { Name = group.Key, Sources = rows,
                    Stage = age >= 21 ? "休眠" : days >= 3 ? "成枝" : days == 2 ? "生长中" : "新芽" });
            }
            state.Branches = state.Branches.OrderByDescending(b => b.Sources.Last().When).ToList();
            var preference = events.LastOrDefault(GlobalStyle);
            state.ImpressionSource=preference;
            state.Impression = preference == null ? "我还在了解你喜欢怎样被陪伴。" :
                preference.Scene == "advice" ? "你说过，我可以直接给建议。" : "你说过，希望我先听你说。";
            var tension = events.LastOrDefault(m => m.Scene == "misunderstood" || m.Scene == "repair");
            if(tension!=null){
                state.RelationshipSources=new List<Message>();
                var misunderstanding=tension.Scene=="repair"?events.TakeWhile(m=>m!=tension).LastOrDefault(m=>m.Scene=="misunderstood"):null;
                if(misunderstanding!=null)state.RelationshipSources.Add(misunderstanding);
                state.RelationshipSources.Add(tension);
                state.Relationship=tension.Scene=="misunderstood"?"上次有个误会，我想先听清楚你的意思。":
                    misunderstanding!=null?"我们谈开过一次误会。":"你表达过想和好的心意，我记得。";
            }else{
                state.RelationshipSources=events.Where(m=>m.Branch!=null || m.Scene=="warm")
                    .GroupBy(m=>m.When.ToLocalTime().Date).Select(g=>g.Last()).Reverse().Take(2).Reverse().ToList();
                state.Relationship=state.RelationshipSources.Count==2?"我们已经有了跨天延续的交流。":
                    state.RelationshipSources.Count==1?"我们开始有了共同的经历。":"我还在熟悉我们相处的节奏。";
            }
            var recent = events.LastOrDefault(m => (now-m.When).TotalHours < 12);
            state.Thought = "现在挺安静的。我想听听你今天遇见了什么。";
            state.Wish = "暂时没有急着做的事。";
            if (recent != null)
            {
                if (recent.Branch != null) { state.Thought = "刚才一起聊到" + recent.Branch + "，我对它还有点好奇。"; state.Wish = "下次再一起探索" + recent.Branch + "。"; }
                else if ((recent.Scene != "listen-always" && recent.Scene != "advice") || GlobalStyle(recent)) switch (recent.Scene)
                {
                    case "interview-plan":
                        var scheduled=recent.When.ToLocalTime().Date.AddDays(1);
                        state.Thought = scheduled==now.ToLocalTime().Date ? "今天是你提过的面试日，我想听你有空时聊聊。" :
                            "你说面试在"+scheduled.ToString("M月d日")+"，我想记着这件事。";
                        break;
                    case "interview-closed": state.Thought = "面试这件事有了下文，听你想不想聊吧。"; break;
                    case "warm": state.Thought = "听你这么说，我也觉得我们近了一点。"; break;
                    case "celebrate": state.Thought = "你终于做到了，我也跟着高兴。"; state.Wish = "想听你讲讲做到的那一刻。"; break;
                    case "concern": state.Thought = "我有点挂念你。先听你说说吧。"; state.Wish = "陪你把想说的话说完。"; break;
                    case "misunderstood": state.Thought = "我好像没听明白，想重新听你说一次。"; state.Wish = "弄清刚才的误会。"; break;
                    case "repair": state.Thought = "刚才那件事能说开，我轻松了一些。"; break;
                    case "listen": case "listen-always": state.Thought = "先把想给的建议放一放，好好听你说。"; break;
                    case "advice": state.Thought = "你愿意听我的看法，我想认真一点说。"; break;
                }
            }
            var interview = events.LastOrDefault(m => m.Scene == "interview-plan" || m.Scene == "interview-closed");
            if (interview != null && interview.Scene == "interview-plan" && now < interview.When.AddDays(3))
                state.Wish = "惦记着你的面试，等你想聊时听听后续。";
            var ongoingWish=CompanionWishes.Records(history).LastOrDefault(m=>{
                var status=CompanionWishes.State(m,now);
                return status=="open" || status=="asked" || status=="paused";
            });
            if (ongoingWish!=null)
                state.Wish=CompanionWishes.Title(ongoingWish)+" · "+CompanionWishes.Label(CompanionWishes.State(ongoingWish,now));
            return state;
        }
        internal string Context(PersonaCard card, string text)
        {
            string branch = string.Join("、", Branches.Where(b => b.Stage != "休眠" && (text.Contains(b.Name) || Has(text,"你喜欢什么","你对什么感兴趣","你有什么爱好"))).Take(3).Select(b => b.Name));
            return "\n角色设定（身份、性格、自我认知、口癖、兴趣）：" + string.Join("；",new[]{card.Identity,card.Nature,card.Self,card.Voice,card.Interests}) +
                "\n心情指数 " + Mood + "/10。相处印象：" + Impression + Relationship +
                (Has(text,"你在想什么","你想做什么","你的心情","面试") ? "\n心声：" + Thought + " 想做的事：" + Wish : "") +
                (branch.Length == 0 ? "" : "\n共同培养的兴趣：" + branch) + "。结合本轮自然回应，口癖酌情使用。";
        }
        internal string Local(string text, PersonaCard card)
        {
            if (SemanticLearning.PermitsDisagreement(text))return "好，有不同看法时我会说出来，也想听听你的理由。";
            if (Regex.IsMatch(text,@"^(?:我)?不希望你(?:再)?(?:这样|这么)做[。！!]?$"))return "好，这个做法我先停下。";
            var choice = PhotoChoice.Match(text);
            if (choice.Success)
            {
                string a = choice.Groups["a"].Value, b = choice.Groups["b"].Value;
                var familiar = Branches.FirstOrDefault(x => x.Stage != "休眠" && (x.Name == a+"摄影" || x.Name == b+"摄影"));
                string taste = card.Interests + card.Self;
                string pick = familiar != null ? familiar.Name.Substring(0,familiar.Name.Length-2) :
                    b.Any(c=>taste.IndexOf(c)>=0) && !a.Any(c=>taste.IndexOf(c)>=0) ? b : a;
                return "我想先看" + pick + "那组。挑一张你也想多看一眼的给我吧。";
            }
            string topic = Invitation(text);
            if (topic != null && Has(topic,"摄影","照片","光影") && Has(card.Interests,"光","摄影","观察","雨"))
                return "好呀，聊" + topic + "的时候，我想先看看光落在哪里。你第一眼看到了什么？";
            if (topic != null && Has(topic,"音乐","钢琴","爵士","乐曲") && Has(card.Interests,"音乐","乐器","旋律","雨声"))
                return "聊" + topic + "的话，我想先听一听节奏变化的地方。你会先留意什么？";
            if (topic != null) return "好呀，我想和你一起探索" + topic + "。你最想从哪一点开始？";
            if (Has(text,"你是谁","介绍一下自己")) return card.Identity + "。" + card.Self + "。";
            if (Has(text,"你是什么性格")) return card.Nature + "。";
            if (Has(text,"你在想什么")) return Thought;
            if (Has(text,"你想做什么")) return Wish;
            if (Has(text,"你觉得我是","你怎么看我")) return Impression + Relationship;
            if (Has(text,"你有什么口癖")) return card.Voice;
            if (Has(text,"你喜欢什么","你对什么感兴趣"))
                return "我原本喜欢" + card.Interests + "。" + string.Join("",Branches.Where(b=>b.Stage!="休眠").Take(2).Select(b=>"最近也对"+b.Name+"有点好奇。"));
            if (Scene(text) == "misunderstood") return "刚才是哪一点我听岔了？我想听你重新说。";
            if (Has(text,"给你看看","想跟你说件事") && Impression.Contains("先听")) return "我在听。你慢慢讲。";
            return null;
        }
    }
}
