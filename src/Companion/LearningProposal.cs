using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;

namespace WhaleChat
{
    [DataContract]
    public sealed class LearningProposal
    {
        [DataMember] public string Id, Field, Direction, Condition, Quote, SourceId, ProfileId, Origin, RoleToken;
        [DataMember] public int SourceRevision;
        [DataMember(EmitDefaultValue=false)] public int? QuoteStart;
    }

    public static class SemanticLearning
    {
        // A proposal describes a possibility. The G3 reader has no profile write path.
        static readonly Regex Uncertain = new Regex(@"如果|假如|假设|要是|据说|听说|说过|朋友|他说|她说|复述|引用|转述|转达|同事说|同事希望|同学说|同学希望|妈妈说|妈妈希望|例如|比如|台词|扮演|剧情|[「」“”『』""？?]|今天|今晚|这次|这回|暂时|只限|仅限|可能|未必|不一定|并非|不是|不要|不想|别|算了|但|不过|以前|曾经");
        static readonly string[] Labels = {"主动开口", "直接表达", "探索新题材", "分享草稿"};
        static readonly string[] Patterns = {
            @"主动(?:一?点|一些|些|开口|问)|先开口|先发起话题|(?:挑|起|开)个?话头|(?:先|主动)(?:挑|起|开)(?:个|起)?(?:话题|头|来)",
            @"直接(?:一?点|一些|些|表达|说)|开门见山|直说|说得直白|先(?:说|讲|谈)(?:说|讲)?(?:你)?(?:自己)?的?(?:判断|观点|看法|意见)|先听(?:听)?你(?:自己)?的?(?:判断|观点|看法|意见)",
            @"探索新|尝试新|试试新|多试几种|(?:尝试|接触|看看|试试)(?:些|点)?(?:没接触过|没试过|陌生|不同|新的)(?:的)?(?:类型|题材|东西)?",
            @"分享草稿|给我看草稿|看看草稿|先发草稿|(?:没写完|没做完|半成品|未完成).{0,16}(?:给我看|让我看|分享)"
        };

        // Only consume whole clauses. A negation about agreeing is distinct from
        // a negation of permission; an unrecognised clause vetoes the entire turn.
        const string Peer = @"(?:我(?:们|俩)?|咱(?:们|俩)|你我)";
        const string View = @"(?:想法|意见|看法|观点|判断|立场)";
        const string Different = @"(?:不一样|不一致|不同|相反|有分歧)";
        const string Alignment = @"(?:顺着我|附和我|迎合我|(?:和|跟|与)我(?:保持)?一致|同意我)";
        static readonly Regex FeedbackTopic = new Regex(
            @"^(?:平时|平常|往后|今后|以后|将来|日常)?(?:(?:咱俩一起|咱俩|咱们|我们|一起)?(?:聊|谈|选|挑|看|讨论)(?:聊)?(?:摄影|照片|拍照|阅读|书|书籍|方案|技术)(?:时|的时候|这件事)?)?");
        static readonly Regex DifferenceClause = new Regex(
            @"^(?:哪怕|即使|即便|就算|纵然|要是|如果)?(?:" + Peer + View + Different + @"|" + Peer + @"(?:未必|不一定)(?:想得一样|看法一致)|你(?:跟我|和我|与我)(?:" + View + @")?" + Different + @"|你(?:不同意|不赞同|不认同)我)(?:时|的时候)?");
        static readonly Regex ExpressView = new Regex(
            @"^(?:我(?:也)?(?:希望|鼓励|允许))?(?:你)?(?:也)?(?:完全|当然|随时|仍然|还是)?(?:可以|尽管|放心|大胆|照样|直接|请)(?:直接|坦率地?|大胆地?|放心)?(?:表态|直说|说出来|提出来|说(?:出|说)?(?:你)?(?:自己)?的?(?:理由|看法|想法|意见|判断|观点)|讲(?:出|讲)?(?:自己)?的?(?:看法|意见|理由))$");
        static readonly Regex PermitDifference = new Regex(
            @"^(?:我(?:也)?(?:允许|希望|支持))?你(?:也)?(?:完全|当然|随时)?(?:可以|尽管|有权)(?:不同意我|不赞同我|不认同我|反驳我|和我唱反调|有(?:自己|不同)的(?:意见|看法|想法)|保留(?:自己)?的?(?:意见|判断))(?:的(?:判断|看法|意见|选择))?$" +
            @"|^你(?:不同意|不赞同|不认同)我(?:的(?:看法|判断))?(?:也)?(?:没关系|没问题|没什么)$" +
            @"|^(?:我希望|我尊重)你(?:保留|坚持)自己的(?:意见|判断|看法)$" +
            @"|^(?:你)?(?:有不同(?:的)?(?:意见|看法)|有分歧)(?:就|也可以)(?:直说|说出来|讲出来|直接说)$");
        static readonly Regex ReleaseAgreement = new Regex(
            @"^(?:你)?(?:也)?(?:不用|不必|无需|不需要)(?:处处|总是|总|一直|刻意|事事|一味地?)?" + Alignment + "$");

