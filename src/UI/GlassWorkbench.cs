using System;
using System.Collections.Generic;
using System.Linq;

namespace WhaleChat
{
    public sealed partial class CompanionSession
    {
        // The same gate as scheduler writes; validate and commit one coherent snapshot.
        internal string ChangeGlassWorkbench(string action, string value, string pageId, string command, string target, string revision, string note)
        {
            lock(gate) {
                if(disposed)throw new ObjectDisposedException("CompanionSession");
                if(responding)throw new InvalidOperationException("请等待当前对话结束后再保存。");
                RefreshConversation();
                if(action=="toggleJournalPause") {
                    if(value!="true" && value!="false")throw new InvalidOperationException("请选择自动入册状态。");
                    SetJournalPaused(value=="true");return value=="true"?"已暂停自动整理照片手记":"已恢复自动整理照片手记";
                }
                if(action=="withdrawAlbumPhoto") {
                    if(!OpenBooks().Album.Any(p=>p.Source.MessageId==value))throw new InvalidOperationException("这页照片手记已变更，请重新打开。");
                    WithdrawPhoto(value);return "已撤回此照片及相关手记";
                }
                if(action=="omitDiaryPassage") {
                    if(!OpenBooks().Diary.Any(p=>p.SourceId==value))throw new InvalidOperationException("这段日记已移除或变更。");
                    OmitDiaryPassage(value);return "已移除此段日记";
                }
                if(action=="growthAction") {
                    if(!new[]{"approve","reject","undo","exclude"}.Contains(command))throw new InvalidOperationException("无法识别此成长操作。");
                    CorrectGrowth(command,target,revision,string.IsNullOrWhiteSpace(note)?null:note.Trim());return "已保存成长修订";
                }
                var next=BeginChange();
                if(action=="addDiaryNote" || action=="saveReadingComment") {
                    string text=(value??"").Trim();
                    if(text.Length==0 || text.Length>600)throw new InvalidOperationException("请填写 1–600 字。");
                    var user=new Message(true,action=="addDiaryNote"?"记进日记："+text:text){Scope="companion"};
                    if(action=="addDiaryNote") {
                        var reply=PersonalBooks.Respond(user,next);
                        if(reply==null)throw new InvalidOperationException("请先结束临时角色，再把这段话留进陪伴日记。");
                        next.Add(user);next.Add(new Message(false,reply){Scope="companion"});
                        CommitExchange(next,user.MessageId);return "已留进今天日记";
                    }
                    if(!SlowReading.Pages(next).Any(m=>m.MessageId==pageId && !m.ContextBlocked))throw new InvalidOperationException("这段阅读已变更，请重新打开。");
                    user.ReadingComment=pageId;next.Add(user);Commit(next);return "已保存阅读批注";
                }
                if(action=="readingRhythm") {
                    var stamp=new Message(true,""){ConsoleEvent=true,Scope="companion"};
                    switch(value) {
                        case "daily":stamp.ReadingFrequency="daily";break;
                        case "default":stamp.ReadingFrequency="occasionally";break;
                        case "muteToday":stamp.ReadingMute="today";break;
                        case "unmute":stamp.ReadingMute="open";break;
                        default:throw new InvalidOperationException("请选择有效的共读节奏。");
                    }
                    next.Add(stamp);Commit(next);return "已更新共读节奏";
                }
                throw new InvalidOperationException("无法识别此手记操作。");
            }
        }
    }
#if DESKTOP_GLASS
    public sealed partial class ChatWindow
    {
        readonly Dictionary<string,object> glassWorkbenchReceipts=new Dictionary<string,object>();
        bool GlassWorkbenchMessage(string action, Dictionary<string,string> data)
        {
            if(!new[]{"toggleJournalPause","withdrawAlbumPhoto","omitDiaryPassage","addDiaryNote","saveReadingComment","readingRhythm","growthAction"}.Contains(action))return false;
            Func<string,string> get=key=>data.ContainsKey(key)?data[key]:null;
            string id=get("requestId");
            object prior;
            if(id!=null && glassWorkbenchReceipts.TryGetValue(id,out prior)){PostGlass(prior);return true;}
            object receipt;bool changed=false;
            try {
                if(!readable || request!=null || awaitingSave!=null || DeskOpen)throw new InvalidOperationException("请先完成当前聊天或保存，再进行此操作。");
                var text=session.ChangeGlassWorkbench(action,get("value"),get("pageId"),get("command"),get("target"),get("revision"),get("note"));
                receipt=new {kind="workbenchResult",requestId=id,action,ok=true,text};
                changed=true;
                glassHistoryDirty=true;glassProfileDirty=true;
            } catch(Exception error) {
                receipt=new {kind="workbenchResult",requestId=id,action,ok=false,text="未保存："+error.GetBaseException().Message};
            }
            if(id!=null){if(glassWorkbenchReceipts.Count>=128)glassWorkbenchReceipts.Clear();glassWorkbenchReceipts[id]=receipt;}
            PostGlass(receipt);
            // A display refresh failure must never report an already committed edit as unsaved.
            if(changed){try{UpdateFollowUp();Render();}catch(Exception error){System.Diagnostics.Trace.WriteLine(error);}}
            NotifyGlass(false);return true;
        }
    }
#endif
}
