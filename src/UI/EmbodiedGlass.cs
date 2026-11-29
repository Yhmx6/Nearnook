#if DESKTOP_GLASS
using System;
using System.Collections.Generic;
using System.IO;

namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        bool SpeechTestDriver {
            get {
                var root=Environment.GetEnvironmentVariable("WHALECHAT_TEST_ROOT");
                return Environment.GetEnvironmentVariable("WHALECHAT_SPEECH_DRIVER")=="deterministic" && !string.IsNullOrEmpty(root) &&
                    Path.GetFullPath(store.DataDirectory).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
            }
        }
        bool GlassSpeechMessage(string action,Dictionary<string,string> data)
        {
            if(action!="speechStart" && action!="speechReceipt")return false;
            Func<string,string> get=key=>data.ContainsKey(key)?data[key]:null;
            string run=get("runId"),id=get("messageId");
            try {
                if(!readable || awaitingSave!=null)throw new InvalidOperationException("当前存档暂不可写，朗读已停止。");
                Message receipt;
                if(action=="speechStart"){
                    if(request!=null || DeskOpen)throw new InvalidOperationException("请回到空闲聊天后朗读。");
                    receipt=session.StartSpeech(id,get("text"),run);
                }else{
                    int offset;if(!int.TryParse(get("length"),out offset))throw new ArgumentException("无效朗读位置。");
                    receipt=session.RecordSpeech(id,run,offset,get("state"));
                }
                PostGlass(new {kind="speechReceipt",action,requestState=get("state"),runId=run,id,ok=true,length=receipt.SpokenLength,state=receipt.SpeechState,interrupted=receipt.SpeechInterrupted});
            }catch(Exception error){PostGlass(new {kind="speechReceipt",action,requestState=get("state"),runId=run,id,ok=false,text="朗读回执未保存："+error.GetBaseException().Message});}
            return true;
        }
    }
}
#endif
