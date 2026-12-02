using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;

namespace WhaleChat
{
    public sealed class RoleTabPanel : Panel
    {
        static readonly int[][] Bands={new[]{0,10,5,9},new[]{1,2,3,4,6,7,8}};
        double Layout(double width,bool arrange)
        {
            double y=0;
            foreach(var band in Bands){
                var entries=band.Where(i=>i<InternalChildren.Count && InternalChildren[i].Visibility!=Visibility.Collapsed).ToArray();
                if(entries.Length==0)continue;
                double desired=0;
                foreach(int i in entries){
                    var child=InternalChildren[i];
                    child.Measure(new Size(double.PositiveInfinity,double.PositiveInfinity));
                    desired=Math.Max(desired,child.DesiredSize.Width);
                }
                int columns=Math.Max(1,Math.Min(entries.Length,(int)Math.Floor(width/Math.Max(1,desired))));
                double cell=width/columns;
                for(int start=0;start<entries.Length;start+=columns){
                    var row=entries.Skip(start).Take(columns).ToArray();
                    double h=row.Max(i=>InternalChildren[i].DesiredSize.Height);
                    if(arrange)for(int x=0;x<row.Length;x++)InternalChildren[row[x]].Arrange(new Rect(x*cell,y,cell,h));
                    y+=h;
                }
                y+=6;
            }
            return y;
        }
        protected override Size MeasureOverride(Size space){
            double width=double.IsInfinity(space.Width)?640:space.Width;
            return new Size(width,Layout(width,false));
        }
        protected override Size ArrangeOverride(Size size){Layout(size.Width,true);return size;}
    }
    internal sealed partial class NearWindow
    {
        internal Window View { get; private set; }
        readonly Func<List<Message>> history;
        readonly Func<PersonaCard> card;
        readonly Action<PersonaCard> save;
        readonly Action reloadProfile;
        PersonaCard editingCard;
        readonly Func<DateTime,CharacterState> readState;
        readonly Func<SessionDecision> readDecision;
        readonly Func<SessionDecision[]> readTrace;

        internal Func<string,string,bool> OpenBooks;
        internal NearWindow(Window owner, CompanionSession session, bool embedded = false)
            : this(owner, () => session.Messages, () => session.Card, session.SaveCard, embedded)
        {
            readState = session.ReadState;
            reloadProfile=session.ReloadProfile;
            life=session;
            Get<Button>("OpenAlbum").Click+=delegate{if(OpenBooks==null || !OpenBooks("photos",null))BooksView.Open(owner,session,false);};
            Get<Button>("OpenDiary").Click+=delegate{if(OpenBooks==null || !OpenBooks("diary",null))BooksView.Open(owner,session,true);};
            ConfigureRoleplay(session);
            ConfigureTimeline();
            readDecision=()=>session.LastDecision;readTrace=session.Trace;
        }
        readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        T Get<T>(string name) where T : FrameworkElement { return (T)View.FindName(name); }