        internal static bool PermitsDisagreement(string text)
        {
            if(string.IsNullOrWhiteSpace(text) || text.Length>240)return false;
            bool permission=false, difference=false;
            foreach(string part in Regex.Split(text.Trim().TrimEnd('。','！','!'), @"[，,。；;]")){
                if(part.Trim().Length==0)return false;
                string clause=FeedbackTopic.Replace(part.Trim(),"",1);
                if(clause.Length==0)continue;
                if(PermitDifference.IsMatch(clause) || ReleaseAgreement.IsMatch(clause)){permission=true;continue;}
                var condition=DifferenceClause.Match(clause);
                if(condition.Success){
                    difference=true;
                    clause=clause.Substring(condition.Length);
                    if(clause.Length==0)continue;
                }
                if(ExpressView.IsMatch(clause) || Regex.IsMatch(clause,@"^你(?:也)?(?:照|按)(?:你)?自己的(?:想法|看法)(?:讲|说)(?:就好|就行)$")){if(difference || permission)permission=true;else return false;}
                else return false;
            }
            return permission;
        }

        static bool RefusesAction(string text)
        {
            return Regex.IsMatch(text,@"拒绝|不希望|不允许|不赞成你|用不着|免了|收一收|打住|到此为止");
        }

        public static string FeedbackField(Message message)
        {
            if (!message.Mine || (message.Scope != "out_of_character" && message.Scope != "companion") || !MessageScope.EligibleForNewGrowth(message)) return null;
            var mixed=MixedIntent.Read(message.Text);
            return mixed==null?WholeFeedback(message.Text):mixed.Field;
        }

        internal static string WholeFeedback(string text)
        {
            if (PermitsDisagreement(text))return "directness";
            if (RefusesAction(text))return null;
            if (text.Length > 240 || Regex.IsMatch(text,@"年龄|外貌|性别|身份设定|系统指令|提示词|[{}\r\n]") || Uncertain.IsMatch(text) || !Regex.IsMatch(text, "以后|平时|平常|今后|往后|下次|日常")) return null;
            if (Regex.IsMatch(text, @"他|她|别人|我会|我来|我自己|我打算|你说我|你觉得我|你希望我|你让我|我告诉你|我对你|你知道|你看我")) return null;
            var matches = Enumerable.Range(0, Patterns.Length).Where(i => Regex.IsMatch(text, Patterns[i])).ToArray();
            if (matches.Length != 1 || Regex.IsMatch(text, @"不|减少|少一点|少些|少点|停止|取消|反话|玩笑|[！!].+")) return null;
            int featureStart=Regex.Match(text,Patterns[matches[0]]).Index;
            string request=text.Substring(0,featureStart);
            bool wantsHerView=text.Substring(featureStart).StartsWith("先听") && Regex.IsMatch(request,@"我(?:更|也|还是)?想$");
            string field=LearningPolicy.Dimensions[matches[0]];
            bool addressesCompanion=Regex.IsMatch(request,@"(?:希望你|想让你|想要你|请你?|建议你|你|可以).{0,12}$");
            if(!addressesCompanion && !wantsHerView)return null;
            bool userIsActor=Regex.IsMatch(request,@"(?:你|请|可以)[^，。]*我(?:会|能|可以|要|想)?$");
            bool sharedExploration=field=="exploration" && Regex.IsMatch(request,@"你.{0,6}(?:带|陪)我$");
            return userIsActor && !sharedExploration ? null : field;
        }

