using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
namespace WhaleChat {
 internal sealed partial class NearWindow {
  internal event Action RoleplayChanged;
  string roleEditorToken="none";
  void FillRole(RoleplayDefinition r){
   Get<TextBox>("RoleName").Text=r.Name;Get<TextBox>("RoleIdentity").Text=r.Identity;
   Get<TextBox>("RoleTone").Text=r.Tone;Get<TextBox>("RoleRules").Text=r.Rules;
  }
  void ConfigureRoleplay(CompanionSession session){
   Action refresh=delegate{
    var role=session.ReadRoleplay();roleEditorToken=Roleplay.Token(role);bool open=role!=null&&role.Status!="ended";
    Get<TextBlock>("RoleplayStatus").Text=role==null?"未进入角色":(role.Status=="active"?"正在扮演":role.Status=="paused"?"已暂停，可继续或退出":"已退出，伴侣本体")+" · "+role.Definition.Name;
    if(role!=null)FillRole(role.Definition);
    Get<Button>("DinerPreset").IsEnabled=!open;
    foreach(string name in new[]{"RoleName","RoleIdentity","RoleTone","RoleRules"})Get<TextBox>(name).IsReadOnly=open;
    Get<Button>("StartRole").IsEnabled=!open;Get<Button>("PauseRole").IsEnabled=open&&role.Status=="active";Get<Button>("ResumeRole").IsEnabled=open&&role.Status=="paused";Get<Button>("EndRole").IsEnabled=open;
    var panel=Get<StackPanel>("RoleplayHistory");panel.Children.Clear();
    foreach(var item in session.Snapshot().Where(m=>m.RoleplayEvent!=null).Reverse().Take(20))panel.Children.Add(Wrap(item.When.ToLocalTime().ToString("MM-dd HH:mm")+" · "+item.RoleplayEvent.Definition.Name+" · "+(item.RoleplayEvent.Status=="active"?"进入／继续":item.RoleplayEvent.Status=="paused"?"暂停":"退出")));
    if(role!=null){var transcript=Roleplay.History(session.Snapshot(),role.SessionId);panel.Children.Add(Wrap("本次角色的最近 20 条对话，完整记录保留在聊天记录中："));foreach(var row in transcript.Skip(Math.Max(0,transcript.Count-20)))panel.Children.Add(Wrap((row.Mine?"你：":"她：")+row.Text));}
   };
   Get<Button>("DinerPreset").Click+=delegate{FillRole(WhalePersona.Diner());Get<TextBlock>("RoleplayIssue").Text="已填入食堂设定，点进入角色后开始。";};
   foreach(string operation in new[]{"start","pause","resume","end"}){
    string op=operation;string name=op=="start"?"StartRole":op=="pause"?"PauseRole":op=="resume"?"ResumeRole":"EndRole";
    Get<Button>(name).Click+=delegate{
     try{var definition=op=="start"?new RoleplayDefinition{Name=Get<TextBox>("RoleName").Text.Trim(),Identity=Get<TextBox>("RoleIdentity").Text.Trim(),Tone=Get<TextBox>("RoleTone").Text.Trim(),Rules=Get<TextBox>("RoleRules").Text.Trim()}:null;
      session.ChangeRoleplay(op,definition,roleEditorToken,Guid.NewGuid().ToString("N"));refresh();Get<TextBlock>("RoleplayIssue").Text="角色状态已保存。";if(RoleplayChanged!=null)RoleplayChanged();
     }catch(Exception e){Get<TextBlock>("RoleplayIssue").Text="未改变角色状态："+e.GetBaseException().Message;}
    };
   }
   Get<TabControl>("CharacterTabs").SelectionChanged+=delegate(object sender,SelectionChangedEventArgs e){if(e.Source==Get<TabControl>("CharacterTabs")&&Get<TabItem>("RoleplayTab").IsSelected)refresh();};refresh();
  }
 }
}
