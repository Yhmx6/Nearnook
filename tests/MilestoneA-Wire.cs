using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using WhaleChat;

public sealed class MilestoneWire : HttpMessageHandler
{
    public readonly List<string> Bodies=new List<string>();
    public string Url,Auth,Google,Anthropic,Version,Response;
    public bool RejectJson;
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Url=r.RequestUri.AbsoluteUri;Auth=r.Headers.Authorization==null?null:r.Headers.Authorization.ToString();
        Google=Header(r,"x-goog-api-key");Anthropic=Header(r,"x-api-key");Version=Header(r,"anthropic-version");
        Bodies.Add(r.Content.ReadAsStringAsync().GetAwaiter().GetResult());
        bool bad=RejectJson && Bodies.Count==1;
        return Task.FromResult(new HttpResponseMessage(bad?HttpStatusCode.BadRequest:HttpStatusCode.OK){
            Content=new StringContent(bad?"{\"error\":\"response_format responseMimeType unsupported\"}":Response,Encoding.UTF8,"application/json")});
    }
    static string Header(HttpRequestMessage r,string key){IEnumerable<string> values;return r.Headers.TryGetValues(key,out values)?values.Single():null;}
    public static void Set(object obj,string property,object value){obj.GetType().GetProperty(property,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).SetValue(obj,value,null);}
    public static object Get(object obj,string property){return obj.GetType().GetProperty(property,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).GetValue(obj,null);}
    static void Check(bool condition,string label,List<string> checks){if(!condition)throw new Exception(label);checks.Add(label);}
    public static string[] Run()
    {
        var checks=new List<string>();
        foreach(string protocol in new[]{"openai","gemini","anthropic"}){
            string host=protocol=="openai"?"https://api.openai.com":protocol=="gemini"?"https://generativelanguage.googleapis.com":"https://api.anthropic.com";
            string model=protocol=="openai"?"gpt-4o":protocol=="gemini"?"gemini-2.5-flash":"claude-sonnet-4";
            var s=new ModelSettings().Change(host,model,"isolated-key",true);Set(s,"Protocol",protocol);Set(s,"TurnImages",new[]{"YWJj"});
            string normal=protocol=="openai"?"{\"choices\":[{\"message\":{\"content\":\"看到了\"},\"finish_reason\":\"stop\"}]}":
                protocol=="gemini"?"{\"candidates\":[{\"content\":{\"parts\":[{\"thought\":true,\"text\":\"思索\"},{\"text\":\"看到了\"}]},\"finishReason\":\"STOP\"}]}":
                "{\"content\":[{\"type\":\"thinking\",\"thinking\":\"思索\"},{\"type\":\"text\",\"text\":\"看到了\"}],\"stop_reason\":\"end_turn\"}";
            var wire=new MilestoneWire{Response=normal};var api=new ChatApi(new HttpClient(wire));
            var rows=new List<Message>{new Message(true,"连续第一句"),new Message(true,"连续第二句")};
            string result=api.CompleteAsync(s,"看看照片",rows,CancellationToken.None).GetAwaiter().GetResult();
            Check(result=="看到了",protocol+" 普通响应只提取正文",checks);
            string body=wire.Bodies[0];var json=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(body);
            Check(body.Contains("YWJj") && body.Contains(protocol=="openai"?"image_url":protocol=="gemini"?"inlineData":"base64"),protocol+" 图片编码",checks);
            Check(protocol=="openai"?wire.Auth=="Bearer isolated-key" && wire.Google==null && wire.Anthropic==null:
                protocol=="gemini"?wire.Google=="isolated-key" && wire.Auth==null:wire.Anthropic=="isolated-key" && wire.Auth==null && wire.Version=="2023-06-01",protocol+" 独立认证头",checks);
            string expected=protocol=="openai"?host+"/v1/chat/completions":protocol=="gemini"?host+"/v1beta/models/"+model+":generateContent":host+"/v1/messages";
            Check(wire.Url==expected,protocol+" 端点",checks);
            Check(protocol=="openai"?!json.ContainsKey("thinking"):json.ContainsKey(protocol=="gemini"?"systemInstruction":"system"),protocol+" 系统字段与专有字段隔离",checks);
            if(protocol=="anthropic"){
                var encode=typeof(ChatApi).Assembly.GetType("WhaleChat.ModelProtocol").GetMethod("Encode",BindingFlags.Static|BindingFlags.NonPublic);
                string converted=(string)encode.Invoke(null,new object[]{s,"{\"model\":\"claude-sonnet-4\",\"messages\":[{\"role\":\"system\",\"content\":\"系统甲\"},{\"role\":\"user\",\"content\":\"第一句\"},{\"role\":\"system\",\"content\":\"系统乙\"},{\"role\":\"user\",\"content\":\"第二句\"}],\"max_tokens\":768}",false});
                var convertedData=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(converted);
                var messages=(System.Collections.IList)convertedData["messages"];
                Check(messages.Count==1 && converted.Contains("第一句") && converted.Contains("第二句") && converted.Contains("系统乙"),"Claude 合并连续用户消息和系统消息",checks);
            }
            wire.Response=protocol=="openai"?"data: {\"choices\":[{\"index\":0,\"delta\":{\"reasoning\":\"思\"}}]}\n\ndata: {\"choices\":[{\"index\":0,\"delta\":{\"reasoning_content\":\"索\",\"content\":\"看到了\"},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n\n":
                protocol=="gemini"?"data: {\"candidates\":[{\"content\":{\"parts\":[{\"thought\":true,\"text\":\"思索\"},{\"text\":\"看到了\"}]},\"finishReason\":\"STOP\"}]}\n\n":
                "event: content_block_delta\ndata: {\"type\":\"content_block_delta\",\"delta\":{\"type\":\"thinking_delta\",\"thinking\":\"思索\"}}\n\ndata: {\"type\":\"content_block_delta\",\"delta\":{\"type\":\"text_delta\",\"text\":\"看到了\"}}\n\ndata: {\"type\":\"message_delta\",\"delta\":{\"stop_reason\":\"end_turn\"}}\n\ndata: {\"type\":\"message_stop\"}\n\n";
            s.ThinkingEnabled=true;var thoughts=new StringBuilder();
            var method=typeof(ChatApi).GetMethod("CompleteStreamingAsync",BindingFlags.Instance|BindingFlags.NonPublic);
            var task=(Task<string>)method.Invoke(api,new object[]{s,"看看照片",rows,new Action<string>(x=>thoughts.Append(x)),CancellationToken.None});
            Check(task.GetAwaiter().GetResult()=="看到了" && thoughts.ToString()=="思索",protocol+" 流式思考和正文分开",checks);
            if(protocol=="gemini")Check(wire.Url.EndsWith(":streamGenerateContent?alt=sse"),"Gemini SSE 端点",checks);
            string events=wire.Response;
            wire.Response=protocol=="openai"?events.Replace("data: [DONE]\n\n",""):
                protocol=="gemini"?events.Replace(",\"finishReason\":\"STOP\"",""):
                events.Replace("data: {\"type\":\"message_stop\"}\n\n","");
            bool rejected=false;
            try{((Task<string>)method.Invoke(api,new object[]{s,"看看照片",rows,new Action<string>(x=>{}),CancellationToken.None})).GetAwaiter().GetResult();}
            catch(System.IO.InvalidDataException){rejected=true;}
            Check(rejected,protocol+" SSE 中途断流不提交残缺回复",checks);
            wire.Response=normal;wire.RejectJson=protocol!="anthropic";wire.Bodies.Clear();s.ThinkingEnabled=false;
            result=api.CompleteAsync(s,"看看照片",rows,CancellationToken.None).GetAwaiter().GetResult();
            // Claude uses instructions for JSON and needs no unsupported format field.
            if(protocol!="anthropic")Check(wire.Bodies.Count==2 && !wire.Bodies[1].Contains(protocol=="openai"?"response_format":"responseMimeType"),protocol+" JSON 模式降级一次",checks);
            if(protocol!="anthropic"){
                wire.Response=events;wire.Bodies.Clear();
                result=((Task<string>)method.Invoke(api,new object[]{s,"看看照片",rows,new Action<string>(x=>{}),CancellationToken.None})).GetAwaiter().GetResult();
                Check(result=="看到了" && wire.Bodies.Count==2,protocol+" 流式 JSON 降级后仍解析 SSE",checks);
            }
        }
        var endpoint=typeof(ChatApi).Assembly.GetType("WhaleChat.ModelProtocol").GetMethod("Endpoint",BindingFlags.Static|BindingFlags.NonPublic);
        foreach(var sample in new[]{
            new[]{"https://api.deepseek.com","auto","https://api.deepseek.com/chat/completions"},
            new[]{"https://api.deepseek.com/v1","auto","https://api.deepseek.com/v1/chat/completions"},
            new[]{"https://gateway.example/v1/chat/completions","openai","https://gateway.example/v1/chat/completions"},
            new[]{"https://gateway.example/v1","anthropic","https://gateway.example/v1/messages"},
            new[]{"https://gateway.example/v1/messages","auto","https://gateway.example/v1/messages"},
            new[]{"https://generativelanguage.googleapis.com/v1beta/openai","auto","https://generativelanguage.googleapis.com/v1beta/openai/chat/completions"},
            new[]{"https://generativelanguage.googleapis.com/v1beta/models/old:generateContent","gemini","https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent"}}){
            var config=new ModelSettings().Change(sample[0],"gemini-2.5-flash",null,false);Set(config,"Protocol",sample[1]);
            Check((string)endpoint.Invoke(null,new object[]{config,false})==sample[2],"基址兼容 "+sample[0],checks);
        }
        var turn=new ModelSettings().Change("https://api.deepseek.com","deepseek-flash","isolated-key",true);
        Set(turn,"TurnImages",new[]{"YWJj"});Set(turn,"SemanticHits",new List<Message>{new Message(true,"旧轮私有候选")});
        var clean=turn.GetType().GetMethod("NewTurn",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(turn,null);
        Check(Get(clean,"TurnImages")==null && Get(clean,"SemanticHits")==null && ((ModelSettings)clean).HasKey,"单轮状态副本保留配置但不携带上轮证据",checks);
        return checks.ToArray();
    }
}
public sealed class MilestoneNatural : IChatApi
{
    public string Raw="底座还在晃呀，看来这颗螺丝挺倔的。你已经试过换垫片，我陪你慢慢琢磨。",Body;
    public int Calls;
    public bool Fail;
    public Task<string> CompleteAsync(ModelSettings s,string text,List<Message> rows,CancellationToken token)
    {
        token.ThrowIfCancellationRequested();Calls++;
        if(Fail)throw new HttpRequestException("模拟网络失败");
        Body=(string)typeof(ChatApi).GetMethod("Payload",BindingFlags.Static|BindingFlags.NonPublic).Invoke(null,new object[]{s,text,rows,false});
        return Task.FromResult(Raw);
    }
}
public sealed class MilestoneVectors : ILocalVectors
{
    public readonly List<string> Seen=new List<string>();
    public bool Installed { get { return true; } }
    public Task<float[][]> Encode(string[] texts,CancellationToken token)
    {
        Seen.AddRange(texts);return Task.FromResult(texts.Select(t=>{var v=new float[1024];v[0]=1;return v;}).ToArray());
    }
    public void Dispose(){}
}