        internal NearWindow(Window owner, Func<List<Message>> history, Func<PersonaCard> card, Action<PersonaCard> save, bool embedded = false)
        {
            this.history = history; this.card = card; this.save = save;
            using (var layout = typeof(NearWindow).Assembly.GetManifestResourceStream("WhaleChat.Near.xaml"))
                View = (Window)XamlReader.Load(layout);
            if(!embedded)View.Owner = owner;
            NativeTheme.Attach(View,owner);
            var sections=Get<ComboBox>("SectionPicker");
            var tabs=Get<TabControl>("CharacterTabs");
            tabs.ItemsPanel=new ItemsPanelTemplate(new FrameworkElementFactory(typeof(RoleTabPanel)));
            foreach(TabItem tab in tabs.Items)sections.Items.Add(tab.Header);
            sections.SetBinding(ComboBox.SelectedIndexProperty,new System.Windows.Data.Binding("SelectedIndex"){
                Source=tabs,Mode=System.Windows.Data.BindingMode.TwoWay});
            Get<DockPanel>("RoleShell").SizeChanged+=delegate { LayoutSections(); };
            View.Title = "DeepSeek娘 · 角色配置";
            View.Width = Math.Min(960,Math.Min(owner.ActualWidth>0?owner.ActualWidth:owner.Width,SystemParameters.WorkArea.Width));
            View.Height = Math.Min(View.Height,Math.Min(owner.ActualHeight>0?owner.ActualHeight:owner.Height,SystemParameters.WorkArea.Height));
            View.MinWidth = Math.Min(365,SystemParameters.WorkArea.Width);
            Get<Button>("ExpandGraph").Click += delegate { ToggleGraph(true); };
            Get<CheckBox>("ThinkingSwitch").Click += delegate {
                if (ThinkingChanged != null) ThinkingChanged(Get<CheckBox>("ThinkingSwitch").IsChecked == true);
            };
            Get<Button>("CollapseGraph").Click += delegate { ToggleGraph(false); };
            LoadProfileEditor();
            Get<Button>("SaveCard").Click += delegate { Save(); };
            Get<Button>("WhalePreset").Click += delegate {
                FillPersonaFields(WhalePersona.Apply(editingCard));
                Get<TextBlock>("CardStatus").Text="已填入 DeepSeek娘人设，保存人格卡后生效。";
            };
            Get<Button>("ReloadCard").Click += delegate {try{if(reloadProfile!=null)reloadProfile();LoadProfileEditor();Get<TextBlock>("CardStatus").Text="已重新载入当前设定。";}catch(Exception e){Get<TextBlock>("CardStatus").Text="未能载入："+e.GetBaseException().Message;}};
            Get<Expander>("ReadingNotebook").Expanded+=delegate{Refresh();};
            clock.Tick += delegate { Refresh(); };
            View.Loaded += delegate { Refresh(); clock.Start(); };
            View.Closed += delegate { clock.Stop(); };
        }
        bool readOnlyOverview;
        void LayoutSections()
        {
            var shell=Get<DockPanel>("RoleShell");
            if(shell.ActualWidth<=0)return;
            bool compact=shell.ActualWidth<640;
            var tabs=Get<TabControl>("CharacterTabs");
            tabs.Tag=readOnlyOverview?"overview":compact?"compact":shell.ActualWidth>=1080?"wide":null;
            Get<ComboBox>("SectionPicker").Visibility=compact && !readOnlyOverview?Visibility.Visible:Visibility.Collapsed;
            var layout=Get<Grid>("OverviewLayout");
            var lead=Get<Grid>("OverviewLead");
            foreach(var columns in new[]{layout.ColumnDefinitions,lead.ColumnDefinitions}){
                columns[0].Width=new GridLength(compact?1:2,GridUnitType.Star);
                columns[1].Width=new GridLength(compact?0:1);
                columns[2].Width=compact?new GridLength(0):new GridLength(3,GridUnitType.Star);
            }
            var thought=Get<StackPanel>("LeadThought");
            Grid.SetRow((FrameworkElement)thought.Parent,compact?1:0);
            Grid.SetColumn((FrameworkElement)thought.Parent,compact?0:2);
            thought.Margin=new Thickness(20,compact?0:12,16,12);
            layout.RowDefinitions[0].Height=compact?GridLength.Auto:new GridLength(1,GridUnitType.Star);
            var graph=Get<DockPanel>("GraphDock");
            Grid.SetRow((FrameworkElement)graph.Parent,compact?1:0);
            Grid.SetColumn((FrameworkElement)graph.Parent,compact?0:2);
            var inner=compact?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
            Get<ScrollViewer>("GraphScroll").VerticalScrollBarVisibility=inner;
            Get<ScrollViewer>("SummaryScroll").VerticalScrollBarVisibility=inner;
            Get<ScrollViewer>("OverviewScroll").VerticalScrollBarVisibility=compact?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
        }
        internal void ShowOverview()
        {
            readOnlyOverview=true;
            LayoutSections();
            View.Title = "念隅 · DeepSeek娘近况";
            Get<TextBlock>("CharacterTitle").Text = "近况";
            var status = Get<TabItem>("StatusTab");
            foreach (TabItem tab in Get<TabControl>("CharacterTabs").Items)
                tab.Visibility = tab == status ? Visibility.Visible : Visibility.Collapsed;
            status.IsSelected = true;
        }
        internal void ShowConfiguration() { Get<TabItem>("OverviewTab").IsSelected = true; }

