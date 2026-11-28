using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace WhaleChat
{
    internal static class EverydayReply
    {
        static readonly Regex SensitiveOrMixed = new Regex(@"姓名|名字叫|我叫|电话|号码|微信|邮箱|地址|身份证|保密|私下|隐私|账号|密[钥码]|(?:同事|朋友|邻居|老师|室友|客户|小组成员|联系人)[\p{IsCJKUnifiedIdeographs}]{1,4}|[A-Za-z]{2,}|\d{5,}|[@<>]|顺便|另外|对了[，,]|还有一件|换个话题|话说回来|说起别的");
        static readonly Regex Attribution = new Regex(@"(?:我和|我跟|我请|托|叫|拜托|联系了)[\p{IsCJKUnifiedIdeographs}]{1,4}(?:帮|来|一起|看了|说)|(?:小|老)?[赵钱孙李周吴郑王冯陈刘张杨黄何林胡徐许谢宋曹郭唐蒋韩梁吴罗肖程叶潘苏高马朱][\p{IsCJKUnifiedIdeographs}]{1,2}(?:送|给|买|借|带|帮|说|告诉|过来|家的|的|一起)");
        internal static string Instruction(bool familiar)
        {
            return CompanionProfiles.IdentityContract+
                (familiar?" 你是小鲸鱼，用熟人之间亲近自然的口吻说话。":" 用自然、简短的中文伴侣口吻。")+
                " 输入是已经确认归属的事实数据，包含 earlier（此前进展）、current（这次原话）和 action（update 或 finish）。"+
                " 用一至三句简短中文回应这次变化，可以表达自己的感受。直接返回回复文字，最多180字。"+
                " 只根据给定事实接话。保留未完成、否定和不确定程度，完成与否以 current 为准。不要虚构结果、第三人、额外动作或约定。";
        }

        static bool Usable(Message m,List<Message> rows)
        {
            return m!=null && m.Mine && !m.ConsoleEvent && m.Scope=="companion" && m.RoleplaySessionId==null &&
                m.MemoryTier!="removed" && !m.ContextBlocked && ScopePolicy.IsCompanion(m) && IdentityLedger.Usable(m,rows);
        }

        static bool SafeText(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && text.Length<=200 && !SensitiveOrMixed.IsMatch(text) && !Attribution.IsMatch(text) &&
                !text.Contains("\n") && !text.Contains("\r") && !EverydayClues.Excluded(text);
        }

        static string Wording(string raw,string earlier,string current)
        {
            if(string.IsNullOrWhiteSpace(raw) || raw.Length>1200)return null;
            string reply=raw.Trim();
            // Accept previously captured JSON replies without requiring their old template.
            if(reply.StartsWith("{")){
                var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(reply);
                object value;
                if(data==null || !data.TryGetValue("reply",out value) || !(value is string))return null;
                // Old recorded responses may supply quotations. Validate them if
                // present; natural plain-text responses do not need this schema.
                if(!ValidQuote(data,"before",earlier) || !ValidQuote(data,"now",current))return null;
                reply=((string)value).Trim();
            }
            return Grounded(reply,earlier,current)?reply:null;
        }
        static bool ValidQuote(Dictionary<string,object> data,string key,string source)
        {
            object value;if(!data.TryGetValue(key,out value))return true;
            string quote=value as string;if(string.IsNullOrWhiteSpace(quote))return false;
            int index=source.IndexOf(quote,StringComparison.Ordinal);
            if(index<0)return false;
            string prefix=source.Substring(Math.Max(0,index-5),Math.Min(5,index));
            return !Regex.IsMatch(prefix,@"(?:不|没|未|没有|还没|尚未|没能|并未)(?:能|有|得)?$");
        }
        static readonly Regex Completed=new Regex(@"(?:已经|总算|终于)?(?:修好|弄好|做好|完成|搞定|大功告成|解决|装好|交上去|交稿|收尾|不再卡|不卡了|不晃了)(?:了|啦|咯)?");
        static readonly Regex Negative=new Regex(@"还没|没有|没能|尚未|并未|不曾|还是.{0,4}(?:卡|晃|漏|不)|仍.{0,4}(?:卡|晃|漏|不)");
        static bool Grounded(string reply,string earlier,string current)
        {
            if(string.IsNullOrWhiteSpace(reply) || reply.Length>180 ||
                Regex.IsMatch(reply,@"[{}\[\]<>\uFFFD]|[\x60]{3}|\\u[0-9a-fA-F]{4}|(?:whale_reply|before|now|reply)\s*[:：]"))return false;
            if(Regex.IsMatch(reply,@"我(?:已经|刚刚|刚|还|也)?(?:替你|帮你|给你)?(?:买|寄|送|修|安装|收拾|整理|放|联系|预订|订购).{0,12}(?:好了|过了|完了|到了|了[。！!?，,]|了$)"))return false;
            var anchors=EverydayClues.Grams(earlier+" "+current);
            anchors.IntersectWith(EverydayClues.Grams(reply));
            if(!anchors.Any(term=>term.Length>=2 && !Regex.IsMatch(term,@"^(?:用户|今天|这次|昨天|这回|之前|事情|进展|现在|已经|真的|一下)$")))return false;
            bool unfinished=Negative.IsMatch(current) || !EverydayClues.Finished(current);
            if(unfinished){
                foreach(Match done in Completed.Matches(reply)){
                    string before=reply.Substring(Math.Max(0,done.Index-12),Math.Min(12,done.Index));
                    if(!Regex.IsMatch(before,@"(?:没|未|没有|还没|尚未|没能|并未|等|等你|等到|希望|争取|还不能说|还不能算|不算)(?:完全|彻底)?$"))return false;
                }
            }
            return true;
        }

        internal static async Task<string> Compose(IChatApi api,ModelSettings current,Message user,List<Message> rows,
            string fallback,CancellationToken token,bool whaleVoice=false)
        {
            token.ThrowIfCancellationRequested();
            var turn=user.Everyday;
            if(!current.Enabled || turn==null || (turn.Action!="update" && turn.Action!="finish") || turn.QuestionId!=null ||
                turn.Sources==null || turn.Sources.Length!=1 || user.LocalRecallSources==null || !SafeText(user.Text) ||
                !Usable(user,rows))return fallback;
            if(rows.Any(m=>m.Everyday!=null && m.Everyday.Action=="reassign" &&
                (user.LocalRecallSources.Contains(IdentityLedger.Reference(m)) || user.LocalRecallSources.Contains(m.MessageId+"@input"))))return fallback;
            var root=rows.LastOrDefault(m=>m.MessageId+"@input"==turn.Sources[0]);
            if(!Usable(root,rows) || !user.LocalRecallSources.Contains(IdentityLedger.Reference(root)) || !SafeText(root.Text))return fallback;
            var previous=rows.LastOrDefault(m=>user.LocalRecallSources.Contains(IdentityLedger.Reference(m)) && m.Mine);
            if(!Usable(previous,rows) || !SafeText(previous.Text))return fallback;
            string evidence=new JavaScriptSerializer().Serialize(new {earlier=previous.Text,current=user.Text,action=turn.Action});
            using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(token)){
                deadline.CancelAfter(TimeSpan.FromSeconds(15));
                try{
                    var request=api.CompleteAsync(current.ForEverydayReply(whaleVoice),evidence,new List<Message>(),deadline.Token);
                    if(await Task.WhenAny(request,Task.Delay(Timeout.Infinite,deadline.Token))!=request){
                        ObserveLateFailure(request);token.ThrowIfCancellationRequested();return fallback;
                    }
                    string raw=await request;
                    token.ThrowIfCancellationRequested();
                    if(deadline.IsCancellationRequested)return fallback;
                    return Wording(raw,previous.Text,user.Text)??fallback;
                }catch(OperationCanceledException){token.ThrowIfCancellationRequested();return fallback;}
                catch(Exception error){
                    if(!(error is HttpRequestException || error is IOException || error is InvalidOperationException ||
                        error is ArgumentException || error is CryptographicException || error is System.Net.WebException ||
                        error is FormatException))throw;
                    return fallback;
                }
            }
        }
        static void ObserveLateFailure(Task<string> request)
        {
            request.ContinueWith(t=>t.Exception.Handle(e=>true),CancellationToken.None,TaskContinuationOptions.OnlyOnFaulted,TaskScheduler.Default);
        }
    }
}
