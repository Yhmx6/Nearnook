using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    internal static class EverydayClues
    {
        // Exact wording still works outside this vocabulary. These groups connect a
        // subject to everyday paraphrases that may not share two Chinese characters.
        sealed class Clue
        {
            internal readonly Regex Terms;
            internal readonly string Family;
            internal readonly int Weight;

            internal Clue(string terms, int weight, string family = null)
            {
                Terms = new Regex(terms);
                Family = family;
                Weight = weight;
            }
        }

        static readonly Clue[] Clues = {
            new Clue("桥拱|拱桥|桥洞|桥面|石桥|小桥|桥边|桥下|桥墩|(?:那座|这座)桥|桥那张", 20, "drawing"),
            new Clue("圆窗|窗框|窗棂|窗沿|窗边|窗台|那扇窗|窗户", 20, "drawing"),
            new Clue("弧度|弧形|弧线|拱线|曲线|圆弧|桥拱|拱桥|圆窗", 5),
            new Clue("画稿|速写|草图|素描|线稿|画纸|画板|画本|画笔|画到|没画完|画了一半|画那|桥那张|画的事|画画|画法|落笔|铅笔|软铅|线条|桥拱|圆窗", 5),
            new Clue("台灯|桌灯|床头灯|小灯|灯座|灯罩|灯的底座|那盏灯", 20, "repair"),
            new Clue("自行车|单车|车链|链条|变速器|车把|脚踏板|脚踏车", 20, "repair"),
            new Clue("抽屉|滑轨|导轨|屉子", 20, "repair"),
            new Clue("柜门|橱门|门铰链|合页|铰链", 20, "repair"),
            new Clue("螺丝(?:钉|刀)?|螺钉|起子|批头|螺纹|十字槽|那颗|那枚|拧不|滑丝", 6),
            new Clue("南瓜(?:浓)?汤|南瓜羹|南瓜泥", 20, "food"),
            new Clue("面包|吐司|面团|发酵|揉面", 20, "food"),
            new Clue("煎饼|薄饼|面糊|摊饼", 20, "food"),
            new Clue("炖汤|熬汤|浓汤|煲汤|汤底|南瓜汤|南瓜羹|那锅|锅里|挂勺|火候|勾芡|收汁", 5)
        };

        static readonly Regex OtherScope = new Regex(
            "照片|相片|图片|相册|镜头|摄影|拍摄|读书|阅读|读到哪|小说里|书中|剧情|扮演|台词|设定|舞台剧|日记");
        static readonly Regex NotPersonal = new Regex(
            "[「『“\"]|(?:朋友|同事|同学|邻居|网友|别人|家人|室友)[昨天今午晚早上下个的也那正还在男女位]{0,5}(?:说|讲|告诉|画|修|做|练|煮|试|没)|他说|她说|他告诉我|她告诉我|并非我|不是我(?:在|的|画|做|修)|听说|听.{0,6}说|转述|假[如设]|要是|如果|想象|梦见|梦到|举个例|打个比方|比如说|比方说|故事里");
        static readonly Regex Private = new Regex(
            "保密|隐私|私密|私下|不留痕|别留底|(?:别|不要|不用|不许|不想让你).{0,6}(?:记(?:住|录|下|进|这)|存(?:下|档)|写进|写下)|当我没说");
        static readonly Regex ThirdPartySubject = new Regex(
            "(?:^|[，,。；;])(?:今天|昨天|昨晚|这几天|刚才|刚刚)?(?:我(?:的)?)?(?:朋友|同事|同学|邻居|网友|别人|室友|同桌|同伴|表哥|表姐|弟弟|妹妹|哥们|老板|(?:他|她)(?!们?的意思))");
        static readonly Regex JoinedIn = new Regex(
            "我(?:也|在|刚刚|正|帮忙|接手|自己|亲手|和|给|替|帮|负责|开始|一起|继续|试着)*(?:修|拆|装|调|画|练|做|弄|缝|洗|编|改|试|煮|熬)");
        static readonly Regex Future = new Regex("准备(?:明天|下周|过几天)|(?:打算|计划|想要|等有空|改天想|明天想|准备要|准备去).{0,18}(?:画|试|做|修|练|买|开始|煮|研究)|(?:明天|下周|下个月).{0,4}(?:要去|会去|才开始)");
        static readonly Regex Effort = new Regex(
            "修理|拆|装|调|画|练|织|缝|改|试|磨|打磨|煮|熬|揉|拼|焊|刻|撰写|做|编|栽|重来|返工|拧|剪|裁|涂|改稿|翻译|校对|弄到一半|收工|剩最后|还差最后|停笔|收笔|合上|接着弄|做到这");
        static readonly Regex Work = new Regex(
            "没(?:有)?(?:能|弄|画|修|装|调|煮|做|写|缝|学|练)?(?:好|完|顺|稳|透|懂|匀|到位)|做不来|不(?:太|大|够)?(?:顺(?:手)?|对劲|稳|均匀|滑顺|挂勺)|不肯(?:动|转)|" +
            "还(?:差|剩|卡|欠|没)|还在(?:修|拆|装|调|画|练|做|弄|缝|编|改|试|煮|熬|学|处理)|做到一半|画到一半|弄到一半|只.{0,6}一半|半截|卡(?:在|了|住|着)|搁(?:下|着)|先.{0,12}(?:收工|放下|放一放|合上|放着|搁下|停一停|歇歇|歇会|收起来|做到这)|" +
            "再(?:调|试|磨|想|改)|(?:擦|改|拆|试|修|练|磨|调|画|熬|煮|拧|揉|返工)(?:过|了)?(?:[两三四五六七八九几好多0-9]+)(?:次|回|遍|趟)|" +
            "怎么.{0,8}(?:不|也)|(?:拧|卸|拆|磨|揉|画|扣|拽|转|扳|装|调|对|贴|塞|拔|挂|合)不(?:动|下|开|进|上|准|牢|齐|紧|匀|平|住|到|起来)|滑丝|漏水|松动|松了|打滑|(?:老是|总是|老)(?:卡|松|偏|歪|不准|调不好)|" +
            "太(?:稀|稠|厚|薄|咸|淡|硬|软|紧|松)|稀了|稠了|起疙瘩|糊底|晃(?:来晃去|得|动)|歪(?:了|着)|总.{0,4}(?:偏|歪|糊|松|错|散)|画到这|就.{0,3}(?:到这儿|到这里|收工)|明天再(?:接着|继续|弄|画|试|调|磨|改|修)");
        static readonly Regex Completion = new Regex(
            "(?:完工|收工交差|完成|搞定|弄完|弄好|做好|做完|修好|修完|装好|换好|画完|缝好|写完|练完|做成|解决|装完|煮好|熬好|交稿|交卷|交差|定稿|提交|收尾)(?:了|啦|咯|喽|完毕|成功)|" +
            "交(?:上去|出去|上)了|交了(?=$|[，,。.!！]|稿|卷|作业|申请|图纸|作品|报告|成品|材料)|大功告成|全部完工|已经交稿");
        static readonly Regex Unfinished = new Regex(
            "(?:尚未|还没(?:有)?|没有|没(?:有)?能|并未|没|谈不上|差点|差些|快要|就快|快|以为|准备|打算|想|如果|要是|[别未]).{0,4}$");
        static readonly Regex Reference = new Regex(
            "昨天|昨晚|前天|上回|上次|刚才|之前|先前|头天|前两天|前几天|前阵子|那(?:个|件|张|段|幅|座|扇|盏|架|辆|台|处|边|块|只|把|颗|枚|条|锅|道|次|部分)|原先|你还记得|我说的|我指的是|接着上|后来|这回|这次");
        static readonly Regex Update = new Regex(
            "改|换|试|重新|重来|进展|进度|后来|接着|好多了|顺(?:多|一些|点|了)|搞懂|好些|好了|好一点|稳了|顺手|顺眼|不再|不晃|不漏|动了|挂勺|终于|总算|这回|有(?:点)?眉目|成了|原来|还是|到底|怎么样|接上|记得|说到哪|卡在|卡住|到一半|有变化|有动静|搞清|解决|弄好|修好|画完|做完|交了|交稿");
        static readonly Regex Generic = new Regex(
            "还记不记得|记不记得|你还记得|还记得|记得|说的那个|说的那件|那件事情|那件事|这件事|那个事情|这个事情|那回事|怎么回事|卡住的地方|卡住的部分|画到一半|做到一半|到一半|" +
            "好像|似乎|应该|总算|终于|好一点|好了些|好多了|好些了|顺了点|我这边|你知道|想起来了|有点进展|有了进展|有进展|有眉目|有动静|有结果|怎么样|怎么了|接着说|继续说|" +
            "后来|昨天|昨晚|前天|之前|以前|那天|先前|原先|原来|上次|上回|前两天|前几天|今天|这次|这回|现在|今晚|明天|那个|这个|那件|这件|那张|那段|那部分|这部分|一半|有点|一点|" +
            "东西|地方|事情|问题|部分|进展|进度|做到|卡住|顺了|卡在|有谱|顺利|琢磨|消息|目前|没完|后续|情况|想说|聊到|说过|试过|换个办法|换了个办法|换了种办法|一下|解决|做完|修好|画完|试了几次|" +
            "接着(?:做|弄|干|试)?|继续(?:做|弄|干|试)?|没完成|没弄完|没搞定|弄到一半|做到一半|被卡住|有着落|[两三四五六七八九几0-9]+(?:遍|回|次)|" +
            "[我你他她它这那的了呢呀啊嘛嗯吗吧么着也又在是有还先正再可说提问试把给得很都和就真才]");
        static readonly Regex Words = new Regex("[\u4e00-\u9fff]+|[a-z0-9]+");
        // A classifier in a pointing expression can survive a change of nouns:
        // “那一盆” and “支起来的那盆” refer more precisely than “那个”.
        static readonly Regex Classifier = new Regex(@"(?:[这那](?:一)?|第?[一两二三四五六七八九十几\d]+)(?<unit>小节|[行列页格层盆盏扇卷盘圈筐串束套排颗枚截幅把罐株棵双顶根处块条张只件台段])");
        static readonly Regex Position = new Regex(@"(?:(?<side>左上|左下|右上|右下|上|下|左|右)(?:边|侧|面)?(?:的)?(?:那[个一]?)?|(?:这|那)(?:一|个)?)(?<part>角|端|侧|边|头|面|层|孔|格|缝|槽)");
        static readonly Regex InProgress = new Regex(@"到(?:一半|半截)|弄了一半|弄到半截|一[^，。！？]{1,6}就[^，。！？]{1,6}|还[^，。！？]{1,6}着|(?:总|老)(?:是)?[^，。！？]{1,6}(?:不|偏|错)|没(?:能|法)|还没|不(?:进去|出去|起来|出来|下来|上去|上|齐|牢|通|住)|(?:先|暂时)(?:放着|搁着|停在|放一边)");
        static readonly Regex PersonalAction = new Regex(@"我(?:自己|刚刚|刚才|只好|先|还|正在|得|把|拿|用|给|又|反复|试着|已经)|(?:先|只好)(?:把|拿|用)|到一半|到半截");

        internal static bool PointsBack(string text)
        {
            return Regex.IsMatch(text,@"(?:昨[天晚儿]|前天|上[次回]|之前|先前|前两天|前几天|那天|刚才).{0,26}(?:[那这]|的|卡|提过|说过|进展|到哪)|(?:昨天|前天|之前).{1,12}[，,].{0,8}(?:这次|今天|现在)|上回|上次|那件事|先前说");
        }

        internal static bool Excluded(string text)
        {
            return string.IsNullOrWhiteSpace(text) || text.Length > 480 ||
                OtherScope.IsMatch(text) || Private.IsMatch(text) || NotPersonal.IsMatch(text) ||
                ThirdPartySubject.IsMatch(text) && !JoinedIn.IsMatch(text);
        }

        internal static bool Finished(string text)
        {
            if (string.IsNullOrEmpty(text) || Regex.IsMatch(text, @"[？?]|(?:其实|后来发现|原来|结果)(?:还|根本)?(?:没|未)")) return false;
            foreach (Match match in Completion.Matches(text)) {
                string before = text.Substring(Math.Max(0, match.Index - 12), Math.Min(12, match.Index));
                if (!Unfinished.IsMatch(before) && !Regex.IsMatch(text.Substring(match.Index + match.Length), @"^(?:吗|没有|没|[？?])"))
                    return true;
            }
            return false;
        }

        internal static bool IsOpening(string text)
        {
            if (Excluded(text) || Finished(text) || Future.IsMatch(text) || Regex.IsMatch(text, "[？?]|^(?:你|要不要|能不能|看看|提醒我|帮我)"))
                return false;
            // An obstacle and repeated hands-on work may be reported in either order.
            bool repeated=Regex.IsMatch(text,@"(?:反复|(?:好?几|[两三四五六七八九十\d]+)(?:次|遍|回|趟))");
            bool repeatedDifficulty=repeated && Regex.IsMatch(text,@"仍然|还是|老是|总会|仍旧|依然|总是");
            bool remaining=Regex.IsMatch(text,@"还(?:缺|空着|漏着|剩下)|只差|仍(?:有|缺).{1,8}(?:没|未)");
            bool timeSpent=Regex.IsMatch(text,@"(?:我|只好|先|又)[^，。！？]{1,12}(?:了半天|了好一会|了好久|了几遍|了好几次)");
            if (!Work.IsMatch(text) && !InProgress.IsMatch(text) && !repeatedDifficulty && !remaining) return false;
            return Clues.Any(c => c.Terms.IsMatch(text)) || (Effort.IsMatch(text) || PersonalAction.IsMatch(text) || timeSpent) &&
                Words.Matches(Generic.Replace(Work.Replace(text, " "), " ")).Cast<Match>().Any(m => m.Length >= 2);
        }

        internal static bool Continuation(string text)
        {
            if (Excluded(text) || Future.IsMatch(text)) return false;
            bool progress = Update.IsMatch(text) || Finished(text) ||
                PointsBack(text) && Regex.IsMatch(text,@"(?:我把|已经|仍然|还是|仍旧|了一|了些|了点|了两|了三|了个|起来了|了[，。！!]|了$)");
            if (Reference.IsMatch(text))
                return progress || Regex.IsMatch(text, @"[？?]|怎么样|还记得|记得吗|我指|我说的是");
            return progress && (Regex.IsMatch(text, "总算|终于|又(?:换|试|调|修)|重新|接着|这下") ||
                Regex.IsMatch(text, "换了.{0,16}(?:顺|好多了|能动|有用|不晃|挂勺)"));
        }

        internal static bool IsBroad(string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            if (Clues.Any(c => c.Terms.IsMatch(query))) return false;
            return !Words.Matches(Generic.Replace(query.ToLowerInvariant(), " ")).Cast<Match>().Any(m => m.Length >= 2);
        }

        internal static HashSet<string> Grams(string value)
        {
            var result = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match part in Words.Matches(Generic.Replace(value.ToLowerInvariant(), " "))) {
                string word = part.Value;
                if (word.Length < 2) continue;
                if (word[0] < 128) { result.Add(word); continue; }
                for (int size = 2; size <= Math.Min(5, word.Length); size++)
                    for (int start = 0; start + size <= word.Length; start++)
                        result.Add(word.Substring(start, size));
            }
            return result;
        }

        internal static string Referent(string query)
        {
            var named=Regex.Replace(query.Trim(),@"^(?:我(?:刚刚|刚才|刚|上回|上次)?(?:说错了|记错了|说反了)|更正一下)[，,。 ]*","");
            return Regex.Split(named,@"[，,。！？?]|其实|实际上")[0].Trim();
        }

        internal static bool NamedProgress(string text)
        {
            int split=text.IndexOfAny(new[]{'，',',','。'});
            if(split<1 || Future.IsMatch(text) || Regex.IsMatch(text,@"[？?]|能不能|可不可以|要不要|(?:打算|准备|计划|想要)"))return false;
            string progress=text.Substring(split+1).Trim();
            return Regex.IsMatch(text.Substring(0,split),@"[这那]|的") &&
                Regex.IsMatch(progress,@"^(?:我|这回|这次|今天|现在|刚刚|刚才|刚|已经|还|终于|总算)") &&
                Regex.IsMatch(progress,@"[了着]|换成|改成|只剩|还差");
        }

        // A new named owner/location can distinguish two otherwise identical things.
        // Only use this as a veto on merging two independently eligible openings.
        internal static bool DifferentQualifier(string heading,string oldText)
        {
            var mentioned=Regex.Match(heading,@"(?<place>[\p{IsCJKUnifiedIdeographs}]{2,10})的(?<object>[\p{IsCJKUnifiedIdeographs}]{2})");
            if(!mentioned.Success || PointsBack(heading))return false;
            string place=Regex.Split(mentioned.Groups["place"].Value,@"我|又|试了|试试|看了|弄了|看看|拿了|刚才").Last().Trim();
            if(place.Length<2 || Regex.IsMatch(place,@"[这那]|之前|昨天|上次"))return false;
            string noun=mentioned.Groups["object"].Value;
            if(!oldText.Contains("的"+noun))return false;
            return !oldText.Contains(place) && !oldText.Contains(place.Substring(place.Length-2));
        }

        internal static int MatchScore(string query, string source)
        {
            if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(source)) return 0;
            var correction = Regex.Match(query, @"(?:我指的|我说的|其实)?不是[^，,。！？?!]{1,32}[，,]?\s*(?:而是|是|我指的是)(?<positive>[^，,。！？?!]+)");
            if (correction.Success) query = correction.Groups["positive"].Value;
            int strongest = 0;
            foreach (Clue clue in Clues) {
                if (!clue.Terms.IsMatch(query)) continue;
                if (clue.Terms.IsMatch(source)) strongest = Math.Max(strongest, clue.Weight);
                else if (clue.Family != null && Clues.Any(c => c != clue && c.Family == clue.Family &&
                    c.Terms.IsMatch(source) && !c.Terms.IsMatch(query))) return 0;
            }
            var overlaps = Grams(query);
            overlaps.IntersectWith(Grams(source));
            var units=Classifier.Matches(source).Cast<Match>().Select(m=>m.Groups["unit"].Value);
            var shared=Classifier.Matches(query).Cast<Match>().Select(m=>m.Groups["unit"].Value).Intersect(units);
            if(shared.Any())strongest=Math.Max(strongest,shared.Any(u=>"张件只条处块段台".Contains(u))?2:8);
            var parts=Position.Matches(source).Cast<Match>().ToLookup(m=>m.Groups["part"].Value);
            foreach(Match point in Position.Matches(query)){
                var pool=parts[point.Groups["part"].Value].ToList();
                if(pool.Count==0)continue;
                string side=point.Groups["side"].Value;
                if(side.Length>0 && pool.All(m=>m.Groups["side"].Success && !m.Groups["side"].Value.Contains(side)))return 0;
                strongest=Math.Max(strongest,side.Length>0?12:6);
            }
            int longest = overlaps.Select(s => s.Length).DefaultIfEmpty(0).Max();
            // Related activities share vocabulary such as “画” or “起子”.
            // An exact object name or a longer shared detail outranks a shared tool.
            if (longest >= 3) return Math.Max(strongest, 12 + Math.Min(8, longest));
            return Math.Max(strongest, longest == 2 ? 7 : 0);
        }

        internal static string Subject(string source)
        {
            if (string.IsNullOrWhiteSpace(source)) return null;
            foreach (Clue clue in Clues.Where(c => c.Family != null)) {
                var match = clue.Terms.Match(source);
                if (match.Success) return match.Value;
            }
            return null;
        }
    }
}
