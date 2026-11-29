using System;
using System.Linq;
using System.Runtime.Serialization;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace WhaleChat
{
    [DataContract] public sealed class SyncReceipt
    {
        [DataMember] public string Id, Text, State, UserId, ReplyId;
    }
    [DataContract] public sealed class SyncDeviceReceipt
    {
        [DataMember] public string Id, SourceId, Description, State, ReceiptId, Detail;
    }
    public sealed class SyncTurn
    {
        public string clientRequestId {get;set;}
        public string expectedVersion {get;set;}
        public string text {get;set;}
    }
    public sealed class SyncResult
    {
        public string requestId, state, version, reply, message;
        public int status=200;
    }
    public sealed partial class CompanionSession
    {
        string activeSyncRequest;
        public string SyncVersion {get {lock(gate)return (Messages.FirstOrDefault()?.StoreGeneration??"empty")+":"+(Card.ProfileRevisionId??"initial");}}
        public string SyncState(string sinceVersion)
        {
            lock(gate){
                if(disposed)throw new ObjectDisposedException("CompanionSession");
                string stamp=SyncVersion;
                return new JavaScriptSerializer().Serialize(new {version=stamp,unchanged=stamp==sinceVersion,name=string.IsNullOrWhiteSpace(Card.Deep?.Name)?"DeepSeek娘":Card.Deep.Name,busy=responding || activeSyncRequest!=null,
                    messages=stamp==sinceVersion?new object[0]:Messages.Where(m=>!m.ConsoleEvent && !m.ContextBlocked && ScopePolicy.IsCompanion(m)).Select(m=>(object)new {id=m.MessageId,mine=m.Mine,text=m.Text}).ToArray()});
            }
        }
        SyncResult Result(SyncReceipt r)
        {
            var reply=Messages.FirstOrDefault(m=>m.MessageId==r.ReplyId && !m.ContextBlocked);
            return new SyncResult{requestId=r.Id,state=r.State=="pending" && activeSyncRequest!=r.Id?"interrupted":r.State,
                version=SyncVersion,reply=reply?.Text,status=r.State=="pending" && activeSyncRequest==r.Id?202:200};
        }
        // Reservation is durable before executing a turn. A crash never replays the generator.
        public SyncResult ReserveSyncTurn(SyncTurn input)
        {
            lock(gate){
                if(disposed)throw new ObjectDisposedException("CompanionSession");
                if(input==null || string.IsNullOrWhiteSpace(input.clientRequestId) || input.clientRequestId.Length>128 || string.IsNullOrWhiteSpace(input.text) || input.text.Length>4000)
                    return new SyncResult{status=400,state="invalid",message="请提供请求编号及 1–4000 字正文。"};
                var prior=Messages.FirstOrDefault(m=>m.SyncRequest?.Id==input.clientRequestId);
                if(prior!=null)return prior.SyncRequest.Text==input.text?Result(prior.SyncRequest):new SyncResult{status=409,state="requestConflict",message="请求编号已用于不同正文。"};
                if(input.expectedVersion!=SyncVersion)return new SyncResult{status=409,state="versionConflict",version=SyncVersion,message="会话已更新，请刷新后确认这条新发言。"};
                if(responding || activeSyncRequest!=null)return new SyncResult{status=409,state="busy",message="当前对话尚未结束。"};
                var role=ReadRoleplay();if(role!=null && role.Status!="ended")return new SyncResult{status=409,state="roleplay",message="请先退出临时角色。"};
                var receipt=new SyncReceipt{Id=input.clientRequestId,Text=input.text,State="pending"};
                var next=BeginChange();next.Add(new Message(true,""){ConsoleEvent=true,Scope="companion",SyncRequest=receipt});Commit(next);
                activeSyncRequest=input.clientRequestId;
                return new SyncResult{requestId=input.clientRequestId,state="accepted",version=SyncVersion,status=202};
            }
        }
        public SyncResult FinishSyncTurn(string id)
        {
            lock(gate){
                if(activeSyncRequest==id)activeSyncRequest=null;
                var receipt=Messages.FirstOrDefault(m=>m.SyncRequest?.Id==id)?.SyncRequest;
                return receipt==null?new SyncResult{status=404,state="missing"}:Result(receipt);
            }
        }
        internal void SealSyncExchange(List<Message> messages,string userId)
        {
            var user=messages.FirstOrDefault(m=>m.MessageId==userId);
            if(user?.SyncRequestId==null)return;
            var row=messages.FirstOrDefault(m=>m.SyncRequest?.Id==user.SyncRequestId);
            if(row==null || row.SyncRequest.State!="pending" || activeSyncRequest!=user.SyncRequestId)throw new InvalidOperationException("同步请求已失效。");
            var reply=messages.LastOrDefault(m=>!m.Mine && !m.ConsoleEvent);
            if(reply==null)throw new InvalidOperationException("缺少对话结果。");
            var copy=MessageGraph.Clone(row);copy.SyncRequest.State="completed";copy.SyncRequest.UserId=userId;copy.SyncRequest.ReplyId=reply.MessageId;messages[messages.IndexOf(row)]=copy;
        }
        // Only a local executor may register an actual requested device operation.
        public void RegisterSyncDevice(string id,string sourceId,string description)
        {
            lock(gate){
                if(disposed || responding || string.IsNullOrWhiteSpace(id) || id.Length>128 || string.IsNullOrWhiteSpace(description) || description.Length>240)throw new InvalidOperationException("设备请求无效或会话忙碌。");
                if(!Messages.Any(m=>m.MessageId==sourceId && m.Mine && !m.ConsoleEvent && !m.ContextBlocked && ScopePolicy.IsCompanion(m)))throw new InvalidOperationException("缺少真实用户请求来源。");
                if(Messages.Any(m=>m.SyncDevice?.Id==id))throw new InvalidOperationException("设备操作编号已存在。");
                var next=BeginChange();next.Add(new Message(true,""){ConsoleEvent=true,Scope="companion",SyncDevice=new SyncDeviceReceipt{Id=id,SourceId=sourceId,Description=description,State="pending"}});Commit(next);
            }
        }
        public SyncResult AcknowledgeSyncDevice(string id,string receiptId,string outcome,string detail)
        {
            lock(gate){
                if(disposed)throw new ObjectDisposedException("CompanionSession");
                if(responding || activeSyncRequest!=null)return new SyncResult{status=409,state="busy"};
                var row=Messages.FirstOrDefault(m=>m.SyncDevice?.Id==id);
                if(row==null)return new SyncResult{status=404,state="unregistered",message="没有已登记的设备操作，未宣称完成。"};
                if(string.IsNullOrWhiteSpace(receiptId) || receiptId.Length>128 || string.IsNullOrWhiteSpace(detail) || detail.Length>600 || outcome!="completed" && outcome!="failed")return new SyncResult{status=400,state="missingReceipt",message="缺少有效外设回执，操作仍未确认。"};
                var r=row.SyncDevice;
                if(r.State!="pending")return new SyncResult{status=r.ReceiptId==receiptId && r.State==outcome && r.Detail==detail?200:409,state=r.State,version=SyncVersion};
                if(!Messages.Any(m=>m.MessageId==r.SourceId && !m.ContextBlocked))return new SyncResult{status=409,state="withdrawn"};
                var next=BeginChange();var copy=MessageGraph.Clone(row);copy.SyncDevice.State=outcome;copy.SyncDevice.ReceiptId=receiptId;copy.SyncDevice.Detail=detail;next[next.IndexOf(row)]=copy;Commit(next);
                return new SyncResult{state=outcome,version=SyncVersion};
            }
        }
    }
}