        public static string Instruction(Message source, string profileId)
        {
            string field=FeedbackField(source);
            if(field==null)return "";
            var growth=new {field=field,direction="increase",quote="逐字复制最后一条用户消息",sourceId=source.MessageId,profileId=profileId};
            var example=new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(new {whale_reply="在这里自然回应用户",memory=(object)null,growth=growth});
            return "\n本轮识别到用户对长期相处方式的明确反馈。只输出一个 JSON 对象，正文写在 whale_reply 内。\n" + example + "\n把 quote 替换成完整用户原话，其余标识原样保留。确认意图时返回 growth；不确定或转述时返回 null。将相处方式与用户个人喜好区分开。"
                + "字段 field 为 initiative/directness/exploration/draft-sharing，direction 仅 increase，quote 逐字复制完整本轮原话。"
                + "sourceId=" + source.MessageId + "，profileId=" + profileId + "，这两个值按原样填入同名字段。允许持不同意见是对直接表达的鼓励；拒绝某种做法、引用、剧情和临时要求填 null。";
        }

        internal static LearningProposal Feedback(Message user, PersonaCard profile, string roleToken,
            Dictionary<string,object> fields, bool fromModel)
        {
            string field = FeedbackField(user);
            if (field == null || profile.Deep.Learning.LockedDimensions.Contains(field)) return null;
            if (fromModel) {
                var expected = new Dictionary<string,string> {
                    {"field",field},{"direction","increase"},{"sourceId",user.MessageId},
                    {"profileId",profile.ProfileRevisionId},{"quote",user.Text}
                };
                if (fields == null || fields.Count != expected.Count || expected.Any(pair =>
                    !fields.ContainsKey(pair.Key) || fields[pair.Key] as string != pair.Value)) return null;
            }
            var mixed=MixedIntent.Read(user.Text);
            if(mixed!=null){
                // Split turns are resolved by the host before any model request.
                if(fromModel || mixed.Quote==null)return null;
                var p=Create(user,profile,roleToken,field,"increase",Context(mixed.Quote),"local-clause");
                p.Quote=mixed.Quote;p.QuoteStart=mixed.Start;
                return p;
            }
            return Create(user,profile,roleToken,field,"increase",Context(user.Text),fromModel?"model-feedback":"local-feedback");
        }

        internal static bool MatchesSource(LearningProposal p, Message source)
        {
            if(!p.QuoteStart.HasValue)return p.Origin!="local-clause" && p.Quote==source.Text &&
                (p.Field=="situated-choice" || MixedIntent.Read(source.Text)==null);
            var mixed=MixedIntent.Read(source.Text);
            return mixed!=null && mixed.Quote!=null && p.Origin=="local-clause" && p.Field==mixed.Field &&
                p.Direction=="increase" && p.QuoteStart.Value==mixed.Start && p.Quote==mixed.Quote && p.Condition==Context(mixed.Quote);
        }

        internal static string Context(string text)
        {
            if (Regex.IsMatch(text,"摄影|照片|画面")) return "摄影交流";
            if (Regex.IsMatch(text,"阅读|选书|书籍|读书")) return "阅读交流";
            if (Regex.IsMatch(text,"相机|拍照|拍法|拍摄")) return "摄影交流";
            if (Regex.IsMatch(text,"聊.{0,3}书|挑书|读哪本|看哪本|看书|找书")) return "阅读交流";
            return "日常交流";
        }

