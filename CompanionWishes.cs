using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    // The source turn owns the wish. ChatWindow commits its state with the reply.
    internal static class CompanionWishes
    {
        const string Photo = "摄影", Music = "音乐";
        static readonly Regex Plan = new Regex(@"^(?:(?:我(?:们|俩)?|咱们)(?:打算|计划|准备|想|要)?(?:明天|后天|周末|下次)|(?:明天|后天|周末|下次)我(?:们)?)(?:想要|打算|计划|准备|想|要|去|一起|再|试着|会)*(?<work>拍(?:摄|照)?|录(?:制)?|练(?:习)?|弹|合奏|听一场)(?<object>[\p{L}\d·《》 ]{0,32})[。！!]?$");
        static readonly Regex Invite = new Regex(@"^(?:我(?:今天)?(?:回来了[，,。 ]*|有空了[，,。 ]*)?|咱们|我们|今天|现在)?(?:今天|现在|来|想|一起|再|继续|接着|想要|可以|有空)*(?:聊聊|聊一下|聊一聊|聊|说说)(?:上次的|之前的|那次的|我的|我拍的|我录的)?(?:摄影|拍照|照片|雾景|山雾|音乐|录音|钢琴|爵士|那首曲子)(?:吧|了)?[。！!？?]?$");
        static bool Has(string text, params string[] words) { return words.Any(text.Contains); }
        static string Topic(string text)
        {
            bool photo = Has(text,"摄影","拍照","照片","拍雾","雾景","山雾","拍山","拍摄","相机","拍完");
            bool music = Has(text,"音乐","爵士","钢琴","曲子","首歌","琴曲","录音","合奏","练琴","弹琴");
            return photo == music ? null : photo ? Photo : Music;
        }
        static DateTime Eligible(Message source)
        {
            var day=source.When.ToLocalTime().Date;
            if (source.WishQuote != null) return day.AddDays(1);
            if (source.Text.Contains("后天")) return day.AddDays(2);
            if (source.Text.Contains("周末"))
                return day.AddDays(Math.Max(1,((int)DayOfWeek.Saturday-(int)day.DayOfWeek+7)%7));
            return day.AddDays(1);
        }
        internal static string State(Message source, DateTime now)
        {
            if (source.WishState=="done" || source.WishState=="cancelled") return source.WishState;
            return now.ToLocalTime().Date >= Eligible(source).AddDays(7) ? "expired" : source.WishState;
        }
        internal static string Window(Message source)
        {
            var first=Eligible(source);
            return first.ToString("M月d日")+" 至 "+first.AddDays(6).ToString("M月d日");
        }
        internal static string Label(string state)
        {
            switch(state) {
                case "open": return "等合适的话题";
                case "asked": return "已问过，等你回应";
                case "paused": return "已暂停";
                case "done": return "已结束";
                case "cancelled": return "已取消";
                default: return "已到期";
            }
        }
        internal static string Title(Message source)
        {
            if (source.WishQuote != null) return source.WishQuote;
            if (source.Branch!=null) return source.WishTopic==Photo ? "想和你再聊一次照片里的光" : "想再一起听听节奏的变化";
            return source.WishTopic==Photo ? "想看看你最后选中的那一张" : "想听听你最有感觉的那一段";
        }
        internal static void RecordShared(Message user,string answer,List<Message> rows,PersonaCard card)
        {
            if(!ScopePolicy.IsCompanion(user))return ;

            if (user.Branch==null || CharacterState.Invitation(user.Text)==null || FollowUps.Quiet(rows)) return;
            string topic=Topic(user.Branch);
            if (topic==null || Active(rows,topic,user.When)!=null || !Interested(topic,card,rows,user.When)) return;
            if (!answer.Contains("我想") || !(topic==Photo ? Has(answer,"光","画面","构图") : Has(answer,"旋律","节奏","音色"))) return;
            user.WishTopic=user.WishFocus=topic;
            user.WishState="open";
        }
        // Keep a sentence from the public reply. A question, a quoted line or a suggestion for the user is not evidence of her intent.
        static readonly Regex OwnWish = new Regex(@"^(?:嗯[，,、 ]*|说起来[，, ]*|其实[，, ]*)?(?<quote>(?<subject>我(?:自己)?)?(?:一直想|最近想|还是想|想要|想|打算)(?<action>[^。！？!?；;\r\n]{2,96}))(?:[。！!]|$)");
        static readonly Regex ConcreteAction = new Regex(@"整理|收拾|布置|画一|画幅|画张|写一|写首|写封|读一|重读|看完|翻(?:一|翻|看|画册|书|杂志)|拍一|拍下|学会|学一|练一|练习|弹一|录一|做一|种一|剪一|散步|泡一|泡茶|听雨|收集|试做|逛一|逛逛");
        internal static string Key(Message source) { return source.WishQuote == null ? source.WishTopic : "自述·" + source.WishQuote; }

        internal static void RecordPersonal(Message user,string answer,List<Message> rows)
        {
            if(!ScopePolicy.IsCompanion(user))return ;

            if (user.WishTopic != null || string.IsNullOrWhiteSpace(answer)) return;
            if (Has(user.Text,"复述","照着说","原样","翻译","写台词","替我说","造句","假设","假如","如果你","模仿","编一句","角色扮演")) return;
            var match=OwnWish.Match(answer.Trim());
            if (!match.Success || (!match.Groups["subject"].Success && !AsksHerWish(user.Text))) return;
            string action=match.Groups["action"].Value;
            if (action.StartsWith("象", StringComparison.Ordinal) || Has(action,"你","帮我","替我","也说不准","还没决定","建议","知道","问问","是不是","也许","避免","不想","如果","假如","的话","记得","不要","别再","“","”","「","」","：","为什么","要不要","然后呢")) return;
            if (!ConcreteAction.IsMatch(action)) return;
            string quote=match.Groups["quote"].Value.Trim();
            if (Records(rows).Any(m=>m.WishQuote==quote)) return;
            if (quote.Contains("还是想") && action.Contains("那件事"))
            {
                string focus=action.Split(new[] {"那件事"},StringSplitOptions.None)[0];
                for (int i=0; i+3<=focus.Length; i++)
                {
                    string part=focus.Substring(i,3);
                    if (Records(rows).Any(m=>m.WishQuote!=null && m.WishQuote.Contains(part))) return;
                }
            }
            user.WishQuote=quote;
            user.WishTopic="她自己的心愿";
            user.WishState="open";
            user.WishFocus=Key(user);
        }

        internal static IEnumerable<Message> Records(List<Message> rows)
        {
            rows=ScopePolicy.Companion(rows);

            return rows.Where(m=>m.Mine && (m.WishTopic==Photo || m.WishTopic==Music || !string.IsNullOrEmpty(m.WishQuote)) && m.WishState!=null);
        }
        static bool IsActive(Message row, DateTime now)
        {
            string state=State(row,now); return state=="open" || state=="asked" || state=="paused";
        }
        static Message Active(List<Message> rows,string topic,DateTime now)
        {
            return Records(rows).LastOrDefault(m=>Key(m)==topic && IsActive(m,now));
        }
        static void Change(List<Message> rows,Message source,Message user,string state)
        {
            var revised=source.Copy(); revised.WishState=state;
            if(state=="asked") { revised.WishAsked=user.When; user.WishPrompted=true; }
            rows[rows.LastIndexOf(source)]=revised;
            user.WishFocus=Key(source);
        }
        internal static void SetFromConsole(List<Message> rows,Message source,string target,DateTime now)
        {
            if (!rows.Contains(source) || !IsActive(source,now)) throw new InvalidOperationException("心愿状态已变化。");
            string state=State(source,now);
            if (!(target=="done" || (target=="paused" && state!="paused") || (target=="open" && state=="paused")))
                throw new InvalidOperationException("当前状态不支持这项操作。");
            var revised=source.Copy(); revised.WishState=target;
            rows[rows.IndexOf(source)]=revised;
        }

        internal static bool HasShare(List<Message> rows, DateTime now)
        {
            return Records(rows).Any(m => (m.Branch != null || m.WishQuote != null) && State(m,now) == "open");
        }

        internal static bool Share(List<Message> rows, DateTime now)
        {
            var day = now.ToLocalTime().Date;
            if (FollowUps.Quiet(rows) || rows.Any(m => m.WishPrompted && m.When.ToLocalTime().Date == day)) return false;
            var appointment = FollowUps.Pending(rows);
            if (appointment != null && appointment.FollowUpDue.Value.ToLocalTime().Date <= day) return false;
            var experienceDays = rows.Where(m => m.Mine && m.Branch != null).GroupBy(m => m.Branch)
                .ToDictionary(g => g.Key,g => g.Select(m => m.When.ToLocalTime().Date).Distinct().Count());
            var candidates = Records(rows).Where(m => (m.Branch != null || m.WishQuote != null) && State(m,now) == "open" && Eligible(m) <= day)
                .OrderByDescending(m => !string.IsNullOrWhiteSpace(m.PhotoReason))
                .ThenByDescending(m => m.Branch==null ? 0 : experienceDays[m.Branch]).ThenByDescending(m => m.When);
            foreach (var source in candidates)
            {
                if (source != Active(rows,Key(source),now)) continue;
                int at = rows.LastIndexOf(source);
                if (at + 1 >= rows.Count || rows[at+1].Mine || rows[at+1].Proactive) continue;
                string text = "我又想起上次我们聊的「" + source.Branch + "」了。";
                if (source.WishQuote != null) text="我还惦记着上次说的这件事：「"+source.WishQuote+"」。";
                else if (!string.IsNullOrWhiteSpace(source.PhotoReason))
                    text += "那次我选照片时记下了这个理由：「" + source.PhotoReason + "」";
                else text += source.WishTopic == Photo ? "下次一起看照片，我还想看看光落在哪里。" :
                    "下次一起听，我想再留意一下节奏怎么变。";
                var message = new Message(false,text) { When = now, Proactive = true };
                Change(rows,source,message,"asked");
                rows.Add(message);
                return true;
            }
            return false;
        }

        static bool Interested(string topic,PersonaCard card,List<Message> rows,DateTime now)
        {
            string taste=card.Interests+" "+card.Self;
            if (topic==Photo ? Has(taste,"摄影","照片","雾","山景","画面","光影","雨声") : Has(taste,"音乐","曲","琴","旋律","爵士","乐器")) return true;
            return CharacterState.Build(rows,now).Branches.Any(b=>b.Stage!="休眠" && Topic(b.Name)==topic);
        }
        static string Control(string t)
        {
            string action=t.Replace("摄影","").Replace("音乐","").Replace("心愿","").Trim('，',',','：',':',' ');
            switch(action) {
                case "先放放": case "先放一放": case "这事先放放": case "这事先别聊了": case "先别问了": case "先别聊了": case "暂停": return "paused";
                case "继续": case "恢复": case "继续聊": case "接着聊吧": case "可以再问了": return "open";
                case "结束": case "结束了": case "这件事结束了": case "这事结束了": case "完成了": return "done";
                case "取消": case "不用再问了": case "别再问了": return "cancelled";
                default: return null;
            }
        }
        internal static string Respond(Message user,List<Message> rows,PersonaCard card)
        {
            if(!ScopePolicy.IsCompanion(user))return null;

            var t=user.Text.Trim().TrimEnd('。','！','!');
            if (t.Length>90) return null;
            string topic=Topic(t);
            string operation=Control(t);
            if (operation!=null)
            {
                var shared = rows.LastOrDefault();
                if (topic == null && shared != null && shared.Proactive && shared.WishPrompted)
                    topic = shared.WishFocus;
                bool named=t.Contains("心愿");
                if (topic==null && Has(t,"摄影","音乐")) return named ? "你想调整摄影还是音乐心愿？" : null;
                if (topic==null && rows.Count>=2 && rows[rows.Count-2].Mine &&
                    rows[rows.Count-2].When.ToLocalTime().Date==user.When.ToLocalTime().Date) topic=rows[rows.Count-2].WishFocus;
                if (topic==null && named)
                {
                    var active=Records(rows).Where(m=>IsActive(m,user.When)).ToList();
                    if (active.Count==1) topic=Key(active[0]);
                    else return active.Count==0 ? "现在没有待续的心愿。" : "你想调整摄影还是音乐心愿？";
                }
                var wish=Active(rows,topic,user.When);
                if (wish==null) return named ? "这项心愿已经没有待办的事了。" : null;
                if (operation=="open" && wish.WishState!="paused") return "这个心愿还在。";
                Change(rows,wish,user,operation);
                if (wish.WishQuote!=null) return operation=="paused" ? "好，这件事先放放。" : operation=="open" ? "好，我又把它记在心上了。" : "好，这件事就到这里。";
                if (operation=="paused") return "好，这个"+topic+"心愿先放放，等你想接着聊。";
                if (operation=="open") return "好，我们把"+topic+"这件事接回来。";
                return operation=="done" ? "好，这件事就到这里。我把心愿记成已结束了。" : "好，这个心愿收起来了。";
            }
            if (t.Contains("？") || t.Contains("?") || Has(t,"如果","可能","不一定","还没决定","不打算","取消","不想","没空","不去了","不拍","不录","别人","朋友要")) return null;
            var plan=Plan.Match(t);
            if (plan.Success)
            {
                string work=plan.Groups["work"].Value;
                if (work=="拍" && !Has(plan.Groups["object"].Value,"雾","山","海","雪","风景","人像","夕阳","日出","日落","星空","街景","建筑","刺猬","花","云","鸟","夜景","照片","相片","婚礼","肖像")) return null;
                topic=work.StartsWith("拍") ? Photo : topic;
                if(topic==null || Active(rows,topic,user.When)!=null || FollowUps.Quiet(rows) || !Interested(topic,card,rows,user.When)) return null;
                user.WishTopic=user.WishFocus=topic; user.WishState="open";
                return topic==Photo ? "我倒有点好奇，回来翻照片时，哪一张会让你多停一会儿。等你想分享了，我想看看你留下的那张。"
                    : "等你想分享的时候，我想听听哪一段最让你有感觉。";
            }
            if (topic==null) return null;
            var current=Active(rows,topic,user.When);
            if (current==null) return null;
            if (Regex.IsMatch(t,@"^(?:我)?(?:照片|那组照片|音乐|那首曲子|钢琴曲|那首歌)?(?:已经)?(?:拍完|录完|练完|选好|整理好)了$"))
            {
                Change(rows,current,user,"done");
                return "记得你之前提过。现在"+(topic==Photo?"照片":"这段音乐")+"有了下文，这个心愿也可以画上句号了。";
            }
            if (current.WishState!="open" || !Invite.IsMatch(t) || CharacterState.Invitation(t)!=null || FollowUps.Quiet(rows) ||
                user.When.ToLocalTime().Date<Eligible(current)) return null;
            var appointment=FollowUps.Pending(rows);
            if (appointment!=null && appointment.FollowUpDue.Value.ToLocalTime().Date==user.When.ToLocalTime().Date) return null;
            if (rows.Any(m=>m.WishPrompted && m.When.ToLocalTime().Date==user.When.ToLocalTime().Date)) return null;
            Change(rows,current,user,"asked");
            if (current.Branch!=null) return topic==Photo ? "上次我们一起聊到照片里的光。这次有没有哪张的光线让你多看了一眼？"
                : "上次聊到音乐时，我还惦记着节奏变化的地方。今天有哪一段想和我一起听吗？";
            return topic==Photo ? "上次你说想去拍照，我一直有点好奇：有哪一张是你特别想留下来的吗？" :
                "记得你说起那次音乐计划。如果愿意聊，哪一段让你最想再听一遍？";
        }
        static bool AsksHerWish(string text)
        {
            return Has(text,"你的心愿","你自己的心愿","你想做","你自己想做","你还想做","你还惦记","聊聊你自己想做");
        }
        internal static string Context(List<Message> rows,string text,DateTime now)
        {
            rows=ScopePolicy.Companion(rows);

            if (AsksHerWish(text) || Has(text,"自己想做","还想做","还惦记"))
            {
                var personal=Records(rows).Where(m=>m.WishQuote!=null).Reverse().ToList();
                if(personal.Count>0)
                {
                    var active=personal.Where(m=>State(m,now)=="open" || State(m,now)=="asked").Take(2).Select(m=>m.WishQuote).ToArray();
                    if(active.Length==0 || FollowUps.Quiet(rows)) return "\n当前没有适合接续的自述心愿。此前提过的计划可能已暂停、结束或到期。";
                    return "\n她曾公开表达过、仍想做的事："+string.Join("；",active)+"。仅这些自述心愿仍可接续，尚无做完的记录。";
                }
            }
            string topic=Topic(text);
            if (topic==null) return "";
            var source=Records(rows).LastOrDefault(m=>m.WishTopic==topic);
            if (source==null) return "";
            string state=State(source,now);
            return "\n"+topic+"心愿："+Label(state)+"。回应用户当前的话题，不额外追问这项计划。";
        }
    }
}
