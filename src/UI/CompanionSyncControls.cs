using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        CompanionSyncServer companionSync;
        int companionSyncEpoch;
        bool syncSubmitting;
        void InitCompanionSync()
        {
            var panel=(StackPanel)Get<TextBlock>("QwenStatus").Parent;
            var enable=new CheckBox{Content="开启双端接续",Margin=new Thickness(0,16,0,6)};
            var lan=new CheckBox{Content="允许同一局域网的手机连接",Margin=new Thickness(0,0,0,6)};
            var status=new TextBlock{Text="已关闭 · 开启后生成本次配对链接",TextWrapping=TextWrapping.Wrap};status.SetResourceReference(TextBlock.ForegroundProperty,"SecondaryInk");
            var copy=new Button{Content="复制配对链接",IsEnabled=false,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,8,0,4)};
            var preview=new Button{Content="页内预览双端接续",IsEnabled=false,HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,4,0,8)};
            preview.Click+=delegate{OpenSyncPreview();};panel.Children.Add(preview);
            panel.Children.Add(enable);panel.Children.Add(lan);panel.Children.Add(status);panel.Children.Add(copy);
            Action restart=()=>{
                CloseSyncPreview();preview.IsEnabled=false;
                int epoch=++companionSyncEpoch;
                companionSync?.Dispose();companionSync=null;copy.IsEnabled=false;
                if(enable.IsChecked!=true){status.Text="已关闭 · 旧配对链接已失效";return;}
                try{
                    string html;
                    using(var reader=new StreamReader(typeof(ChatWindow).Assembly.GetManifestResourceStream("WhaleChat.Companion.html")))html=reader.ReadToEnd();
                    companionSync=new CompanionSyncServer(session,input=>View.Dispatcher.InvokeAsync(()=>SubmitSync(input,epoch)).Task.Unwrap(),html,lan.IsChecked==true);
                    status.Text=(lan.IsChecked==true?"局域网文字接续 · 仅用于可信私有网络，链路未加密":"仅本机文字接续")+"\n端口 "+companionSync.Port+" · 关闭即撤销配对";copy.IsEnabled=true;preview.IsEnabled=GlassWorkbench;
                }catch(Exception e){status.Text="未开启："+e.GetBaseException().Message;enable.IsChecked=false;}
            };
            enable.Checked+=delegate{restart();};enable.Unchecked+=delegate{restart();};lan.Checked+=delegate{restart();};lan.Unchecked+=delegate{restart();};
            copy.Click+=delegate{if(companionSync!=null)try{Clipboard.SetText(companionSync.PairingLink);status.Text="配对链接已复制 · 请只交给你自己的设备";}catch{status.Text="剪贴板暂不可用，请稍后再试。";}};
            View.Closed+=delegate{CloseSyncPreview();companionSync?.Dispose();};
        }
        async Task<SyncResult> SubmitSync(SyncTurn input,int epoch)
        {
            // Replays may be answered while the desktop is busy; new requests may not take its draft.
            if(closed || companionSync==null || epoch!=companionSyncEpoch)return new SyncResult{status=503,state="closed",message="双端接续已关闭。"};
            if(input!=null && session.Snapshot().Exists(m=>m.SyncRequest?.Id==input.clientRequestId))return session.ReserveSyncTurn(input);
            if(!readable || settingsUnreadable || request!=null || awaitingSave!=null || syncSubmitting || session.IsResponding || !string.IsNullOrWhiteSpace(draft.Text) || draftPhotos!=null)
                return new SyncResult{status=409,state="busy",message="桌面正在输入或处理请求，请稍后再试。"};
            var classified=input==null?null:ScopePolicy.Classify(input.text??"",session.ReadRoleplay(),false);
            if(classified!=null && (!ScopePolicy.IsCompanion(classified) || classified.Text!=input.text))return new SyncResult{status=409,state="scope",message="手机端只接续当前陪伴会话。"};
            var receipt=session.ReserveSyncTurn(input);if(receipt.state!="accepted")return receipt;
            syncSubmitting=true;
            try{await SubmitTurn(null,null,input);}catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
            finally{receipt=session.FinishSyncTurn(input.clientRequestId);syncSubmitting=false;awaitingSave=null;UpdateEditor();}
            return receipt;
        }
    }
}
