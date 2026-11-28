using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace WhaleChat
{
    // The conversation builder owns evidence and scope. This adapter only converts
    // its already-filtered messages to the selected provider's wire format.
    internal static class ModelProtocol
    {
        static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=32*1024*1024};}
        internal static string Normalize(string protocol)
        {
            string value=string.IsNullOrWhiteSpace(protocol)?"auto":protocol.Trim().ToLowerInvariant();
            if(!new[]{"auto","openai","gemini","anthropic"}.Contains(value))throw new ArgumentException("接口协议无效。");
            return value;
        }
        internal static string Resolve(ModelSettings s)
        {
            string selected=Normalize(s.Protocol);
            if(selected!="auto")return selected;
            var url=new Uri(s.BaseUrl);
            if(url.Host=="api.anthropic.com" || url.Host=="anthropic.com" || url.AbsolutePath.TrimEnd('/').EndsWith("/messages",StringComparison.OrdinalIgnoreCase))return "anthropic";
            if(url.Host=="generativelanguage.googleapis.com" && !url.AbsolutePath.Contains("/openai"))return "gemini";
            return "openai";
        }
        static string Endpoint(ModelSettings s,bool stream)
        {
            string url=ModelSettings.NormalizeBase(s.BaseUrl), protocol=Resolve(s);
            var uri=new Uri(url);
            if(protocol=="openai"){
                if(url.EndsWith("/chat/completions",StringComparison.OrdinalIgnoreCase))return url;
                if(uri.AbsolutePath.Trim('/')=="" && uri.Host=="api.openai.com")url+="/v1";
                return url+"/chat/completions";
            }
            if(protocol=="anthropic"){
                if(url.EndsWith("/messages",StringComparison.OrdinalIgnoreCase))return url;
                return url+(url.EndsWith("/v1",StringComparison.OrdinalIgnoreCase)?"":"/v1")+"/messages";
            }
            url=Regex.Replace(url,@"/models/[^/]+:(?:streamGenerateContent|generateContent)$","");
            if(!Regex.IsMatch(url,@"/v\d+(?:beta\d*|alpha\d*)?$"))url+="/v1beta";
            string model=s.Model.StartsWith("models/")?s.Model.Substring(7):s.Model;
            return url+"/models/"+Uri.EscapeDataString(model)+(stream?":streamGenerateContent?alt=sse":":generateContent");
        }
        internal static HttpRequestMessage Request(ModelSettings s,string body,bool stream)
        {
            var req=new HttpRequestMessage(HttpMethod.Post,Endpoint(s,stream));
            req.Content=new StringContent(body,Encoding.UTF8,"application/json");
            string protocol=Resolve(s),key=s.ReadKey();
            if(protocol=="anthropic"){
                req.Headers.Add("x-api-key",key);req.Headers.Add("anthropic-version","2023-06-01");
            }else if(protocol=="gemini")req.Headers.Add("x-goog-api-key",key);
            else req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
            return req;
        }
        static Dictionary<string,object> Object(object x){return x as Dictionary<string,object>;}
        static object Get(object x,string key){var d=Object(x);object value;return d!=null && d.TryGetValue(key,out value)?value:null;}
        static string Text(object x,string key){return Get(x,key) as string;}
        static IEnumerable<object> Items(object x){return x is IEnumerable && !(x is string)?((IEnumerable)x).Cast<object>():Enumerable.Empty<object>();}
        static Dictionary<string,object> Parse(string raw)
        {
            try{var value=Json().Deserialize<Dictionary<string,object>>(raw);if(value!=null)return value;}
            catch(ArgumentException){}catch(InvalidOperationException){}
            throw new InvalidDataException("服务商返回了无法解析的回复。");
        }
        internal static string Encode(ModelSettings s,string canonical,bool stream)
        {
            var body=Parse(canonical);string protocol=Resolve(s);
            bool jsonMode=body.ContainsKey("response_format") || s.TurnImages!=null || !string.IsNullOrEmpty(s.GrowthInstruction);
            if(protocol=="openai"){
                body["stream"]=stream;
                if(!s.OfficialDeepSeek)body.Remove("thinking");
                if(jsonMode)body["response_format"]=new{type="json_object"};
                if(new Uri(s.BaseUrl).Host=="api.openai.com" && Regex.IsMatch(s.Model,@"^(?:gpt-[5-6]|o[1-4])")){
                    body["max_completion_tokens"]=body["max_tokens"];body.Remove("max_tokens");
                }
                return Json().Serialize(body);
            }
            var systems=new List<string>();var messages=new List<Dictionary<string,object>>();
            foreach(var line in Items(body["messages"])){
                string role=Text(line,"role");object content=Get(line,"content");
                if(role=="system"){systems.Add(content as string ?? "");continue;}
                string wireRole=role=="assistant" && protocol=="gemini"?"model":role;
                var parts=new List<object>();
                if(content is string)parts.Add(protocol=="gemini"?(object)new{text=(string)content}:new{type="text",text=(string)content});
                else foreach(var part in Items(content)){
                    if(Text(part,"type")=="text")parts.Add(protocol=="gemini"?(object)new{text=Text(part,"text")}:new{type="text",text=Text(part,"text")});
                    else if(Text(part,"type")=="image_url"){
                        string data=Text(Get(part,"image_url"),"url");
                        var match=Regex.Match(data??"",@"^data:(image/(?:jpeg|png|webp|gif));base64,(.+)$");
                        if(!match.Success)throw new ArgumentException("图片必须使用有效的 Base64 图像数据。");
                        string mime=match.Groups[1].Value,bytes=match.Groups[2].Value;
                        parts.Add(protocol=="gemini"?(object)new{inlineData=new{mimeType=mime,data=bytes}}:
                            new{type="image",source=new{type="base64",media_type=mime,data=bytes}});
                    }
                }
                string field=protocol=="gemini"?"parts":"content";
                if(messages.Count>0 && (string)messages.Last()["role"]==wireRole)((List<object>)messages.Last()[field]).AddRange(parts);
                else messages.Add(new Dictionary<string,object>{{"role",wireRole},{field,parts}});
            }
            int tokens=Convert.ToInt32(body["max_tokens"]);
            if(protocol=="anthropic"){
                var request=new Dictionary<string,object>{{"model",s.Model},{"system",string.Join("\n",systems)},
                    {"messages",messages},{"max_tokens",tokens},{"stream",stream}};
                if(s.ThinkingEnabled){request["max_tokens"]=Math.Max(tokens,8192);request["thinking"]=new{type="enabled",budget_tokens=2048};}
                return Json().Serialize(request);
            }
            var config=new Dictionary<string,object>{{"maxOutputTokens",s.ThinkingEnabled?Math.Max(tokens,8192):tokens}};
            if(jsonMode)config["responseMimeType"]="application/json";
            if(s.ThinkingEnabled)config["thinkingConfig"]=new{includeThoughts=true};
            return Json().Serialize(new{systemInstruction=new{parts=new[]{new{text=string.Join("\n",systems)}}},contents=messages,generationConfig=config});
        }
        internal static string WithoutJsonMode(string body,int status,string error)
        {
            if(status!=400 && status!=422)return null;
            if(!Regex.IsMatch(error??"",@"response_format|responseMimeType|response_mime_type|json_object|JSON mode",RegexOptions.IgnoreCase))return null;
            var data=Parse(body);bool changed=data.Remove("response_format");
            var config=Object(Get(data,"generationConfig"));
            if(config!=null)changed|=config.Remove("responseMimeType");
            return changed?Json().Serialize(data):null;
        }
        static void Finish(string reason,params string[] allowed)
        {
            if(reason!=null && !allowed.Contains(reason))throw new InvalidDataException("模型未生成完整回复，请重试或缩短问题。");
        }
        static void Parts(object blocks,StringBuilder reply,Action<string> thinking,bool gemini)
        {
            foreach(var part in Items(blocks)){
                string text=Text(part,gemini?"text":Text(part,"type")=="thinking"?"thinking":"text");
                if(string.IsNullOrEmpty(text))continue;
                bool thought=gemini?Equals(Get(part,"thought"),true):Text(part,"type")=="thinking";
                if(thought){if(thinking!=null)thinking(text);}else reply.Append(text);
            }
        }
        static string Reply(StringBuilder result)
        {
            if(string.IsNullOrWhiteSpace(result.ToString()))throw new InvalidDataException("服务商未返回可显示的文本。");
            return result.ToString().Trim();
        }
        internal static string ReadResponse(string protocol,string raw)
        {
            var data=Parse(raw);var result=new StringBuilder();
            if(Get(data,"error")!=null)throw new InvalidDataException("服务商返回了错误响应。");
            if(protocol=="openai"){
                var choice=Items(Get(data,"choices")).FirstOrDefault();Finish(Text(choice,"finish_reason"),"stop");
                result.Append(Text(Get(choice,"message"),"content"));
            }else if(protocol=="anthropic"){
                Finish(Text(data,"stop_reason"),"end_turn","stop_sequence");Parts(Get(data,"content"),result,null,false);
            }else{
                var candidate=Items(Get(data,"candidates")).FirstOrDefault();Finish(Text(candidate,"finishReason"),"STOP");
                Parts(Get(Get(candidate,"content"),"parts"),result,null,true);
            }
            return Reply(result);
        }
        internal static async Task<string> ReadEvents(string protocol,StreamReader reader,Action<string> thinking,CancellationToken token)
        {
            var data=new StringBuilder();var reply=new StringBuilder();int size=0;bool finished=false;
            while(true){
                token.ThrowIfCancellationRequested();string line=await reader.ReadLineAsync().ConfigureAwait(false);token.ThrowIfCancellationRequested();
                if(line!=null){size+=line.Length+1;if(size>2*1024*1024)throw new InvalidDataException("本轮流式响应过大，请重试。");}
                if(!string.IsNullOrEmpty(line)){
                    if(line.StartsWith("data:",StringComparison.Ordinal))data.AppendLine(line.Substring(5).TrimStart(' '));
                    continue;
                }
                string item=data.ToString().Trim();data.Clear();
                if(item=="[DONE]" && protocol=="openai"){finished=true;break;}
                if(item.Length>0){
                    var chunk=Parse(item);
                    if(Get(chunk,"error")!=null || Text(chunk,"type")=="error")throw new InvalidDataException("模型流式响应失败。");
                    if(protocol=="openai"){
                        foreach(var choice in Items(Get(chunk,"choices")).Where(c=>Convert.ToInt32(Get(c,"index")??0)==0)){
                            string reason=Text(choice,"finish_reason");Finish(reason,"stop");
                            var delta=Get(choice,"delta");string thought=Text(delta,"reasoning_content")??Text(delta,"reasoning");
                            if(thinking!=null && !string.IsNullOrEmpty(thought))thinking(thought);
                            reply.Append(Text(delta,"content"));
                        }
                    }else if(protocol=="anthropic"){
                        string kind=Text(chunk,"type");var delta=Get(chunk,"delta");
                        if(kind=="content_block_start")Parts(new[]{Get(chunk,"content_block")},reply,thinking,false);
                        if(kind=="content_block_delta"){
                            if(Text(delta,"type")=="thinking_delta"){if(thinking!=null)thinking(Text(delta,"thinking")??"");}
                            else if(Text(delta,"type")=="text_delta")reply.Append(Text(delta,"text"));
                        }
                        if(kind=="message_delta")Finish(Text(delta,"stop_reason"),"end_turn","stop_sequence");
                        if(kind=="message_stop"){finished=true;break;}
                    }else{
                        var candidate=Items(Get(chunk,"candidates")).FirstOrDefault();
                        string reason=Text(candidate,"finishReason");Finish(reason,"STOP");
                        Parts(Get(Get(candidate,"content"),"parts"),reply,thinking,true);
                        if(reason=="STOP")finished=true;
                    }
                }
                if(line==null)break;
            }
            if(!finished)throw new InvalidDataException("模型连接中断，本轮回复未保存。");
            return Reply(reply);
        }
    }
}