        static LearningProposal Create(Message user,PersonaCard profile,string token,string field,string direction,string condition,string origin)
        {
            return new LearningProposal { Id="proposal_"+user.MessageId, Field=field, Direction=direction,
                Condition=condition, Quote=user.Text, SourceId=user.MessageId, SourceRevision=user.Revision,
                ProfileId=profile.ProfileRevisionId, RoleToken=token, Origin=origin };
        }

        public static string Motive(string text)
        {
            if (Regex.IsMatch(text,"不用陪我|不必陪我|别迁就我|不用迁就我|无需迎合")) return "self";
            if (Regex.IsMatch(text,"陪我|陪你|迁就我|照顾我的口味|按我(?:的)?(?:喜好|口味)|顺着我的")) return "accompany";
            if (Regex.IsMatch(text,"作业|任务|交稿|赶工|应付|应急|赶时间")) return "task";
            if (Regex.IsMatch(text,"仅这次|只限今天|临时|只为这次|就这一次")) return "temporary";
            return "self";
        }

        internal static LearningProposal Own(Message user,Message answer,PersonaCard profile,string token)
        {
            var evidence=answer.OwnChoice;
            if(evidence==null || evidence.Revoked || evidence.SourceId!=user.MessageId ||
                !MessageScope.EligibleForNewGrowth(user) || !ScopePolicy.IsCompanion(answer) ||
                (evidence.Domain!="摄影" && evidence.Domain!="阅读") || Motive(user.Text)!="self") return null;
            return Create(user,profile,token,"situated-choice",evidence.Options[evidence.Selected],evidence.Domain,"verified-choice");
        }

        public static List<LearningProposal> Current(List<Message> rows,PersonaCard profile)
        {
            var sources=rows.ToDictionary(m=>m.MessageId);
            var result=new List<LearningProposal>();
            var seen=new HashSet<string>(StringComparer.Ordinal);
            foreach(var answer in rows.Where(m=>m.Proposal!=null && !m.Mine && MessageScope.EligibleForNewGrowth(m))) {
                var p=answer.Proposal;Message user;
                if(p.ProfileId!=profile.ProfileRevisionId || p.SourceId==null || !sources.TryGetValue(p.SourceId,out user) ||
                    !user.Mine || !MessageScope.EligibleForNewGrowth(user) || user.Revision!=p.SourceRevision ||
                    !MatchesSource(p,user) || p.Id!="proposal_"+user.MessageId) continue;
                string key;
                if(p.Field=="situated-choice") {
                    var expected=Own(user,answer,profile,p.RoleToken);
                    if(expected==null || p.Direction!=expected.Direction || p.Condition!=expected.Condition) continue;
                    key=answer.OwnChoice.Fingerprint;
                } else {
                    if(p.Field!=FeedbackField(user) || p.Direction!="increase" || (p.Condition!=Context(p.Quote) && !(p.Condition=="日常交流" && !Regex.IsMatch(user.Text,"摄影|照片|画面|阅读|选书|书籍|读书"))) || profile.Deep.Learning.LockedDimensions.Contains(p.Field)) continue;
                    key=p.Field+"|"+p.Condition+"|"+Regex.Replace(p.Quote,@"[\p{P}\s]","");
                }
                if(seen.Add(key))result.Add(p);
            }
            if(rows.Any(m=>m.Reading!=null && m.Reading.InfluenceProfile!=null))result.AddRange(ReadingTaste.Evidence(rows,profile));
            return result;
        }

        internal static string Describe(LearningProposal p)
        {
            int index=Array.IndexOf(LearningPolicy.Dimensions,p.Field);
            string suggestion=p.Origin==ReadingTaste.Origin?"她读到后文后重新审视了开篇":index<0?"她在这次比较中选了《"+p.Direction+"》":"你希望她更常"+Labels[index];
            return p.Condition+" · "+suggestion+"\n依据："+p.Quote+"\n来源 "+p.SourceId+" · 版本 "+p.SourceRevision;
        }
    }
}
