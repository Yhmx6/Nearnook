using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace WhaleChat
{
    // A suggestion belongs to exactly one user message. Local code decides whether it is evidence.
    public sealed class MemoryCandidate
    {
        public string owner { get; set; }
        public string span { get; set; }
        public string kind { get; set; }
        public string key { get; set; }
        public string item { get; set; }
        public string quote { get; set; }
    }

    public static class DialogueLearning
    {
        internal const string Instruction = "\n本轮返回单个 JSON 对象，whale_reply 是给用户的自然中文回复，memory 是 null 或至多一项候选。" +
            "候选字段 owner=user，span=lasting 或 repeated，kind=like/dislike/habit，key=饮品/食物/听的内容/看的内容/娱乐/喜好，item 为用户原话中的偏好对象，quote 为完整本轮用户原话。" +
            "喜恶只取用户本人。互动也可用 span=event，kind=listen/repair/misunderstood，owner=user；或 kind=shared-interest，owner=shared，item=共同活动主题原文。quote 均为本轮完整用户原话。转述、假设或不确定返回 null。不能借用历史消息充当新证据。" +
      "若一句分别明确说了朋友的口味或今天的一次选择，以及用户本人的长期喜好，只提取后者。quote 仍需逐字保留完整用户消息。" +
      "本轮明确请求始终优先于旧印象。用户只是分享照片时先陪他看，主动请你点评时再给建议。";
        const string StyleKey = "心烦时的陪伴";
        static readonly Regex NonPersonal = new Regex("我(?:的)?(?:朋友|同事|室友|家人|妈妈|爸爸|对象|同学|爱人|妹妹|哥哥)|他说|她说|朋友说|听说|如果|假如|要是|比如|例如|假设|[“”「」『』？?]|别人|据说|开玩笑");
        static readonly Regex Temporary = new Regex("今天|今晚|这回|这次|这张|临时|暂时|只想这|偶尔|说不准|不一定|可能|好像|有时候|刚才");
        static readonly Regex Unclear = new Regex("不代表|不等于|不是说|谈不上|才怪|不讨厌|不是不|不见得|未必|没有说|并非|不是很|不是特别|并不喜欢.*但|与其|而不是|虽然|但是|不过|以前|曾经|原来");
        static readonly Regex Item = new Regex(@"^[\p{L}\p{Nd}][\p{L}\p{Nd} ·-]{0,29}$");
        static readonly string[] Categories = {"饮品","食物","听的内容","看的内容","娱乐","喜好"};

    internal static bool IsTasteCategory(string key)
    {
      return Categories.Contains(key);
    }
    internal static bool Eligible(string text)
        {
      return !string.IsNullOrEmpty(text) && text.Length <= 512 && !NonPersonal.IsMatch(text);
        }
        static bool Has(string text, params string[] terms) { return terms.Any(text.Contains); }

        internal static bool Review(string text)
        {
            return !NonPersonal.IsMatch(text.TrimEnd('？','?')) && !Has(text,"别","不要","不想","不用") &&
                Has(text,"点评","看看构图","分析一下构图","帮我看下构图","构图怎么样","构图咋样");
        }
        internal static string Style(string text)
        {
            if (!Eligible(text) || Unclear.IsMatch(text) || !Has(text,"我心烦","我烦躁","我心里乱","我情绪低落","我难受") ||
                Temporary.IsMatch(text) || !Has(text,"一般","通常","每次","总是","往后","以后","习惯")) return null;
            if (Has(text,"想先安静","想安静一会","想静一静","希望你先听","想让你先听","陪着就好","别急着给建议")) return "先安静陪伴";
            if (!Has(text,"别","不想","不要","不需要") && Has(text,"想听建议","希望你给建议","想听你的建议","想让你帮我想办法")) return "一起想办法";
            return null;
        }
        internal static string Immediate(string text, List<Message> history)
        {
            history=ScopePolicy.Companion(history);

            if (!Eligible(text) && !Review(text)) return null;
            if (Review(text)) return "好，你想听我的看法。照片里你最想让人先看到哪里？";
            if (Has(text,"照片","这张","这组") && Has(text,"就是想给你看看","只是想给你看看","就想给你看看","分享一下","只想分享"))
                return "好呀，我陪你看。";
            if (Has(text,"陪我坐会","陪我坐一会","让我静一静","想静一会","就陪着我","陪我待会","不用急着给我建议"))
                return "嗯，我陪你待会儿。想说话的时候我在。";
            if (Style(text) != null) return null;
            if (Has(text,"我心烦","我有点心烦","我很心烦","我心里乱","我又心烦","我有点烦躁"))
            {
                var old = PreferenceMemory.Entries(history).LastOrDefault(m=>m.PreferenceKey == StyleKey);
                if (old != null && !old.Disliked)
                {
                    if (old.PreferenceValue == "先安静陪伴") return "我陪你安静待会儿。";
                    if (old.PreferenceValue == "一起想办法") return "一起想想办法吧。眼下哪件事最让你烦？";
                }
            }
            return null;
        }
        internal static void Observe(Message user, string answer, MemoryCandidate c)
        {
            if(!ScopePolicy.IsCompanion(user))return ;

            string t = user.Text;
            if (c == null || c.span != "event" || !Eligible(t) || c.quote != t) return;
            if (c.owner == "shared" && c.kind == "shared-interest" && user.Branch == null &&
                c.item != null && Item.IsMatch(c.item) && t.Contains(c.item) && answer.Contains(c.item) &&
                Has(t,"咱俩","咱们","一起","我们俩") && !Has(t,"别","不","没","算了") &&
                Has(answer,"我也想","我愿意","我想","好呀","我也喜欢") && !Has(answer,"不想","不愿","不了","算了","没兴趣"))
                user.Branch = c.item;
            if (c.owner != "user" || user.Scene != null) return;
            if (c.kind == "listen" && Has(t,"陪我","听我","让我静","给你看看","分享一下")) user.Scene = "listen";
            if (c.kind == "repair" && Has(t,"我们","咱俩","我刚才") && Has(t,"和好了","讲开","说开","误会你","言重了")) user.Scene = "repair";
            if (c.kind == "misunderstood" && Has(t,"我","我的意思") && Has(t,"听岔","理解反了","理解错了","没懂我")) user.Scene = "misunderstood";
        }
    // Only separate two independent, explicitly attributed statements.
    // A quote, a condition, or an unfinished attribution can change the entire turn.
    static readonly Regex OtherOrToday = new Regex(
      @"^(?:(?:我(?:的)?(?:朋友|室友|同事|同学|家人|妈妈|爸爸)|他|她)(?:一直|平时|很|最)?(?:喜欢|爱喝|爱吃|偏爱)|(?:我今天|今天我|我今晚|今晚我)(?:只想|想|打算|准备)(?:喝|吃|听|看|玩))(?<object>[\p{L}\p{Nd} ·-]{1,30})$");
    static readonly Regex IndirectOwner = new Regex(
      "我(?:的)?(?:弟弟|姐姐|爷爷|奶奶|外公|外婆|伴侣|妻子|丈夫|闺蜜|同桌|同伴)|(?:说|以为|猜|觉得|认为)我(?:一直|平时|最|很|也|更)?(?:喜欢|偏爱|习惯|爱喝|爱吃|对)");
    static readonly Regex PersonalStart = new Regex(
      "^我(?:一直|平时|通常|总是|每次|往往|很|最|更|也|真的)?(?:喜欢|不喜欢|偏爱|爱喝|爱吃|讨厌|对|习惯|经常|最中意|受不了)");
    static readonly Regex AttributionRisk = new Regex(
      "如果|假如|要是|比如|例如|假设|听说|据说|说我|说过|以为|开玩笑|其实不是|才怪|并非|代我|转述|[“”「」『』\"？?：:]");
    internal static string PreferenceEvidence(string text)
    {
      if (string.IsNullOrEmpty(text) || text.Length > 512 || AttributionRisk.IsMatch(text)) return text;
      var clauses = Regex.Split(text.Trim().TrimEnd('。','！','!'), "[，,；;。]");
      if (clauses.Length != 2) return text;
      for (int i = 0; i < clauses.Length; i++)
      {
        string other = clauses[i].Trim();
        if (other.StartsWith("而", StringComparison.Ordinal)) other = other.Substring(1);
        var context = OtherOrToday.Match(other);
        if (!context.Success) continue;
        string item = context.Groups["object"].Value;
        if (Has(item,"我","你","他说","她说","说","觉得","认为","但是","不过","因为","所以","如果","的话")) continue;
        string personal = clauses[1-i].Trim();
        if (personal.StartsWith("而我", StringComparison.Ordinal)) personal = personal.Substring(1);
        if (PersonalStart.IsMatch(personal) && Eligible(personal) &&
            !Temporary.IsMatch(personal) && !Unclear.IsMatch(personal))
          return personal;
      }
      return text;
    }

    public static bool Learn(Message user, List<Message> next, MemoryCandidate candidate)
        {
            if(!ScopePolicy.IsCompanion(user))return false;

      string text = PreferenceEvidence(user.Text);
      if (!user.Mine || !Eligible(text) || IndirectOwner.IsMatch(text) || AttributionRisk.IsMatch(text) ||
          PreferenceMemory.IsEdit(user.Text) || PreferenceMemory.IsLookup(user.Text)) return false;
            string style = Style(text);
            if (style != null)
            {
                var old = next.LastOrDefault(m=>m.Mine && m.PreferenceKey == StyleKey);
                if (old != null && old.PreferenceValue != style)
                {
                    next[next.LastIndexOf(old)] = old.WithoutPreference();
                    user.ResetsModelContext = true;
                }
                return PreferenceLearning.Store(user,next,StyleKey,style,false,false);
            }
            if (PreferenceLearning.Learn(user,next)) return true;
      if (candidate == null || candidate.owner != "user" || candidate.quote != user.Text ||
                !Categories.Contains(candidate.key) || candidate.item == null || !Item.IsMatch(candidate.item) ||
                !text.Contains(candidate.item) || Temporary.IsMatch(text) || Unclear.IsMatch(text)) return false;
            bool habit = candidate.kind == "habit";
            if (candidate.span != (habit ? "repeated" : "lasting") ||
                !(habit || candidate.kind == "like" || candidate.kind == "dislike")) return false;
            // Tie subject, item and stance to one clause. A short introductory clause is fine.
            var clauses = Regex.Split(text, "[，,。！!；;：:\\n]");
            var evidence = clauses.Where(c => c.Contains("我") && c.Contains(candidate.item)).ToList();
            if (evidence.Count != 1 || Has(text,"他喜欢","她喜欢","他讨厌","她讨厌","你喜欢","你爱","你讨厌","不是我","并不","不算","不太对","没觉得","并没有")) return false;
            string e = evidence[0];
            if (Has(e,"而","但是","可我","也喜欢","也不喜欢","他","她","别人","或者","还是","不算","不怎么","算不上")) return false;
            bool dislike = Has(e,"不喜欢","不爱","讨厌","受不了","喝不惯","吃不惯","不合我口味");
            bool like = Has(e,"喜欢","偏爱","钟爱","最爱","特别爱","很爱","合我口味","对我胃口","情有独钟","百听不厌","最中意");
            bool regular = Has(e,"经常","每次","总是","往往","习惯","通常","一般都");
            if (habit ? (!regular || dislike) : candidate.kind == "dislike" ? !dislike : (!like || dislike)) return false;
            var known = next.LastOrDefault(m => m.Mine && Categories.Contains(m.PreferenceKey) &&
                string.Equals(m.PreferenceValue,candidate.item,StringComparison.OrdinalIgnoreCase));
            return PreferenceLearning.Store(user,next,known == null ? candidate.key : known.PreferenceKey,candidate.item,dislike,habit);
        }
        internal static string Unpack(string content, out MemoryCandidate candidate)
        {
            Dictionary<string,object> ignored;
            return UnpackWithGrowth(content,out candidate,out ignored);
        }

        internal static string UnpackWithGrowth(string content, out MemoryCandidate candidate, out Dictionary<string,object> growth)
        {
            string[] ignored;
            string[][] ignoredCues;
            return UnpackPhotoReply(content,out candidate,out growth,out ignored,out ignoredCues);
        }

        internal static string UnpackPhotoReply(string content,out MemoryCandidate candidate,out Dictionary<string,object> growth,out string[] descriptions,out string[][] photoCues,bool vision=false)
        {
            descriptions=null;photoCues=null;
            growth = null;
            candidate = null;
            string s = content.Trim();
            // Some providers repeat the public answer before the fenced envelope.
            int fence=s.LastIndexOf("\x60\x60\x60json",StringComparison.OrdinalIgnoreCase);
            if(fence>0 && s.EndsWith("\x60\x60\x60") && s.IndexOf("\"whale_reply\"",fence,StringComparison.Ordinal)>=0)
                s=s.Substring(fence);
            if (s.StartsWith("\x60\x60\x60") && s.EndsWith("\x60\x60\x60"))
            {
                int line = s.IndexOf('\n');
                if (line >= 0 && line < s.Length-3) s=s.Substring(line+1,s.Length-line-4).Trim();
            }
            var json = new JavaScriptSerializer();
            // Some providers escape an entire object or echo its public reply ahead of it.
            if(s.StartsWith("{\\\"whale_reply\\\"") && s.EndsWith("}")) {
                try { s=json.Deserialize<string>("\""+s+"\""); } catch(ArgumentException){return content;}
            }
            string echoed=null;
            if(!s.StartsWith("{")){
                var tail=Regex.Match(s,@"\r?\n\s*(?=\{\s*""whale_reply""\s*:)");
                if(tail.Success){echoed=s.Substring(0,tail.Index).Trim();s=s.Substring(tail.Index+tail.Length);}
            }
            if (!s.StartsWith("{") || !s.Contains("\"whale_reply\"")) return content;
            Dictionary<string,object> envelope;
            try { envelope = json.Deserialize<Dictionary<string,object>>(s); }
            catch (ArgumentException error) {
                // An optional cue list is sometimes truncated after the complete public
                // reply and indexed captions. Only recover a parseable top-level prefix.
                envelope=null;
                if(vision){
                    foreach(Match cut in Regex.Matches(s,@",\s*""photo_cues""\s*:")){
                        try{
                            var prefix=json.Deserialize<Dictionary<string,object>>(s.Substring(0,cut.Index)+"}");
                            if(prefix!=null && prefix.ContainsKey("photo_descriptions") && prefix.ContainsKey("whale_reply")){
                                envelope=new Dictionary<string,object>{{"whale_reply",prefix["whale_reply"]},{"photo_descriptions",prefix["photo_descriptions"]}};
                                break;
                            }
                        }catch(ArgumentException){}
                    }
                }
                if(envelope==null)throw new InvalidDataException("服务商返回的对话结构不完整，请重试。",error);
            }
            object reply, raw;
            if (!envelope.TryGetValue("whale_reply",out reply) || !(reply is string) || string.IsNullOrWhiteSpace((string)reply))
                throw new InvalidDataException("服务商未返回可显示的文本。");
            if(echoed!=null && echoed!=((string)reply).Trim())return content;
            if(envelope.TryGetValue("photo_descriptions",out raw) && raw is System.Collections.IList){
                var values=((System.Collections.IList)raw).Cast<object>().ToArray();
                if(values.Length<=2 && values.All(v=>v is string && ((string)v).Length<=60))
                    descriptions=values.Cast<string>().ToArray();
            }
            if(descriptions!=null && envelope.TryGetValue("photo_cues",out raw) && raw is System.Collections.IList){
                var groups=((System.Collections.IList)raw).Cast<object>().ToArray();
                if(groups.Length==descriptions.Length && groups.All(g=>g is System.Collections.IList)){
                    var entries=groups.Cast<System.Collections.IList>().Select(g=>g.Cast<object>().ToArray()).ToArray();
                    if(entries.All(e=>e.Length<=14 && e.All(t=>t is string && ((string)t).Length<=32)))
                        photoCues=entries.Select(e=>e.Cast<string>().Where(t=>!string.IsNullOrWhiteSpace(t)).Distinct().ToArray()).ToArray();
                }
            }
            if (envelope.TryGetValue("growth",out raw)) growth = raw as Dictionary<string,object>;
            if (envelope.TryGetValue("memory",out raw) && raw is Dictionary<string,object>)
            {
                var fields = (Dictionary<string,object>)raw;
                if (fields.Values.All(v=>v is string)) candidate=json.ConvertToType<MemoryCandidate>(fields);
            }
            return ((string)reply).Trim();
        }
    }
}
