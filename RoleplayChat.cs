using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
namespace WhaleChat {
 public sealed partial class ChatWindow {
  Message pendingRoleUser,pendingRoleAnswer;string pendingRoleToken;
  void RoleChanged(){awaitingSave=null;pendingRoleUser=pendingRoleAnswer=null;UpdateEditor();UpdateFollowUp();}
  void UpdateRoleBanner(){
   var role=session.ReadRoleplay();bool open=role!=null&&role.Status!="ended";
   Get<TextBlock>("RoleBanner").Text=open?(role.Status=="active"?"正在扮演 · ":"上次角色已暂停 · ")+role.Definition.Name+"。剧情独立保存，退出后恢复现实主动活动。":"伴侣本体 · 临时角色可在控制台的角色页设置";
   Get<Button>("ExitRole").Visibility=open?Visibility.Visible:Visibility.Collapsed;
  }
  async Task SubmitIsolated(Message user){
   if(draftPhotos!=null){Report("临时角色首版只支持文字，请先移除照片。",new InvalidOperationException("未发送图片。"),false);return;}
   var role=session.ReadRoleplay();string token=Roleplay.Token(role);IDisposable turn;
   try{turn=session.BeginTurn();}catch(Exception e){Report("当前还不能开始角色对话。",e,false);return;}
   using(turn){
    Message answer=null;
    if(pendingRoleUser!=null&&pendingRoleUser.Text==user.Text&&pendingRoleToken==token){user=pendingRoleUser;answer=pendingRoleAnswer;}
    if(answer==null){
     var boundary=MixedIntent.Read(user.Text);
     string response=boundary==null?null:"好，这一段我先停下。";
     if(user.Text.Contains("戏外")||new[]{"你是AI吗","你是 AI 吗","你是人吗","你的真实身份"}.Contains(user.Text.TrimEnd('？','?','。')))response=CompanionProfiles.Respond(user.Text,card);
     if(user.Scope=="unknown")response="这一条混合了剧情与戏外内容，我先独立保存，不据此修改伴侣记忆。请把希望用于平时相处的反馈另发一条，并勾选“戏外交流”。";
     if(response==null&&settings.Enabled){
      request=session.BeginRequest();var owner=request;UpdateEditor();
      settings.RequestScope=user.Scope;settings.RoleplaySessionId=user.RoleplaySessionId;settings.RoleplayContext=Roleplay.Prompt(role);settings.SemanticHits=null;settings.TurnImages=null;
      try{response=await api.CompleteAsync(settings,user.Text,session.Snapshot(),owner.Token);owner.Token.ThrowIfCancellationRequested();session.RequireRoleToken(token);if(closed)return;}
      catch(OperationCanceledException e){if(!closed)Report("角色请求已取消或状态已改变，旧回复未保存。",e,false);return;}
      catch(Exception e){if(!closed)Report("角色回复失败，草稿已保留。",e,false);return;}
      finally{settings.RequestScope=settings.RoleplaySessionId=settings.RoleplayContext=null;session.EndRequest(owner);request=null;if(!closed)UpdateEditor();}
     }
     if(response==null)response="当前扮演“"+role.Definition.Name+"”。这句已作为剧情记录；本地模式只提供简短回应，开放式演绎需要配置模型。";
     answer=new Message(false,response){Scope=user.Scope,RoleplaySessionId=user.RoleplaySessionId,ContextSources=new[]{user.MessageId+"@input"}};
    }
    try{session.CommitRoleplayTurn(user,answer,token);}
    catch(OperationCanceledException e){Report("角色状态已改变，旧回复未保存。",e,false);return;}
    catch(Exception e){pendingRoleUser=user;pendingRoleAnswer=answer;pendingRoleToken=token;Report("角色对话未保存，草稿已保留；可重试或退出角色。",e,false);return;}
    pendingRoleUser=pendingRoleAnswer=null;Get<DockPanel>("Notice").Visibility=Visibility.Collapsed;Get<CheckBox>("OutsideRole").IsChecked=false;draft.Clear();ToggleSearch(false);UpdateFollowUp();
   }
  }
 }
}
