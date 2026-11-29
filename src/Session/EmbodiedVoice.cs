using System;
using System.Linq;

namespace WhaleChat
{
    // Delivery is distinct from authored text. Only engine-confirmed UTF-16 boundaries count.
    public static class EmbodiedVoice
    {
        public static int Boundary(string text,int offset)
        {
            text=text??"";
            offset=Math.Max(0,Math.Min((text??"").Length,offset));
            if(offset>0 && offset<text.Length && char.IsHighSurrogate(text[offset-1]) && char.IsLowSurrogate(text[offset]))offset--;
            return offset;
        }
        public static string HeardText(Message row)
        {
            if(row.Mine || string.IsNullOrEmpty(row.SpeechState) || row.SpeechState=="completed")return row.Text;
            return (row.Text??"").Substring(0,Boundary(row.Text,row.SpokenLength));
        }
        public static string ContextText(Message row)
        {
            string heard=HeardText(row);
            if(row.Mine || string.IsNullOrEmpty(row.SpeechState) || row.SpeechState=="completed")return heard;
            return heard+"\n[语音交付已中断：仅上面的前缀有已播放回执；后续内容未确认送达，不得假定用户听过，也不得据此推断用户已同意。]";
        }
    }

    public sealed partial class CompanionSession
    {
        string speechRun,speechMessage;
        public Message StartSpeech(string messageId,string expectedText,string runId)
        {
            lock(gate){
                if(disposed || responding)throw new InvalidOperationException("请等待当前对话结束。");
                if(string.IsNullOrWhiteSpace(runId) || runId.Length>80)throw new ArgumentException("缺少朗读标识。");
                RefreshConversation();
                if(FollowUps.Quiet(Messages))throw new InvalidOperationException("安静模式下不朗读。");
                var row=Messages.FirstOrDefault(m=>m.MessageId==messageId && !m.Mine && !m.ConsoleEvent && !m.ContextBlocked);
                if(row==null || row.Text!=expectedText || string.IsNullOrWhiteSpace(row.Text))throw new InvalidOperationException("这条回复已变更，请重新打开。");
                if(row.SpeechRunId==runId)return row.Copy();
                var copy=row.Copy();copy.SpeechRunId=runId;copy.SpokenLength=0;
                // An unfinished delivery is already conservative on disk, even after a crash.
                copy.SpeechState="interrupted";copy.SpeechInterrupted=true;
                var next=BeginChange();next[next.IndexOf(row)]=copy;Commit(next);
                speechRun=runId;speechMessage=messageId;return copy.Copy();
            }
        }
        public Message RecordSpeech(string messageId,string runId,int length,string state)
        {
            lock(gate){
                var row=Messages.FirstOrDefault(m=>m.MessageId==messageId);
                if(row==null || row.Mine || row.SpeechRunId!=runId)throw new InvalidOperationException("朗读回执已失效。");
                // A stopped run is terminal: late boundary/end callbacks cannot promote it.
                if(responding || speechRun!=runId || speechMessage!=messageId)return row.Copy();
                if(state!="progress" && state!="completed" && state!="interrupted")throw new ArgumentException("无效朗读状态。");
                if(length<row.SpokenLength || length>row.Text.Length || length<0 || (state=="completed" && length!=row.Text.Length))throw new ArgumentException("无效已读位置。");
                var copy=row.Copy();copy.SpokenLength=EmbodiedVoice.Boundary(row.Text,length);
                copy.SpeechState=state=="completed"?"completed":"interrupted";copy.SpeechInterrupted=state!="completed";
                if(copy.SpokenLength!=row.SpokenLength || copy.SpeechState!=row.SpeechState){
                    var next=BeginChange();next[next.IndexOf(row)]=copy;Commit(next);
                }
                if(state!="progress"){speechRun=null;speechMessage=null;}
                return copy.Copy();
            }
        }
        void SealSpeech(){speechRun=null;speechMessage=null;}
    }
}