        void Save()
        {
            try {
                var c=CompanionProfiles.Copy(editingCard);
                c.Identity=Get<TextBox>("Identity").Text.Trim();c.Nature=Get<TextBox>("Nature").Text.Trim();c.Self=Get<TextBox>("Self").Text.Trim();c.Voice=Get<TextBox>("Voice").Text.Trim();c.Interests=Get<TextBox>("Interests").Text.Trim();
                c.Deep.Name=Get<TextBox>("ProfileName").Text.Trim();c.Deep.Appearance=Get<TextBox>("ProfileAppearance").Text.Trim();c.Deep.Values=Get<TextBox>("ProfileValues").Text.Trim();
                string age=Get<TextBox>("ProfileAge").Text.Trim();int number;
                if(age.Length==0)c.Deep.Age=null;else {if(!int.TryParse(age,out number))throw new InvalidOperationException("设定年龄请填写整数，或留空。");c.Deep.Age=number;}
                string[] controls={"LockInitiative","LockDirectness","LockExploration","LockSharing"};
                c.Deep.Learning.LockedDimensions=LearningPolicy.Dimensions.Where((d,i)=>Get<CheckBox>(controls[i]).IsChecked==true).ToArray();
                c.Deep.Learning.Enabled=Get<CheckBox>("GrowthEnabled").IsChecked==true;
                c.Validate();save(c);LoadProfileEditor();Get<TextBlock>("CardStatus").Text="已保存，下次聊天起使用。";Refresh();
            }
            catch (Exception error) { Get<TextBlock>("CardStatus").Text = "人格卡未保存：" + error.GetBaseException().Message; }
        }
        void LoadProfileEditor() {
            editingCard=CompanionProfiles.Copy(card());var c=editingCard;
            if(c.Deep==null)c.Deep=new DeepCompanionProfile();
            FillPersonaFields(c);
            string[] controls={"LockInitiative","LockDirectness","LockExploration","LockSharing"};for(int i=0;i<controls.Length;i++)Get<CheckBox>(controls[i]).IsChecked=c.Deep.Learning.LockedDimensions.Contains(LearningPolicy.Dimensions[i]);
            Get<CheckBox>("GrowthEnabled").IsChecked=c.Deep.Learning.Enabled;
            Get<TextBlock>("ProfileSummary").Text="AI 身份固定 · 当前按男性用户设计\n"+(c.ProfileVersion==0?"初始基线，尚无手动修改":"设定版本 "+c.ProfileVersion)+(c.Deep.Learning.Enabled?" · 跨日学习已开启":" · 自动成长未开启");
            var history=Get<StackPanel>("ProfileHistory");history.Children.Clear();
            foreach(var revision in (c.ProfileHistory??new List<CompanionProfileRevision>()).AsEnumerable().Reverse().Take(10))history.Children.Add(Wrap(revision.Number==0?"初始基线 · "+(revision.Actor=="migration"?"保留旧人格卡":"原有默认设定"):"版本 "+revision.Number+" · "+revision.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm")+" · 用户保存"));
            history.Children.Add(Wrap("显示最近 10 次设定保存。完整修订随人格卡保留；这里不把手动设定记作自主成长。"));
        }
        void FillPersonaFields(PersonaCard c) {
            Get<TextBox>("Identity").Text=c.Identity;Get<TextBox>("Nature").Text=c.Nature;Get<TextBox>("Self").Text=c.Self;Get<TextBox>("Voice").Text=c.Voice;Get<TextBox>("Interests").Text=c.Interests;
            Get<TextBox>("ProfileName").Text=c.Deep.Name;Get<TextBox>("ProfileAge").Text=c.Deep.Age.HasValue?c.Deep.Age.Value.ToString():"";Get<TextBox>("ProfileAppearance").Text=c.Deep.Appearance;Get<TextBox>("ProfileValues").Text=c.Deep.Values;
        }
        static TextBlock Wrap(string s) { return new TextBlock { Text = s, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,2,0,3) }; }
        static TreeViewItem Node(string s, bool expanded) { return new TreeViewItem { Header = Wrap(s), IsExpanded = expanded }; }
        static string Evidence(Message m)
        {
            return m.When.ToLocalTime().ToString("yyyy-MM-dd") + "　" + (m.Text.Length > 120 ? m.Text.Substring(0,120)+"…" : m.Text);
        }
        readonly List<Expander> graphNodes = new List<Expander>();
        internal event Action<bool> ThinkingChanged;
        internal event Action<string> RemoveOwnEvidence;
        StackPanel OwnDetails(OwnStance stance,List<Message> rows)
        {
            var panel=new StackPanel();
            panel.Children.Add(Wrap("支持 "+stance.Support.Count+" 次 · 不同选择 "+stance.Counter.Count+" 次"));
            panel.Children.Add(Wrap("情境：比较用户给出的两项介绍。未选中不等于讨厌；初步选择不等于长期爱好。"));
            foreach(var evidence in stance.Support.Concat(stance.Counter).OrderByDescending(m=>m.When)) {
                var choice=evidence.OwnChoice;
                bool supports=choice.Options[choice.Selected]==stance.Subject;
                var detail=new StackPanel {Margin=new Thickness(10,4,0,8)};
                detail.Children.Add(Wrap("她当时选择《"+choice.Options[choice.Selected]+"》："+choice.Reason));
                for(int i=0;i<choice.Options.Length;i++) detail.Children.Add(Wrap("《"+choice.Options[i]+"》 · "+choice.Descriptions[i]));
                detail.Children.Add(Wrap("当时的自身依据："+choice.CardBasis));
                var source=rows.FirstOrDefault(m=>m.MessageId==choice.SourceId);
                if(source!=null)detail.Children.Add(Wrap("来源原话："+source.Text));
                if(RemoveOwnEvidence!=null) {
                    var remove=new Button {Content="移除此条依据",Tag=choice.Id,HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(10,6,10,6),Margin=new Thickness(0,6,0,0),ToolTip="移除这次比较后，双方选项的自身偏向会重新计算。"};
                    bool confirmed=false;
                    remove.Click+=delegate {
                        if(!confirmed) {confirmed=true;remove.Content="确认移除这次比较";return;}
                        RemoveOwnEvidence(choice.Id);
                    };
                    detail.Children.Add(remove);
                }
                panel.Children.Add(new Expander {Header=Wrap(evidence.When.ToLocalTime().ToString("yyyy-MM-dd")+" · "+(supports?"支持依据":"不同选择")),Content=detail});
            }
            return panel;
        }
        internal void SetThinkingControl(bool enabled, bool available)
        {
            var box = Get<CheckBox>("ThinkingSwitch");
            box.IsChecked = enabled;
            box.IsEnabled = available;
            box.ToolTip = available ? "保存后，从下一次在线对话起生效" : "请先启用在线模型，并等待当前请求完成";
        }
        internal void SetThinking(string status, string current)
        {
            Get<TextBlock>("ThinkingStatus").Text = status;
            if (current != null) Get<TextBox>("ThinkingOutput").Text = current;
        }
        internal void AppendThinking(string text)
        {
            var output = Get<TextBox>("ThinkingOutput");
            bool follow = output.VerticalOffset >= output.ExtentHeight - output.ViewportHeight - 2;
            output.AppendText(text);
            if (follow) output.ScrollToEnd();
        }
        void ToggleGraph(bool open)
        {
            foreach (var node in graphNodes) node.IsExpanded = open;
        }
        internal void SetActivity(IEnumerable<string> events)
        {
            var panel = Get<StackPanel>("Activity");
            panel.Children.Clear();
            foreach (var line in events) panel.Children.Add(Wrap(line));
            if (panel.Children.Count == 0) panel.Children.Add(Wrap("等待下一轮聊天"));
        }
        internal void SetDecision(SessionDecision decision,IEnumerable<SessionDecision> recent)
        {
            var panel=Get<StackPanel>("DecisionSummary");panel.Children.Clear();
            if(decision==null){panel.Children.Add(Wrap("等待下一次事件"));return;}
            panel.Children.Add(Wrap(decision.Summary));
            var source=history().FirstOrDefault(m=>m.MessageId==decision.SourceId);
            if(source!=null)panel.Children.Add(Wrap("依据："+(source.ActivityDescription ?? (source.FollowUpTopic ?? source.Text))));
            foreach(var candidate in decision.Candidates.Take(4)) {
                var item=history().FirstOrDefault(m=>m.MessageId==candidate.SourceId);
                var name=item==null?null:item.ActivityDescription ?? item.FollowUpTopic ?? item.WishQuote;
                panel.Children.Add(Wrap("候选"+(name==null?"":"「"+name+"」")+"："+new SessionDecision{Kind=candidate.Kind,Reason=candidate.Reason}.Summary));
            }
            if(decision.NextEvaluation!=default(DateTime))panel.Children.Add(Wrap("下次检查："+decision.NextEvaluation.ToLocalTime().ToString("HH:mm:ss")));
            foreach(var previous in recent.Reverse().Skip(1).Take(3))panel.Children.Add(Wrap(previous.When.ToLocalTime().ToString("HH:mm:ss")+" · "+previous.Summary));
        }
        void GraphNode(string id, string name, string stage, bool last, HashSet<string> expanded, Func<StackPanel> details)
        {
            var line = new Grid();
            line.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(24)});
            line.ColumnDefinitions.Add(new ColumnDefinition());
            string ink=stage=="休眠" || stage=="已淡去" ? "SecondaryInk" : "AccentInk";
            var rail = new Border { BorderThickness=new Thickness(1,0,0,0),
                Margin=new Thickness(8,0,0,0), Height=last ? 18 : double.NaN, VerticalAlignment=last ? VerticalAlignment.Top : VerticalAlignment.Stretch };
            var arm = new Border { Height=1, Margin=new Thickness(8,18,0,0), VerticalAlignment=VerticalAlignment.Top };
            var point = new System.Windows.Shapes.Ellipse {Width=8,Height=8,Margin=new Thickness(5,14,0,0),
                HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top};
            rail.SetResourceReference(Border.BorderBrushProperty,"CutLine");
            arm.SetResourceReference(Border.BackgroundProperty,"CutLine");
            point.SetResourceReference(System.Windows.Shapes.Shape.FillProperty,ink);
            line.Children.Add(rail); line.Children.Add(arm); line.Children.Add(point);
            var header=Wrap(name+"  ·  "+stage);
            header.FontWeight=FontWeights.SemiBold; header.SetResourceReference(TextBlock.ForegroundProperty,ink);
            var node=new Expander {Header=header, Tag=id, Padding=new Thickness(4),Margin=new Thickness(1,3,0,3)};
            node.Expanded += delegate { if (node.Content==null) node.Content=details(); };
            Grid.SetColumn(node,1); line.Children.Add(node);
            Get<StackPanel>("Graph").Children.Add(line); graphNodes.Add(node);
            node.IsExpanded=expanded.Contains(id);
        }
        void DrawGraph(CharacterState state, List<Message> rows)
        {
            var wishes=Get<StackPanel>("WishRecords");
            wishes.Children.Clear();
            var latest=CompanionWishes.Records(rows).Reverse().GroupBy(CompanionWishes.Key).Select(g=>g.First());
            foreach (var wish in latest)
            {
                string status=CompanionWishes.Label(CompanionWishes.State(wish,DateTime.UtcNow));
                var label=Wrap(wish.WishTopic+" · "+status);
                label.FontWeight=FontWeights.SemiBold;
                wishes.Children.Add(label);
                wishes.Children.Add(Wrap(CompanionWishes.Title(wish)));
                wishes.Children.Add(Wrap("来源："+Evidence(wish)));
                int sourceIndex=rows.IndexOf(wish);
                if (sourceIndex+1<rows.Count && !rows[sourceIndex+1].Mine)
                    wishes.Children.Add(Wrap("她当时说："+rows[sourceIndex+1].Text));
                wishes.Children.Add(Wrap("可接续："+CompanionWishes.Window(wish)));
                if (wish.WishAsked.HasValue) wishes.Children.Add(Wrap("上次提起："+wish.WishAsked.Value.ToLocalTime().ToString("yyyy-MM-dd HH:mm")));
            }
            if (wishes.Children.Count==0) wishes.Children.Add(Wrap("还没有留下跨天心愿。"));
            Get<TextBlock>("OverviewMood").Text=state.Mood+"/10";
            Get<TextBlock>("OverviewThought").Text=state.Thought;
            Get<TextBlock>("OverviewWish").Text=state.Wish;
            Get<TextBlock>("OverviewRelation").Text=state.Relationship;
            var graph=Get<StackPanel>("Graph");
            var expanded=new HashSet<string>(graphNodes.Where(n=>n.IsExpanded).Select(n=>(string)n.Tag));
            graph.Children.Clear(); graphNodes.Clear();
            var persona=card();
            var identity=Wrap(persona.Identity);
            identity.LineHeight=22;
            identity.Margin=new Thickness(0,0,0,12);
            graph.Children.Add(identity);
            var now=DateTime.UtcNow;
            var dates=rows.Select((m,i)=>new {m,i}).Where(x=>x.m.Mine && x.m.Branch!=null && x.m.When<=now &&
                ScopePolicy.IsCompanion(x.m) && IdentityLedger.Usable(x.m,rows))
                .GroupBy(x=>x.m.Branch).ToDictionary(g=>g.Key,g=>g.Select(x=>x.i).ToList());
            GraphNode("root","人格卡","基础设定",dates.Count==0,expanded,delegate {
                var panel=new StackPanel();
                foreach(var field in new[]{"身份 · "+persona.Identity,"性格 · "+persona.Nature,"自我认知 · "+persona.Self,"口癖 · "+persona.Voice,"兴趣 · "+persona.Interests})
                    panel.Children.Add(Wrap(field));
                return panel;
            });
            var live=state.Branches.ToDictionary(b=>b.Name);
            var names=dates.Keys.OrderByDescending(name=>live.ContainsKey(name)).ThenByDescending(name=>dates[name].Last()).ToList();
            foreach (var name in names)
            {
                var indices=dates[name];
                GrowthBranch branch;
                string stage=live.TryGetValue(name,out branch) ? branch.Stage : "已淡去";
                GraphNode("branch/"+name,name,stage,name==names.Last(),expanded,delegate {
                    var panel=new StackPanel {Margin=new Thickness(12,0,0,0)};
                    foreach(var i in indices)
                    {
                        var row=rows[i];
                        panel.Children.Add(Wrap(row.When.ToLocalTime().ToString("yyyy-MM-dd HH:mm")+"  你："+row.Text));
                        if(i+1<rows.Count){
                            var answer=rows[i+1];
                            if(!answer.Mine && !answer.Proactive && ScopePolicy.IsCompanion(answer) && IdentityLedger.Usable(answer,rows))
                                panel.Children.Add(Wrap("她："+answer.Text));
                        }
                        if(!string.IsNullOrWhiteSpace(row.PhotoReason)) panel.Children.Add(Wrap("审美依据："+row.PhotoReason));
                    }
                    return panel;
                });
            }
            foreach(var stance in state.OwnTastes) {
                var current=stance;
                GraphNode("own/"+current.Label,current.Label,current.Stage,true,expanded,()=>OwnDetails(current,rows));
            }
        }
        internal void Refresh()
        {
            DrawLife();
            if(life!=null && Get<TabItem>("TimelineTab").IsSelected)RenderTimeline(false);
            if(readDecision!=null)SetDecision(readDecision(),readTrace());
            var rows = history();
            var pages=SlowReading.Pages(rows);
            var bookmark=SlowReading.Bookmarks(rows).LastOrDefault();
            Get<TextBlock>("ReadingStatus").Text=bookmark==null?"还没有开始慢读。":SlowReading.Position(bookmark,rows)+"\n阅读倾向　"+ReadingTaste.Summary(rows,DateTime.UtcNow);
            var searchStatus=ReadingDiscovery.Status(rows);if(searchStatus!=null)Get<TextBlock>("ReadingStatus").Text+="\n找书　"+searchStatus;
            Get<Expander>("ReadingNotebook").Visibility=pages.Count==0?Visibility.Collapsed:Visibility.Visible;
            if(Get<Expander>("ReadingNotebook").IsExpanded){
                Get<TextBlock>("ReadingNotes").Text=string.Join("\n\n",pages.AsEnumerable().Reverse().Select(row=>{
                    var page=row.Reading;var book=SlowReading.Book(page.Book,rows);var part=book.Parts[page.Part];
                    var comment=SlowReading.LastComment(rows,row);
                    return row.When.ToLocalTime().ToString("yyyy-MM-dd")+"  "+book.Label+"  "+(page.Part+1)+"/"+book.Parts.Length+"  "+part.Title+
                        (book.Author==null?"":"\n"+book.Credit)+(page.PickReason==null?"":"\n选书时："+page.PickReason)+"\n"+part.Text+"\n\n她的短笺　"+page.Feeling+(comment==null?"":"\n你的解读　"+comment.Text);
                }));
            }
            var s = readState == null ? CharacterState.Build(rows,DateTime.UtcNow) : readState(DateTime.UtcNow);
            DrawGraph(s,rows);
            var picker=Get<ComboBox>("BranchPick");
            var selected=picker.SelectedItem as string;
            picker.ItemsSource=rows.Where(m=>m.Branch!=null).Select(m=>m.Branch).Distinct().ToArray();
            picker.SelectedItem=selected;
            var due = FollowUps.Pending(rows);
            Get<TextBlock>("Appointments").Text = due == null ? "目前没有待回访的约定。" :
                (FollowUps.Quiet(rows) ? "安静模式 · " : "") + FollowUps.Describe(due);
            var portrait = Get<StackPanel>("SelfPortrait");
            Get<TextBlock>("StatusAppointments").Text = Get<TextBlock>("Appointments").Text;
            Get<TextBlock>("StatusWishes").Text = string.Join("\n", CompanionWishes.Records(rows).Reverse()
                .GroupBy(CompanionWishes.Key).Select(g => g.First())
                .Where(w => new[] {"open","asked","paused"}.Contains(CompanionWishes.State(w,DateTime.UtcNow)))
                .Select(w => CompanionWishes.Title(w) + " · " + CompanionWishes.Label(w.WishState))
                .Where(w => w != s.Wish));
            portrait.Children.Clear();
            foreach(var stance in s.OwnTastes)
                portrait.Children.Add(new GroupBox {Header=Wrap(stance.Label+" · "+stance.Direction+" · "+stance.Stage),Content=OwnDetails(stance,rows)});
            foreach (var branch in s.Branches)
            {
                int i = rows.FindIndex(m => m.MessageId == branch.Sources.Last().MessageId);
                if (i < 0 || i + 1 >= rows.Count || rows[i+1].Mine || rows[i+1].Proactive || !ScopePolicy.IsCompanion(rows[i+1]) || !IdentityLedger.Usable(rows[i+1],rows)) continue;
                var detail = new StackPanel();
                detail.Children.Add(Wrap("她当时说过 · " + Evidence(rows[i+1])));
                if (!string.IsNullOrWhiteSpace(rows[i].PhotoReason))
                    detail.Children.Add(Wrap("她选择照片的理由 · " + rows[i].PhotoReason));
                portrait.Children.Add(new GroupBox { Header = branch.Name + " · " + branch.Stage, Content = detail });
            }
            if (portrait.Children.Count == 0) portrait.Children.Add(Wrap("还没有自己的选择记录。可以试着问：阅读：《窗边随笔》写生活细节；《荒岛追踪》写快速冲突，你会选哪本？有独立依据后，这里会留下成长记录。"));
            Get<TextBlock>("Mood").Text = s.Mood + "/10";
            Get<TextBlock>("Thought").Text = s.Thought;
            Get<TextBlock>("Wish").Text = s.Wish;
            Get<TextBlock>("Relation").Text = s.Relationship;
            Get<TextBlock>("Impression").Text = s.Impression;
            Get<TextBlock>("RelationSources").Text=string.Join("\n",s.RelationshipSources.Select(Evidence));
            var basis = s.ImpressionSource;
            Get<TextBlock>("ImpressionSource").Text = basis == null ? "" : Evidence(basis);
            var facts = Get<StackPanel>("Facts");
            facts.Children.Clear();
            foreach (var f in PreferenceMemory.Entries(rows).OrderByDescending(m=>m.Mentions))
                facts.Children.Add(Wrap(f.PreferenceKey + " · " + f.DisplayValue + "　" + Math.Max(1,f.Mentions) + " 次"));
            if (facts.Children.Count == 0) facts.Children.Add(Wrap("还没有记下偏好。"));
            var tree = Get<TreeView>("Tree");
            var expanded = new HashSet<string>();
            if (tree.Items.Count > 0)
                foreach (TreeViewItem item in ((TreeViewItem)tree.Items[0]).Items.OfType<TreeViewItem>())
                    if (item.IsExpanded && item.Tag is string) expanded.Add((string)item.Tag);
            tree.Items.Clear();
            var root = Node(card().Identity, true);
            tree.Items.Add(root);
            var baseNode = Node("根 · 基础设定", expanded.Contains("根"));
            baseNode.Tag = "根";
            foreach (var value in new[]{card().Nature,card().Self,card().Interests}.Where(t=>t.Length>0)) baseNode.Items.Add(Wrap(value));
            root.Items.Add(baseNode);
            foreach (var b in s.Branches)
            {
                var item = Node(b.Name + " · " + b.Stage, expanded.Contains(b.Name));
                item.Tag = b.Name;
                var evidence = b.Sources.AsEnumerable().Reverse().Take(5);
                var photo = b.Sources.LastOrDefault(m => m.PhotoReason != null);
                if (photo != null)
                {
                    item.Items.Add(Wrap("她喜欢的原因：" + photo.PhotoReason));
                    evidence = b.Sources.Take(1).Concat(b.Sources.Skip(1).Reverse().Take(4));
                }
                foreach (var m in evidence)
                {
                    int index = rows.IndexOf(m);
                    item.Items.Add(Wrap(Evidence(m)));
                    if (index >= 0 && index+1 < rows.Count && !rows[index+1].Mine)
                        item.Items.Add(Wrap("她：" + Evidence(rows[index+1])));
                }
                root.Items.Add(item);
            }
            foreach(var stance in s.OwnTastes) {
                var item=Node(stance.Label+" · "+stance.Direction+" · "+stance.Stage,expanded.Contains(stance.Label));
                item.Tag=stance.Label;item.Items.Add(OwnDetails(stance,rows));root.Items.Add(item);
            }
            if (s.Branches.Count == 0 && s.OwnTastes.Count==0) root.Items.Add(Wrap("还没有长出新的兴趣枝条。"));
        }
    }
}
