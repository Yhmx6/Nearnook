using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace WhaleChat
{
    internal static class JournalView
    {
        internal static Window Open(Window owner,CompanionSession session,string id) {
            var panel=new StackPanel{Margin=new Thickness(22)};
            var window=new Window{Owner=owner,WindowStartupLocation=WindowStartupLocation.CenterOwner,Title="DeepSeek娘 · 照片手记",Width=620,Height=700,MinWidth=360,MinHeight=400,Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto}};
            NativeTheme.Attach(window,owner);
            Action render=delegate {
                var row=session.ReadJournal(id);panel.Children.Clear();
                if(row==null){panel.Children.Add(Text("这页的来源已撤回，目前不能打开。",17));return;}
                var page=row.Journal;var source=session.Snapshot().First(m=>m.MessageId==page.SourceId);
                panel.Children.Add(Text(page.Title,25));
                var image=new WrapPanel();PhotoAttachments.Show(image,new[]{source.PhotoPreviews[page.PhotoIndex]},300,source.ReadPath);panel.Children.Add(image);
                panel.Children.Add(Passage(page.Caption,19));panel.Children.Add(Text(page.Reason,14));
                if(row.Goal!=null)panel.Children.Add(new Expander{Header="为什么想做 · 经历怎样影响以后",Content=Text(Agency.Describe(session.Snapshot(),row,DateTime.UtcNow),14)});
                panel.Children.Add(Text("保存于 "+page.Saved.ToLocalTime().ToString("yyyy-MM-dd HH:mm")+" · 题注第 "+page.CaptionVersion+" 版",12));
                panel.Children.Add(Text("使用已分享照片的本地预览。来源原话："+source.Text,13));
                var remove=new Button{Content="撤回这次照片的手记使用",HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(12,7,12,7),Margin=new Thickness(0,15,0,0)};bool confirming=false;
                remove.Click+=delegate{if(!confirming){confirming=true;remove.Content="确认撤回照片及相关手记";return;}try{session.WithdrawPhoto(page.SourceId);renderPage(window,session,id,panel);}catch(Exception e){panel.Children.Add(Text("尚未撤回，请重试："+e.GetBaseException().Message,14));}};
                panel.Children.Add(remove);
            };
            var clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
            clock.Tick+=delegate{if(session.ReadJournal(id)==null){clock.Stop();panel.Children.Clear();panel.Children.Add(Text("这页的来源已撤回，目前不能打开。",17));}};
            window.Closed+=delegate{clock.Stop();};render();window.Show();clock.Start();return window;
        }
        static void renderPage(Window window,CompanionSession session,string id,StackPanel panel){panel.Children.Clear();panel.Children.Add(Text("已撤回，这页不再参与分享与当前对话。历史聊天原文仍保留。",17));}
        internal static TextBlock Text(string value,double size)
        {
            var text=new TextBlock{Text=value,FontSize=size,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,8)};
            text.SetResourceReference(TextBlock.ForegroundProperty,"Ink");
            return text;
        }
        internal static TextBlock Passage(string value,double size)
        {
            var text=Text(value,size);
            text.SetResourceReference(TextBlock.FontFamilyProperty,"JournalFont");
            return text;
        }
    }
    internal sealed partial class NearWindow
    {
        CompanionSession life;
        void DrawLife() {
            if(life==null)return;var rows=life.Snapshot();var panel=Get<StackPanel>("JournalPages");panel.Children.Clear();
            var status=Get<StackPanel>("StatusJournal");status.Children.Clear();
            bool paused=PhotoJournal.Paused(rows);
            var toggle=new Button{Content=paused?"恢复照片手记":"暂停照片手记",HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,0,0,10)};
            toggle.Click+=delegate{try{life.SetJournalPaused(!paused);Refresh();}catch(Exception e){panel.Children.Add(Wrap("设置未保存："+e.GetBaseException().Message));}};panel.Children.Add(toggle);
            panel.Children.Add(Wrap("她会在空闲时，从已分享照片中留下一页手记。每天最多新建一页；仅使用本地预览。"));
            var pages=PhotoJournal.Pages(rows);
            foreach(var row in pages) {
                var page=row.Journal;var item=new StackPanel{Margin=new Thickness(0,12,0,8)};
                item.Children.Add(JournalView.Text(page.Title+" · "+(page.State=="saved"?"已保存":page.State=="draft"?"题注草稿":"已选图"),17));
                item.Children.Add(JournalView.Passage(page.Caption ?? page.Reason,16));item.Children.Add(Wrap(page.Reason));
                if(page.State=="saved") {
                    var open=new Button{Content="打开这一页",HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(10,6,10,6)};string id=page.Id;
                    open.Click+=delegate{if(OpenBooks==null || !OpenBooks("photos",id))JournalView.Open(View.Owner ?? View,life,id);};item.Children.Add(open);
                    if(status.Children.Count<2){var shortOpen=new Button{Content="打开《"+page.Title+"》",HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(10,6,10,6)};shortOpen.Click+=delegate{if(OpenBooks==null || !OpenBooks("photos",id))JournalView.Open(View.Owner ?? View,life,id);};status.Children.Add(shortOpen);}
                }
                panel.Children.Add(item);
            }
            if(pages.Count==0)panel.Children.Add(Wrap("还没有手记。分享照片后，她会在空闲时自己选一张；没有可用图片时先搁置。"));
            if(status.Children.Count==0)status.Children.Add(Wrap(pages.Count==0?"还没有保存的照片手记。":"正在整理照片手记，还没有完成。"));
            var reflections=Get<StackPanel>("ReflectionNotes");reflections.Children.Clear();
            var growthProfile=life.ReadProfile();
            var excluded=new System.Collections.Generic.HashSet<string>(rows.Where(m=>m.GrowthCommand=="exclude").Select(m=>m.GrowthTarget));
            var proposals=SemanticLearning.Current(rows,growthProfile).Where(p=>!excluded.Contains(p.SourceId)).ToList();
            ShowGrowth(reflections,rows,growthProfile);
            ShowDevelopment(reflections,rows,growthProfile);
            var observations=new StackPanel();
            foreach(var proposal in proposals.AsEnumerable().Reverse().Take(20)){

                var label=Wrap(SemanticLearning.Describe(proposal));
                observations.Children.Add(label);
                observations.Children.Add(Correction("排除这条成长依据","exclude",proposal.SourceId,growthProfile,label));
            }
            if(proposals.Count==0)observations.Children.Add(Wrap("还没有符合条件的观察。"));
            reflections.Children.Add(new Expander{Header="成长候选 · "+proposals.Count,Content=observations});
            foreach(var note in ReflectionEngine.Current(rows,DateTime.UtcNow)) {
                var item=new StackPanel{Margin=new Thickness(0,0,0,18)};item.Children.Add(JournalView.Text(note.Statement,17));
                item.Children.Add(Wrap("第 "+note.Version+" 次整理 · "+ReflectionEngine.Stage(note,DateTime.UtcNow)));item.Children.Add(Wrap(note.Reason));
                var details=new StackPanel();
                foreach(string id in note.Supports.Concat(note.Counters)) {
                    var source=rows.FirstOrDefault(m=>m.MessageId==id || (m.OwnChoice!=null && m.OwnChoice.Id==id));
                    if(source==null)continue;string label=note.Counters.Contains(id)?"不同选择":"支持";
                    details.Children.Add(Wrap(label+" · "+source.When.ToLocalTime().ToString("yyyy-MM-dd")+" · "+(source.OwnChoice==null?source.Text:"选《"+source.OwnChoice.Options[source.OwnChoice.Selected]+"》："+source.OwnChoice.Descriptions[source.OwnChoice.Selected])));
                }
                item.Children.Add(new Expander{Header="查看依据与反例",Content=details});reflections.Children.Add(item);
            }
            if(reflections.Children.Count==0)reflections.Children.Add(Wrap("还没有足够的独立经历。至少跨两天、涉及不同对象的选择才形成自我归纳；关系判断只依据明确说过的话。"));
            foreach(var work in Agency.Goals(rows).OrderByDescending(m=>m.When).Take(5))
                reflections.Children.Add(new Expander{Header="个人目标 · "+work.Goal.Purpose,Content=Wrap(Agency.Describe(rows,work,DateTime.UtcNow)),Margin=new Thickness(0,8,0,12)});
            reflections.Children.Add(Wrap("本地整理每天最多两批，不调用云模型。没有上线不等于关系变差。移除依据后，相关结论退出当前上下文。"));
        }
    }
}
