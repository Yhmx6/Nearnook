using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        bool ShowingGrowth {get{return embeddedRole && near!=null && Get<DockPanel>("RolePage").Visibility==Visibility.Visible && ((TabItem)near.View.FindName("TimelineTab")).IsSelected;}}
        bool indexExpanded, glanceRequested, indexReadable;
        PersonalBooks indexedBooks;
        List<Message> indexedHistory;
        long indexStamp=-1;
        DateTime indexDay;
        string indexNeedle;

        void InitDesktopIndex()
        {
            Get<Button>("BooksNav").Click+=delegate { if(!OpenGlassBooks() && readable) BooksView.Open(View,session,false); };
            Get<Button>("GrowthNav").Click+=delegate {
                if(OpenGlassDestination("growth"))return;
                if(!readable || awaitingSave!=null) return;
                ShowRoleDesk();
                if(embeddedRole) ((TabItem)near.View.FindName("TimelineTab")).IsSelected=true;
            };
            Get<Button>("IndexToggle").Click+=delegate {
                indexExpanded=true;
                UpdateIndexLayout();
                Get<TextBox>("IndexQuery").Focus();
            };
            Get<Button>("IndexBack").Click+=delegate { CloseDesktopIndex(); };
            Get<Button>("GlanceToggle").Click+=delegate { glanceRequested=!glanceRequested;UpdateGlanceVisibility(); };
            Get<TextBox>("IndexQuery").TextChanged+=delegate { RefreshDesktopIndex(false); };
        }

        void CloseDesktopIndex()
        {
            indexExpanded=false;
            UpdateIndexLayout();
            draft.Focus();
        }

        void UpdateIndexLayout()
        {
            double width=Get<DockPanel>("DesktopShell").ActualWidth;
            bool wide=width>=820;
            if(wide || DeskOpen) indexExpanded=false;
            bool show=!DeskOpen && (wide || indexExpanded);
            var panel=Get<Border>("RecordIndex");
            panel.Width=wide ? Math.Min(245,width*0.22) : double.NaN;
            // Below 820 the index replaces the right pane and takes the remaining client area.
            DockPanel.SetDock(panel,wide ? Dock.Left : Dock.Top);
            if(!wide && show) panel.Height=Math.Max(120,Get<DockPanel>("DesktopShell").ActualHeight-
                (width<640?Get<Border>("NavRail").ActualHeight:0));
            else panel.Height=double.NaN;
            panel.Visibility=show?Visibility.Visible:Visibility.Collapsed;
            Get<Grid>("MainContent").Visibility=indexExpanded?Visibility.Collapsed:Visibility.Visible;
            Get<Button>("IndexToggle").Visibility=wide?Visibility.Collapsed:Visibility.Visible;
            Get<Button>("IndexBack").Visibility=indexExpanded?Visibility.Visible:Visibility.Collapsed;
            Get<Button>("GlanceToggle").Visibility=width>=980?Visibility.Visible:Visibility.Collapsed;
            if(show) RefreshDesktopIndex(false);
        }

        static bool IndexableMessage(Message m)
        {
            return !m.ConsoleEvent && !m.ContextBlocked && m.MemoryTier!="removed" && ScopePolicy.IsCompanion(m);
        }

        void RefreshDesktopIndex(bool force)
        {
            if(Get<Border>("RecordIndex").Visibility!=Visibility.Visible) return;
            string needle=Get<TextBox>("IndexQuery").Text.Trim();
            long stamp;
            try {stamp=session.BooksChangedAt;}
            catch(UnauthorizedAccessException){stamp=-1;}
            catch(IOException){stamp=-1;}
            DateTime today=DateTime.Today;
            bool recordsChanged=indexedBooks==null || indexStamp!=stamp || indexDay!=today ||
                                indexedHistory!=history || indexReadable!=readable;
            if(!force && !recordsChanged && needle==indexNeedle) return;
            var list=Get<StackPanel>("IndexRows");list.Children.Clear();
            indexNeedle=needle;indexDay=today;indexReadable=readable;indexedHistory=history;indexStamp=stamp;
            if(!readable){indexedBooks=null;list.Children.Add(Label("记录暂时不可读",13,Muted));return;}
            try { if(recordsChanged) indexedBooks=session.OpenBooks(); }
            catch(Exception ex){
                if(!(ex is IOException || ex is UnauthorizedAccessException || ex is System.Runtime.Serialization.SerializationException))throw;
                indexedBooks=null;list.Children.Add(Label("记录暂时不可读",13,Muted));return;
            }
            var visible=history.Where(IndexableMessage);
            if(needle.Length==0){
                var last=visible.LastOrDefault();
                AddIndexRow("DeepSeek娘",last==null?"开始聊天":last.Text,delegate{CloseDesktopIndex();if(Searching)ToggleSearch(false);});
            }
            foreach(var leaf in indexedBooks.Album.Where(x=>MatchesIndex(x.Label+" "+x.Row.Journal.Caption,needle)).Take(12)){
                string id=leaf.Key;
                AddIndexRow(leaf.Row.Journal.Title,"照片手记 · "+leaf.Row.Journal.Saved.ToLocalTime().ToString("M月d日"),delegate{
                    if(indexedBooks.Album.Any(x=>x.Key==id) && session.ReadJournal(id)!=null && !OpenGlassBooks("photos",id))JournalView.Open(View,session,id);
                },leaf.Source.PhotoPreviews[leaf.Row.Journal.PhotoIndex]);
            }
            foreach(var entry in indexedBooks.Diary.Where(x=>x.AlbumId==null && MatchesIndex(x.Day+" "+x.Topic+" "+x.Body,needle)).OrderByDescending(x=>x.When).GroupBy(x=>x.Day).Take(12)){
                var row=entry.First();string day=row.Day;
                AddIndexRow(row.Heading+" · "+day,row.Body,delegate{if(indexedBooks.Diary.Any(x=>x.Day==day) && !OpenGlassBooks("diary",day))BooksView.Open(View,session,true,day);});
            }
            if(needle.Length>0){
                foreach(var match in visible.Where(m=>MatchesIndex(m.ScopeOriginalText??m.Text,needle)).Reverse().Take(40)){
                    string id=match.MessageId;
                    AddIndexRow((match.Mine?"你":"DeepSeek娘")+" · "+match.When.ToLocalTime().ToString("MM-dd HH:mm"),match.ScopeOriginalText??match.Text,delegate{LocateIndexMessage(id);});
                }
            }
            if(list.Children.Count==0)list.Children.Add(Label("没有找到相关记录",13,Muted));
        }

        static bool MatchesIndex(string value,string needle)
        {
            return (value??"").IndexOf(needle,StringComparison.OrdinalIgnoreCase)>=0;
        }

        void AddIndexRow(string title,string details,Action activate,string preview=null)
        {
            var stack=new StackPanel();
            foreach(var value in new[]{Label(title,14,Ink),Label(details??"",12,Muted)}){
                value.TextWrapping=TextWrapping.NoWrap;value.TextTrimming=TextTrimming.CharacterEllipsis;stack.Children.Add(value);
            }
            var line=new DockPanel();
            if(preview!=null){var thumb=new WrapPanel{Margin=new Thickness(0,0,6,0)};PhotoAttachments.Show(thumb,new[]{preview},30,store.StorePath);DockPanel.SetDock(thumb,Dock.Left);line.Children.Add(thumb);}
            line.Children.Add(stack);
            var button=new Button{Content=line,HorizontalContentAlignment=HorizontalAlignment.Stretch,
                Background=Brushes.Transparent,Padding=new Thickness(7,7,7,7),Margin=new Thickness(0,1,0,1)};
            System.Windows.Automation.AutomationProperties.SetName(button,title);
            button.Click+=delegate{RefreshDesktopIndex(false);if(readable && indexedBooks!=null)activate();};Get<StackPanel>("IndexRows").Children.Add(button);
        }

        void LocateIndexMessage(string id)
        {
            var visible=history.Where(m=>!m.ConsoleEvent).ToList();
            int i=visible.FindIndex(m=>m.MessageId==id && IndexableMessage(m));
            if(i<0){RefreshDesktopIndex(true);return;}
            CloseDesktopIndex();
            if(Searching)ToggleSearch(false);
            visibleLimit=Math.Max(visibleLimit,visible.Count-i);
            Render();transcript.UpdateLayout();
            var target=rows.Children.OfType<StackPanel>().FirstOrDefault(x=>x.Tag==visible[i]);
            if(target!=null){target.Focusable=true;target.Focus();target.BringIntoView();}
        }
    }
}
