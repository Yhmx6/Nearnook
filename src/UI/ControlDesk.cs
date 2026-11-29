using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        bool embeddedRole;
        string behaviorAppointmentId;
        bool DeskOpen { get { return Get<DockPanel>("ConsolePage").Visibility == Visibility.Visible; } }

        void InitDesk()
        {
            InitMemorySky();
            Get<Button>("ConsoleOpen").Click += delegate { if(OpenGlassDestination("desk"))return; if (!DeskOpen || ShowingGrowth) { if (request != null) ShowRoleDesk(); else ShowMemory(true); } };
            Get<Button>("BehaviorToggle").Click += delegate { SwitchDesk("BehaviorPage"); FillBehavior(); };
            Get<ComboBox>("RecordPicker").SelectionChanged += delegate { ReadRecord(); };
            Get<Button>("RecordSave").Click += delegate { EditRecord(false); };
            Get<Button>("RecordForget").Click += delegate { EditRecord(true); };
            Get<Button>("RecordLocate").Click += delegate { LocateRecord(); };
            Get<Button>("NewRecord").Click += delegate { AddRecord(); };
            Get<CheckBox>("QuietBox").Click += delegate {
                bool value=Get<CheckBox>("QuietBox").IsChecked==true;
                ChangeData("BehaviorResult",delegate(List<Message> next,Message stamp) { stamp.QuietMode=value; });
                FillBehavior();
            };
            Get<Button>("Schedule").Click += delegate {
                int minutes; string topic=Get<TextBox>("AppointmentTopic").Text.Trim();
                if (!int.TryParse(Get<TextBox>("AppointmentMinutes").Text,out minutes) || minutes<1 || minutes>10080 || topic.Length==0) {
                    Get<TextBlock>("BehaviorResult").Text="请填写话题和 1 至 10080 之间的分钟数。"; return;
                }
                ChangeData("BehaviorResult",delegate(List<Message> next,Message stamp) {
                    if(!FollowUps.Bind(stamp,next,topic))throw new InvalidOperationException("请在话题中写明对应的名字或地点。");
                    var previous=FollowUps.Pending(next);
                    if (previous!=null) next[next.IndexOf(previous)]=previous.WithFollowUpState("replaced");
                    stamp.FollowUpTopic=topic; stamp.FollowUpDue=stamp.When.AddMinutes(minutes); stamp.FollowUpState="pending";
                });
                FillBehavior();
            };
            Get<Button>("CancelDue").Click += delegate {
                try{session.RefreshConversation();}
                catch(Exception e){Get<TextBlock>("BehaviorResult").Text="无法读取当前约定："+e.GetBaseException().Message;return;}
                ChangeData("BehaviorResult",delegate(List<Message> next,Message stamp) {
                    var pending=FollowUps.Current(next);
                    if(pending==null)throw new InvalidOperationException("已没有待回访的约定。");
                    if(pending.MessageId!=behaviorAppointmentId)throw new InvalidOperationException("约定已更新，请核对当前话题。");
                    next[next.IndexOf(pending)]=pending.WithFollowUpState("cancelled");
                }); FillBehavior();
            };
        }

        bool OpenManagementCommand(string text)
        {
            if (text.StartsWith("忘记枝条：") || text.StartsWith("忘记枝条:")) {ShowRoleDesk(); return true;}
            if (new[]{"安静模式","恢复回访","暂停回访","取消回访"}.Contains(text) ||
                System.Text.RegularExpressions.Regex.IsMatch(text,@"^(?:暂停|恢复|结束|取消)(?:摄影|音乐)?心愿$"))
            {SwitchDesk("BehaviorPage"); FillBehavior(); return true;}
            if (!IsMemoryCommand(text)) return false;
            ShowMemory(true);
            Get<TextBlock>("RecordResult").Text="请在控制台选择要管理的记录。";
            return true;
        }

        static bool IsMemoryCommand(string text)
        {
            return new[]{"记住","忘记","更正记忆","忘记记忆","忘记枝条","永久记住","永远记住","一定要记住"}
                .Any(verb=>text.StartsWith(verb+"：") || text.StartsWith(verb+":"));
        }

        void SwitchDesk(string page)
        {
            if (connectionTest!=null && page!="ApiPanel") connectionTest.Cancel();
            if (page!=null && !embeddedRole && near!=null) near.View.Close();
            if (page!=null && Searching) ToggleSearch(false);
            if (embeddedRole && page!="RolePage") {
                Get<ContentControl>("RoleHost").Content=null;
                near.View.Close(); near=null; embeddedRole=false;
            }
            bool open=page!=null;
            Get<TextBlock>("WorkbenchTitle").Visibility=page=="RolePage"?Visibility.Collapsed:Visibility.Visible;
            Get<DockPanel>("ConsolePage").Visibility=open?Visibility.Visible:Visibility.Collapsed;
            foreach (var name in new[]{"MemoryPanel","BehaviorPage","ApiPanel","RolePage","SkyPage"}){
                var panel=Get<FrameworkElement>(name);
                bool entering=name==page && panel.Visibility!=Visibility.Visible;
                panel.Visibility=name==page?Visibility.Visible:Visibility.Collapsed;
#if DESKTOP_GLASS
                // Dock transitions are applied when the WebView section and native page agree.
                if(glassReady && !companionUi && Get<ContentControl>("GlassHost").IsVisible)entering=false;
#endif
                if(entering)NativeTheme.Reveal(panel);
            }
#if DESKTOP_GLASS
            // Commit the dock header in the same layout pass as its native content.
            // Closing the dock is handled by the destination navigation.
            if (open && glassReady && !companionUi && Get<ContentControl>("GlassHost").IsVisible)
                SyncDeskSection();
#endif
            Get<Border>("ChatHeader").Visibility=open?Visibility.Collapsed:Visibility.Visible;
            transcript.Visibility=open?Visibility.Collapsed:Visibility.Visible;
            if (page!="ApiPanel") Get<PasswordBox>("ApiKey").Clear();
            UpdatePage(); UpdateEditor();
            foreach (var pair in new[]{new[]{"MemoryToggle","MemoryPanel"},new[]{"SkyToggle","SkyPage"},new[]{"NearToggle","RolePage"},new[]{"BehaviorToggle","BehaviorPage"},new[]{"ApiToggle","ApiPanel"}}) {
                var button=Get<Button>(pair[0]);
                button.Background=pair[1]==page ? OutBubble : System.Windows.Media.Brushes.Transparent;
                button.SetResourceReference(Button.ForegroundProperty,pair[1]==page ? "AccentInk" : Ink);
            }
            if (!open) draft.Focus();
        }

        void ShowRoleDesk()
        {
            if (!readable || awaitingSave!=null) return;
            SwitchDesk("RolePage");
            if (embeddedRole) return;
            if (near!=null) near.View.Close();
            near=new NearWindow(View,session,GlassWorkbench);
            near.OpenBooks=OpenGlassBooks;
            near.RoleplayChanged+=RoleChanged;
            var editor=near;
            var layout=(UIElement)editor.View.Content;
            editor.View.Content=null;
            Get<ContentControl>("RoleHost").Content=layout;
            embeddedRole=true;
            editor.ShowConfiguration();
            var tabs=(TabControl)editor.View.FindName("CharacterTabs");
            tabs.SelectionChanged+=delegate(object sender,SelectionChangedEventArgs args){if(args.OriginalSource==tabs && embeddedRole)UpdatePage();};
            editor.ThinkingChanged+=ChangeThinking;
            editor.RemoveOwnEvidence+=delegate(string evidenceId) {
                ChangeData("RoleResult",delegate(List<Message> next,Message stamp) {
                    if(!OwnTaste.Revoke(next,evidenceId)) throw new InvalidOperationException("这条依据已移除，请重新查看。");
                    stamp.ResetsModelContext=true;
                },true);
                editor.Refresh();
            };
            // The role XAML names are registered on the original Window.
            var branch=(Button)editor.View.FindName("ForgetBranch");
            var pick=(ComboBox)editor.View.FindName("BranchPick");
            string confirming=null;
            pick.SelectionChanged+=delegate {confirming=null; branch.Content="移除选中枝条";};
            branch.Click+=delegate {
                string name=pick.SelectedItem as string;
                if (name==null) return;
                if (confirming!=name) {
                    confirming=name; branch.Content="确认移除";
                    Get<TextBlock>("RoleResult").Text="再次点击会移除「"+name+"」的成长记录及关联心愿。";
                    return;
                }
                confirming=null; branch.Content="移除选中枝条";
                ChangeData("RoleResult",delegate(List<Message> next,Message stamp) {
                    var action=new Message(true,"忘记枝条："+name);
                    CharacterState.ForgetBranch(action,next);
                    if (action.ResetsModelContext!=true) throw new InvalidOperationException("枝条已变化，请重新选择。");
                    stamp.ResetsModelContext=true;
                });
            };
            editor.Refresh(); UpdateEditor();
            editor.SetThinking(thinkingStatus,turnThinking.ToString()); editor.SetActivity(activity);
        }

        bool ChangeData(string status,Action<List<Message>,Message> change,bool editsMemory=false)
        {
            var label=Get<TextBlock>(status);
            try {
                if (!readable || (request!=null && !editsMemory) || awaitingSave!=null) throw new InvalidOperationException("请先完成当前聊天的发送或保存。");
                var next=session.BeginChange();
                var stamp=new Message(true,""){ConsoleEvent=true};
                change(next,stamp);
                if (stamp.ResetsModelContext==true || stamp.QuietMode.HasValue || stamp.FollowUpDue.HasValue || stamp.MemoryTier!=null || stamp.PreferenceKey!=null)
                    next.Add(stamp);
                session.Commit(next);
                if (editsMemory && request!=null) session.Interrupt("记忆已变更，取消旧请求",DateTime.UtcNow);
                UpdateFollowUp(); Render();
                label.Text="已保存。"; return true;
            } catch(Exception e) {label.Text="未保存："+e.GetBaseException().Message; return false;}
        }

        sealed class Record
        {
            internal Message Row;
            internal bool Preference;
            public override string ToString() { return Preference ? "偏好 · "+Row.PreferenceKey+" · "+Row.DisplayValue : (Row.MemoryTier=="permanent"?"永久":Row.MemoryTier=="recent"?"近期":"长期")+" · "+Row.MemoryName; }
        }
        Record Selected {get {return Get<ComboBox>("RecordPicker").SelectedItem as Record;}}
        void RefreshRecords()
        {
            var picker=Get<ComboBox>("RecordPicker");
            picker.ItemsSource=SkyMemoryRows().Select(m=>new Record{Row=m})
                .Concat(PreferenceMemory.Entries(history).Select(m=>new Record{Row=m,Preference=true})).OrderByDescending(r=>r.Row.When).ToList();
            if (picker.Items.Count>0) picker.SelectedIndex=0;
            ReadRecord();
        }
        void ReadRecord()
        {
            var r=Selected;
            Get<TextBox>("RecordSource").Text=r==null?"暂无记录":r.Row.ConsoleEvent?"来源：控制台手动添加":PreferenceMemory.Source(r.Row);
            Get<TextBox>("RecordValue").Text=r==null?"":r.Preference?r.Row.PreferenceValue:r.Row.MemoryNote;
            Get<CheckBox>("RecordDislike").Visibility=r!=null && r.Preference?Visibility.Visible:Visibility.Collapsed;
            Get<CheckBox>("RecordDislike").IsChecked=r!=null && r.Row.Disliked;
            foreach (var n in new[]{"RecordSave","RecordForget","RecordLocate"}) Get<Button>(n).IsEnabled=r!=null && (n!="RecordLocate" || !r.Row.ConsoleEvent);
            Get<Button>("RecordForget").Content="忘记此条";
        }
        void LocateRecord()
        {
            var r=Selected;
            if(r==null || r.Row.ConsoleEvent) return;
            var chat=history.Where(m=>!m.ConsoleEvent).ToList();
            int index=chat.IndexOf(r.Row);
            if(index<0) return;
            var context=chat.Skip(Math.Max(0,index-2)).Take(Math.Min(index,2)+3);
            Get<TextBox>("RecordSource").Text=string.Join("\n",context.Select(m=>(m==r.Row?"▶ ":"")+(m.Mine?"你":"DeepSeek娘")+" · "+PreferenceMemory.Source(m)));
        }
        void EditRecord(bool forget)
        {
            var r=Selected;
            if (r==null) return;
            var button=Get<Button>("RecordForget");
            if (forget && !Equals(button.Content,"确认忘记")) {button.Content="确认忘记"; return;}
            string value=Get<TextBox>("RecordValue").Text.Trim();
            bool dislike=Get<CheckBox>("RecordDislike").IsChecked==true;
            if (!ChangeData("RecordResult",delegate(List<Message> next,Message stamp) {
                int i=next.IndexOf(r.Row);
                if (i<0) throw new InvalidOperationException("记录已变化，请重新选择。");
                if (!forget && value.Length==0) throw new InvalidOperationException("请填写内容。");
                var revised=r.Row.Copy();
                if (r.Preference) {
                    if(forget) revised=r.Row.WithoutPreference();
                    else {
                        if(next.Any(m=>m!=r.Row && m.PreferenceKey==r.Row.PreferenceKey && m.PreferenceValue==value))
                            throw new InvalidOperationException("同一类别已有这个值。");
                        if(value!=revised.PreferenceValue || dislike!=revised.Disliked) revised.Mentions=1;
                        revised.PreferenceValue=value; revised.Disliked=dislike;
                    }
                } else if (forget) {revised.MemoryTier="removed"; revised.MemoryName=revised.MemoryNote=revised.MemoryDate=null;}
                else {
                    var validate=new Message(true,"更正记忆："+revised.MemoryName+"="+value);
                    string result=MemoryCycle.Respond(validate,new List<Message>(next));
                    if(validate.MemoryTier==null) throw new InvalidOperationException(result);
                    revised.MemoryNote=value; revised.MemoryLastUsed=stamp.When;
                }
                IdentityLedger.Revise(next,Guid.NewGuid().ToString("N"),r.Preference?r.Row.PreferenceId:r.Row.MemoryId,r.Row.Revision,value,forget,dislike);
            },true)) return;
            ShowMemory(true);
        }
        void AddRecord()
        {
            string name=Get<TextBox>("NewName").Text.Trim(), value=Get<TextBox>("NewValue").Text.Trim();
            bool pref=Get<ComboBox>("NewKind").SelectedIndex==1;
            if (!ChangeData("RecordResult",delegate(List<Message> next,Message stamp) {
                if(name.Length==0 || value.Length==0 || name.Contains("=")) throw new InvalidOperationException("请填写名称和内容。");
                if(pref) {
                    if(PreferenceMemory.Entries(next).Any(m=>m.PreferenceKey==name && m.PreferenceValue==value)) throw new InvalidOperationException("偏好已存在。");
                    stamp.PreferenceKey=name; stamp.PreferenceValue=value; stamp.Mentions=1;
                } else {
                    if(session.ReadArchive().Any(m=>m.MemoryName==name)) throw new InvalidOperationException("名称已存在，请选择更正。");
                    var entry=new Message(true,"永久记住："+name+"="+value);
                    string result=MemoryCycle.Respond(entry,next);
                    if(entry.MemoryTier==null) throw new InvalidOperationException(result);
                    stamp.MemoryName=entry.MemoryName; stamp.MemoryNote=entry.MemoryNote; stamp.MemoryTier=entry.MemoryTier; stamp.MemoryDate=entry.MemoryDate;
                }
            })) return;
            Get<TextBox>("NewName").Clear();Get<TextBox>("NewValue").Clear(); ShowMemory(true);
        }
        void FillBehavior()
        {
            Get<CheckBox>("QuietBox").IsChecked=FollowUps.Quiet(history);
            var due=FollowUps.Current(history);
            behaviorAppointmentId=due==null?null:due.MessageId;
            Get<TextBlock>("AppointmentInfo").Text=due==null?"暂无回访约定":(due.FollowUpState=="needs-clarification"?"待确认 · ":"")+FollowUps.Describe(due);
            Get<Button>("CancelDue").IsEnabled=due!=null;
            var list=Get<StackPanel>("WishControls"); list.Children.Clear();
            foreach(var row in CompanionWishes.Records(history).GroupBy(CompanionWishes.Key).Select(g=>g.Last())) {
                string state=CompanionWishes.State(row,DateTime.UtcNow);
                list.Children.Add(new TextBlock{Text=CompanionWishes.Title(row)+" · "+CompanionWishes.Label(state),TextWrapping=TextWrapping.Wrap});
                if(row.WishQuote!=null) list.Children.Add(new TextBlock{Text="她在 "+row.When.ToLocalTime().ToString("M月d日 HH:mm")+" 的回复中说起",TextWrapping=TextWrapping.Wrap});
                if(state!="paused" && state!="open" && state!="asked") continue;
                var actions=new WrapPanel(); list.Children.Add(actions);
                foreach(string action in new[]{state=="paused"?"恢复":"暂停","结束"}) {
                    var b=new Button{Content=action,Margin=new Thickness(2)};
                    b.Click+=delegate {ChangeData("BehaviorResult",delegate(List<Message> next,Message stamp) {
                        CompanionWishes.SetFromConsole(next,row,action=="暂停"?"paused":action=="恢复"?"open":"done",stamp.When);
                    }); FillBehavior();}; actions.Children.Add(b);
                }
            }
            if(list.Children.Count==0) list.Children.Add(new TextBlock{Text="暂无心愿"});
        }
    }
}
