using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;

namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        public Window View { get; private set; }
        readonly ChatStore store;
        string[] draftPhotos;
        string[] draftVision;
        readonly List<string> activity = new List<string>();
        readonly System.Text.StringBuilder turnThinking = new System.Text.StringBuilder();
        string thinkingStatus = "等待下一轮聊天";
        void ThinkingState(string status, bool clear)
        {
            if (clear) turnThinking.Clear();
            thinkingStatus = status;
            if (near != null) near.SetThinking(status,clear ? "" : null);
        }
        void UpdateThinkingControl()
        {
            if (near != null) near.SetThinkingControl(settings.ThinkingEnabled,
                settings.Enabled && request == null && !settingsUnreadable);
        }
        void ChangeThinking(bool value)
        {
            bool previous = settings.ThinkingEnabled;
            try
            {
                settings.ThinkingEnabled = value;
                settings.Save(store.ModelSettingsPath);
                ThinkingState(value ? "已开启，等待下一轮在线对话" : "思考模式已关闭",true);
            }
            catch (Exception)
            {
                settings.ThinkingEnabled = previous;
                ThinkingState("设置保存失败，请重试。",false);
            }
            UpdateThinkingControl();
        }
        partial void NotifyGlassThinking();
        void ReceiveThinking(CancellationTokenSource owner, string delta)
        {
            View.Dispatcher.Invoke(new Action(delegate {
                if (closed || request != owner || owner.IsCancellationRequested) return;
                if (turnThinking.Length == 0) ThinkingState("正在接收思考输出…",false);
                turnThinking.Append(delta);
                NotifyGlassThinking();
                if (near != null) near.AppendThinking(delta);
            }));
        }
        void Step(string label)
        {
            activity.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + label);
            if (near != null) near.SetActivity(activity);
        }
        readonly IReplyProvider provider;
        readonly IChatApi api;
        ModelSettings settings = new ModelSettings();
        CancellationTokenSource request, connectionTest;
        bool closed, settingsUnreadable, recalling;
        SemanticRecall semantic { get { return session.Recall; } }
        List<Message> awaitingSave;
        readonly TextBox draft, query;
        readonly Button send;
        readonly StackPanel rows;
        readonly ScrollViewer transcript;
        readonly CompanionSession session;
        List<Message> history { get { return session.Messages; } }
        bool readable, composing;
        Message pendingFollowUp;
        string displayedDiaryTurnId,displayedAppointmentId,displayedPhotoQuestionId;
        PersonaCard card { get { return session.Card; } }
        NearWindow near;
        bool quiet;
        const int PageSize = 80;
        int visibleLimit = PageSize;

        public ChatWindow(ChatStore store, IReplyProvider provider) : this(store, provider, new ChatApi()) {}
        public ChatWindow(ChatStore store, IReplyProvider provider, IChatApi api) : this(store,provider,api,new LocalQwen()) {}
        public ChatWindow(ChatStore store, IReplyProvider provider, IChatApi api, ILocalVectors vectors)
        {
            session = new CompanionSession(store,vectors);
            this.store = store;
            this.provider = provider;
            this.api = api;
            using (var layout = typeof(ChatWindow).Assembly.GetManifestResourceStream("WhaleChat.Window.xaml"))
                View = (Window)XamlReader.Load(layout);
            NativeTheme.Attach(View,null);
            draft = Get<TextBox>("Draft");
            query = Get<TextBox>("Query");
            send = Get<Button>("Send");
            rows = Get<StackPanel>("Rows");
            transcript = Get<ScrollViewer>("Transcript");
            InitDesktopIndex();
            send.Click += delegate { Submit(); };
            var shell=Get<DockPanel>("DesktopShell");
            shell.SizeChanged += delegate {
                UpdateGlanceVisibility();
                UpdateIndexLayout();
                bool narrow = shell.ActualWidth < 640;
                DockPanel.SetDock(Get<Border>("NavRail"),narrow ? Dock.Top : Dock.Left);
                DockPanel.SetDock(Get<Button>("ConsoleOpen"),narrow ? Dock.Right : Dock.Bottom);

                Get<StackPanel>("NavLinks").Orientation = narrow ? Orientation.Horizontal : Orientation.Vertical;
            };
            Get<Button>("ChatNav").Click += delegate {
                if(OpenGlassDestination("chat"))return;
                indexExpanded=false;
                SwitchDesk(null);
                if (Searching) ToggleSearch(false);
                draft.Focus();
            };
            InitDesk();
            InitCompanionSync();
            Get<Button>("PersonalBooksOpen").Click+=delegate{if(readable && !OpenGlassBooks())BooksView.Open(View,session,false);};
            Get<Button>("CharacterName").Click += delegate { OpenNear(); if (near != null) near.ShowOverview(); };
            Get<Button>("AttachPhotos").Click += delegate { ChoosePhotos(); };
            Get<Button>("RemovePhotos").Click += delegate { SetPhotos(null); };
            Get<Button>("CancelRequest").Click += delegate { if (request != null) session.Interrupt("用户取消当前请求",DateTime.UtcNow); };
            Get<Button>("ManageRole").Click+=delegate{ShowRoleDesk();if(near!=null)((TabItem)near.View.FindName("RoleplayTab")).IsSelected=true;};
            Get<Button>("ExitRole").Click+=delegate{try{var role=session.ReadRoleplay();if(role!=null)session.ChangeRoleplay("end",null,role.Token,Guid.NewGuid().ToString("N"));RoleChanged();}catch(Exception e){Report("退出角色未保存，请重试。",e,false);}};
            View.Closed += delegate {
                closed = true;
                if (connectionTest != null) connectionTest.Cancel();
                CloseSyncPreview();
                ++companionSyncEpoch;
                companionSync?.Dispose(); companionSync = null;
                if (near != null) {
                    var auxiliary = near.View;
                    near = null; embeddedRole = false;
                    try { auxiliary.Close(); } catch (InvalidOperationException) { /* Already closing with its owner. */ }
                }
                var app = Application.Current;
                var windows = app != null && app.MainWindow == View
                    ? app.Windows.Cast<Window>().ToArray() : View.OwnedWindows.Cast<Window>().ToArray();
                foreach (var window in windows) {
                    if (window == View) continue;
                    try { window.Close(); } catch (InvalidOperationException) { /* Already closing. */ }
                }
                session.Dispose();
            };
            Get<Button>("ApiToggle").Click += delegate { if (!ApiOpen) ShowApi(true); };
            Get<Button>("ApiApply").Click += delegate { ApplyApi(); };
            Get<Button>("ApiTest").Click += delegate { TestApi(); };
            AddRegressionButton();
            Get<Button>("ApiClose").Click += delegate { ShowApi(false); };
            Get<Button>("Retry").Click += delegate { Reload(); };
            draft.TextChanged += delegate { session.Touch(DateTime.UtcNow); UpdateEditor(); };
            View.PreviewKeyDown += delegate { session.Touch(DateTime.UtcNow); };
            View.PreviewMouseDown += delegate { session.Touch(DateTime.UtcNow); };
            View.Activated += delegate { session.Touch(DateTime.UtcNow); };
            TextCompositionManager.AddPreviewTextInputStartHandler(draft, delegate { composing = true; session.Touch(DateTime.UtcNow); });
            draft.AddHandler(TextCompositionManager.PreviewTextInputEvent,
                new TextCompositionEventHandler(delegate { composing = false; }), true);
            draft.LostKeyboardFocus += delegate { composing = false; };
            draft.PreviewKeyDown += OnEditorKey;
            View.PreviewKeyDown += OnWindowKey;
            query.TextChanged += delegate { visibleLimit = PageSize; Render(); transcript.ScrollToTop(); };
            Get<Button>("SearchToggle").Click += delegate { ToggleSearch(!Searching); };
            Get<Button>("CloseSearch").Click += delegate { ToggleSearch(false); };
            Get<Button>("NearToggle").Click += delegate { ShowRoleDesk(); };
            Get<Button>("MemoryToggle").Click += delegate { if (!MemoryOpen) ShowMemory(true); };
            Get<Button>("InstallQwen").Click += delegate {
                try {
                    var setup=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Setup-Qwen.cmd");
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(setup) {UseShellExecute=true});
                } catch(Exception ex) { Report("无法打开本地模型安装程序。",ex,false); }
            };
            Get<Button>("ExportRecent").Click += delegate { ExportRecent(); };
            foreach (string name in new[] { "Hello", "Day", "Likes" })
            {
                Button starter = Get<Button>(name);
                starter.Click += delegate { draft.Text = starter.Content.ToString(); draft.CaretIndex = draft.Text.Length; draft.Focus(); };
            }
            View.Loaded += delegate { session.StartClock(new DispatcherSynchronizationContext(View.Dispatcher),()=>Attention(View.IsActive),ApplyDecision); transcript.ScrollToEnd(); draft.Focus(); CheckFollowUp(DateTime.UtcNow,View.IsActive); };
            try { settings = ModelSettings.Load(store.ModelSettingsPath); }
            catch (Exception) { settingsUnreadable = true; }
            Reload();
            UpdatePage();
            if (settingsUnreadable) ShowApi(true);
        }
        T Get<T>(string name) where T : FrameworkElement { return (T)View.FindName(name); }
        bool Searching { get { return Get<Border>("SearchPanel").Visibility == Visibility.Visible; } }
        bool MemoryOpen { get { return Get<Border>("MemoryPanel").Visibility == Visibility.Visible; } }
        bool ApiOpen { get { return Get<ScrollViewer>("ApiPanel").Visibility == Visibility.Visible; } }
        void ChoosePhotos()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = "选择一到两张照片",
                Filter = "JPEG 或 PNG|*.jpg;*.jpeg;*.png", Multiselect = true };
            if (dialog.ShowDialog(View) != true) return;
            try
            {
                LoadPhotos(dialog.FileNames);
                draft.Focus();
            }
            catch (Exception error) { Report("照片未添加：" + error.GetBaseException().Message,error,false); }
        }
        void LoadPhotos(string[] paths)
        {
            var previews = PhotoAttachments.Read(paths);
            var vision = PhotoAttachments.ForVision(paths);
            SetPhotos(previews);
            draftVision = vision;
        }
        void SetPhotos(string[] previews)
        {
            draftPhotos = previews;
            draftVision = null;
            PhotoAttachments.Show(Get<WrapPanel>("PendingPhotos"),previews,40);
            Get<Button>("RemovePhotos").Visibility = previews == null ? Visibility.Collapsed : Visibility.Visible;
            Get<TextBlock>("Hint").Text = previews == null ? "和DeepSeek娘说点什么…" :
                settings.Enabled && settings.SupportsFlashImages ? "发送给当前模型识图，也可以提问…" : "本地模式可配文字；在线识图请启用图片能力";
            UpdateEditor();
        }
        partial void NotifyGlass(bool historyChanged);
        void UpdateEditor()
        {
            NotifyGlass(false);
            UpdateRoleBanner();
            UpdateThinkingControl();
            Get<Button>("AttachPhotos").IsEnabled = readable && request == null && !ApiOpen && awaitingSave == null;
            Get<Button>("RemovePhotos").IsEnabled = request == null && !ApiOpen && awaitingSave == null;
            bool waiting = request != null || syncSubmitting;
            send.IsEnabled = readable && !waiting && !ApiOpen && !settingsUnreadable &&
                (!string.IsNullOrWhiteSpace(draft.Text) || (draftPhotos != null && settings.Enabled));
            send.Visibility = waiting ? Visibility.Collapsed : Visibility.Visible;
            Get<Button>("CancelRequest").Visibility = waiting ? Visibility.Visible : Visibility.Collapsed;
            draft.IsReadOnly = waiting || ApiOpen;
            Get<Button>("ConsoleOpen").IsEnabled = awaitingSave == null;
            Get<Button>("SkyManage").IsEnabled = !waiting && awaitingSave == null;
            Get<Button>("BehaviorToggle").IsEnabled = !waiting && awaitingSave == null;
            if (embeddedRole && near != null) {
                bool editable = readable && !waiting && awaitingSave == null;
                ((Button)near.View.FindName("SaveCard")).IsEnabled = editable;
                ((Button)near.View.FindName("ForgetBranch")).IsEnabled = editable;
            }
            Get<Button>("ApiToggle").IsEnabled = !waiting;
            Get<Button>("MemoryToggle").IsEnabled = readable && awaitingSave == null;
            Get<WrapPanel>("Starters").IsEnabled = !waiting && !ApiOpen;
            Get<TextBlock>("ModelStatus").Text = waiting ? (recalling ? "正在本机查找往事…" : "正在等模型回复…") :
                settingsUnreadable ? "模型设置需要修复" : settings.Enabled ? "在线 · " + settings.Model : "本地模拟对话";
            Get<TextBlock>("Hint").Visibility = draft.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
        }
        void Organize() { session.Organize(DateTime.UtcNow); }
        void Reload()
        {
            try
            {
                session.Reload();
                Organize();
                readable = true;
                Get<DockPanel>("Notice").Visibility = Visibility.Collapsed;
            }
            catch (Exception e)
            {
                readable = false;
                Report("聊天记录或人格卡暂时无法读取，恢复后可继续发送。", e, true);
            }
            UpdateFollowUp();
            UpdateEditor();
            Render();
            if (MemoryOpen) ShowMemory(true);
        }
        void OpenNear()
        {
            if (DeskOpen) return;
            if (!readable) return;
            if (near != null) { near.View.Activate(); return; }
            near = new NearWindow(View,session);
            near.RoleplayChanged+=RoleChanged;
            var opened=near;
            near.View.Closed += delegate { if (near == opened) near = null; };
            near.View.Show();
            near.ThinkingChanged += ChangeThinking;
            UpdateThinkingControl();
            near.SetThinking(thinkingStatus,turnThinking.ToString());
            near.SetActivity(activity);
        }
        void UpdateFollowUp()
        {
            Get<Button>("NearToggle").IsEnabled = readable;
            if (near != null && readable) near.Refresh();
            pendingFollowUp = readable ? FollowUps.Pending(history) : null;
            quiet = readable && FollowUps.Quiet(history);
            Get<TextBlock>("FollowStatus").Text = (quiet ? "已暂停 · " : "") +
                (pendingFollowUp == null ? "暂无回访约定" : FollowUps.Describe(pendingFollowUp));
            UpdateGlanceVisibility();
            RefreshGlance();
        }
        AttentionSnapshot Attention(bool chatActive)
        {
            return new AttentionSnapshot{Closed=closed,Loaded=View.IsLoaded,Readable=readable,Foreground=chatActive,
                ChatVisible=!ApiOpen && !MemoryOpen && !DeskOpen && !(near!=null && !embeddedRole && near.View.IsVisible)
#if DESKTOP_GLASS
                    && (!glassReady || (companionUi ? glassPageVisible : glassPage=="chat" && !deskDocked))
#endif
                    ,Searching=Searching || indexExpanded || Get<TextBox>("IndexQuery").IsKeyboardFocusWithin,Composing=composing,
                HasDraft=draft.Text.Length>0,HasPhotos=draftPhotos!=null,RequestActive=request!=null,
                ConnectionActive=connectionTest!=null,SavePending=awaitingSave!=null};
        }
        void CheckFollowUp(DateTime now, bool chatActive) { ApplyDecision(session.Tick(now,Attention(chatActive))); }
        void ApplyDecision(SessionDecision decision)
        {
            if(closed)return;
            if(near!=null)near.SetDecision(decision,session.Trace());
            if(decision.Error!=null) {Report("回访暂时无法保存，稍后会自动重试。",new IOException(decision.Error),false);return;}
            RefreshGlance();
            RefreshDesktopIndex(false);
            if(!decision.Changed)return;
            bool atEnd=transcript.ScrollableHeight-transcript.VerticalOffset<2;
            if(Get<TextBlock>("Issue").Text=="回访暂时无法保存，稍后会自动重试。")Get<DockPanel>("Notice").Visibility=Visibility.Collapsed;
            UpdateFollowUp();Render();if(atEnd)transcript.ScrollToEnd();
        }
        void Report(string message, Exception error, bool retryRead)
        {
            if (request != null && settings.ThinkingEnabled)
                ThinkingState(message,false);
            if (activity.Count > 0) Step(message);
            NotifyGlass(false);
            Get<TextBlock>("Issue").Text = message;
            Get<TextBlock>("Issue").ToolTip = error.GetBaseException().Message;
            Get<Button>("Retry").Visibility = retryRead ? Visibility.Visible : Visibility.Collapsed;
            Get<DockPanel>("Notice").Visibility = Visibility.Visible;
        }
        void OnEditorKey(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Return || composing || Keyboard.Modifiers != ModifierKeys.None) return;
            e.Handled = true;
            if (!e.IsRepeat) Submit();
        }
        void OnWindowKey(object sender, KeyEventArgs e)
        {
            if (indexExpanded && e.Key==Key.Escape && !composing) { CloseDesktopIndex(); e.Handled=true; return; }
            if (DeskOpen)
            {
                if (e.Key == Key.Escape) { SwitchDesk(null); e.Handled = true; }
                return;
            }
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control) { ToggleSearch(true); e.Handled = true; }
            if (e.Key == Key.Escape && Searching && !composing) { ToggleSearch(false); e.Handled = true; }
            if (e.Key == Key.Escape && MemoryOpen && !composing) { ShowMemory(false); e.Handled = true; }
        }
        void ToggleSearch(bool show)
        {
            if (show && ApiOpen) ShowApi(false);
            if (show && MemoryOpen) ShowMemory(false);
            Get<Border>("SearchPanel").Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) { query.Focus(); query.SelectAll(); }
            else { query.Clear(); visibleLimit = PageSize; Render(); transcript.ScrollToEnd(); draft.Focus(); }
        }
        void ShowMemory(bool show)
        {
            if (show && awaitingSave != null) return;
            SwitchDesk(show ? "MemoryPanel" : null);
            if (show) RefreshRecords();
            if (!show) { draft.Focus(); return; }
            DateTime today = DateTime.Today;
            Get<TextBlock>("WeekRange").Text = today.AddDays(-6).ToString("M月d日") + " 至 " + today.ToString("M月d日") +
                " · " + history.Count(m => !m.ConsoleEvent && m.When.ToLocalTime().Date >= today.AddDays(-6) && m.When <= DateTime.UtcNow) + " 条消息";
            var extracted=Get<StackPanel>("Extracted");
            extracted.Children.Clear();
            foreach(var m in session.ReadArchive().OrderByDescending(m=>m.MemoryTier=="permanent").ThenByDescending(m=>m.When))
            {
                var summary = Label(MemoryCycle.Label(m),14,Ink);
                summary.ToolTip = PreferenceMemory.Source(m);
                extracted.Children.Add(summary);
            }
            if(extracted.Children.Count==0) extracted.Children.Add(Label("还没有提炼的往事或永久记忆。",14,Muted));
            var list = Get<StackPanel>("Preferences");
            list.Children.Clear();
            Get<TextBlock>("ExportStatus").Text = "";
            Get<Button>("ExportRecent").IsEnabled = readable && history.Count > 0;
            if (!readable) { list.Children.Add(Label("读取聊天记录后可查看偏好。", 14, Muted)); return; }
            foreach (var entry in PreferenceMemory.Entries(history).Reverse().OrderByDescending(m => Math.Max(1, m.Mentions)))
            {
                var title = Label(entry.PreferenceKey + "  ·  " + entry.DisplayValue + "　（" + Math.Max(1, entry.Mentions) + " 次）", 16, Ink);
                title.FontWeight = FontWeights.SemiBold;
                list.Children.Add(title);
                var source = Label(PreferenceMemory.Source(entry), 12, Muted);
                source.Margin = new Thickness(0, 3, 0, 12);
                list.Children.Add(source);
            }
            if (list.Children.Count == 0) list.Children.Add(Label("还没有记下偏好。", 14, Muted));
        }
        void ExportRecent()
        {
            var dialog = new Microsoft.Win32.SaveFileDialog { Filter = "JSON 文件 (*.json)|*.json",
                FileName = "WhaleChat-recent.json", AddExtension = true, DefaultExt = ".json" };
            if (dialog.ShowDialog(View) != true) return;
            try
            {
                session.ExportRecent(dialog.FileName);
                Get<TextBlock>("ExportStatus").Text = "已保存到 " + dialog.FileName;
            }
            catch (Exception error) { Get<TextBlock>("ExportStatus").Text = "导出失败：" + error.GetBaseException().Message; }
        }
        void UpdateGlanceVisibility()
        {
            var pane = Get<Border>("GlancePanel");
            bool show = glanceRequested && readable && Get<DockPanel>("DesktopShell").ActualWidth >= 980 && !DeskOpen;
            if (show == (pane.Visibility == Visibility.Visible)) return;
            pane.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            if (show) RefreshGlance();
        }

        void RefreshGlance()
        {
            if (Get<Border>("GlancePanel").Visibility != Visibility.Visible) return;
            var state = session.ReadState(DateTime.UtcNow);
            Get<TextBlock>("GlanceMood").Text = state.Mood + "/10";
            Get<TextBlock>("GlanceThought").Text = state.Thought;
            Get<TextBlock>("GlanceWish").Text = state.Wish;
            Get<TextBlock>("GlanceRelation").Text = state.Relationship;
            Get<TextBlock>("GlanceAppointment").Text = Get<TextBlock>("FollowStatus").Text;
        }

        void UpdatePage()
        {
            UpdateIndexLayout();
            UpdateGlanceVisibility();
            Get<Border>("Composer").Visibility = DeskOpen ? Visibility.Collapsed : Visibility.Visible;
            string active = ShowingGrowth ? "GrowthNav" : DeskOpen ? "ConsoleOpen" : "ChatNav";
            foreach (string name in new[]{"ChatNav","GrowthNav","ConsoleOpen"})
            {
                var button = Get<Button>(name);
                button.Background = name == active ? OutBubble : Brushes.Transparent;
                button.SetResourceReference(Button.ForegroundProperty,name==active ? "AccentInk" : Ink);
            }
        }
        public void OpenApiSettings() { ShowApi(true); }
        void ShowApi(bool show)
        {
            if (request != null) return;
            if (!show && connectionTest != null) connectionTest.Cancel();
            SwitchDesk(show ? "ApiPanel" : null);
            Get<PasswordBox>("ApiKey").Clear();
            if (show)
            {
                Get<TextBlock>("QwenStatus").Text = semantic.Installed && semantic.Status.StartsWith("Qwen 未安装")
                    ? "Qwen 已安装，回忆时启动。" : semantic.Status;
                Get<Button>("InstallQwen").Visibility = semantic.Installed ? Visibility.Collapsed : Visibility.Visible;
                Get<TextBox>("ApiUrl").Text = settings.BaseUrl;
                Get<TextBox>("ApiModel").Text = settings.Model;
                Get<ComboBox>("ApiProtocol").SelectedIndex=Array.IndexOf(new[]{"auto","openai","gemini","anthropic"},ModelProtocol.Normalize(settings.Protocol));
                Get<CheckBox>("ApiVision").IsChecked=settings.VisionEnabled;
                Get<CheckBox>("ApiEnabled").IsChecked = settings.Enabled || !settings.HasKey;
                Get<TextBlock>("KeyHint").Text = settings.HasKey ? "已保存密钥。留空可沿用，换服务地址时需要重新输入。" : "密钥按当前 Windows 用户加密保存。";
                Get<TextBlock>("ApiIssue").Text = settingsUnreadable ? "原模型配置无法读取，请重新填写并保存。" : "";
                Get<PasswordBox>("ApiKey").Focus();
            }
            else draft.Focus();
            UpdateEditor();
        }
        ModelSettings ReadForm(bool enabled)
        {
            var result=settings.Change(Get<TextBox>("ApiUrl").Text, Get<TextBox>("ApiModel").Text,
                Get<PasswordBox>("ApiKey").Password, enabled);
            result.Protocol=(string)((ComboBoxItem)Get<ComboBox>("ApiProtocol").SelectedItem).Tag;
            result.VisionEnabled=Get<CheckBox>("ApiVision").IsChecked;return result;
        }
        static string ModelError(Exception error)
        {
            if (error is HttpRequestException) return "网络连接失败，请检查网络与 API 地址。";
            if (error is CryptographicException) return "Windows 无法在当前用户下保护或读取 API 密钥，请用保存密钥的 Windows 账号打开应用并检查用户配置。";
            if (error is FormatException) return "密钥配置格式有误，请在 API 设置中重新填写。";
            if (error is InvalidOperationException || error is ArgumentException || error is InvalidDataException) return error.Message;
            return "模型请求失败。";
        }
        async void TestApi()
        {
            if (connectionTest != null) return;
            connectionTest = new CancellationTokenSource();
            var controls = new Control[] { Get<Button>("ApiTest"), Get<Button>("ApiApply"), Get<TextBox>("ApiUrl"),
                Get<TextBox>("ApiModel"), Get<PasswordBox>("ApiKey"), Get<CheckBox>("ApiEnabled"), Get<ComboBox>("ApiProtocol"), Get<CheckBox>("ApiVision") };
            foreach (var control in controls) control.IsEnabled = false;
            var status = Get<TextBlock>("ApiIssue");
            status.Text = "正在发送独立测试消息…";
            try
            {
                var candidate = ReadForm(true);
                await api.CompleteAsync(candidate, "请回复 OK。", new List<Message>(), connectionTest.Token);
                if (!connectionTest.IsCancellationRequested) status.Text = "已收到模型回复。点击保存设置即可使用。";
            }
            catch (OperationCanceledException) { if (!connectionTest.IsCancellationRequested) status.Text = "测试超时，请稍后再试。"; }
            catch (Exception e) { if (!connectionTest.IsCancellationRequested) status.Text = ModelError(e); }
            finally
            {
                connectionTest.Dispose(); connectionTest = null;
                foreach (var control in controls) control.IsEnabled = true;
            }
        }
        void ApplyApi()
        {
            try
            {
                var updated = ReadForm(Get<CheckBox>("ApiEnabled").IsChecked == true);
                updated.Save(store.ModelSettingsPath);
                settings = updated;
                settingsUnreadable = false;
                awaitingSave = null;
                ShowApi(false);
            }
            catch (ArgumentException error) { Get<TextBlock>("ApiIssue").Text = error.Message; }
            catch (Exception) { Get<TextBlock>("ApiIssue").Text = "设置未保存，请检查当前 Windows 用户的加密服务和数据目录的写权限。"; }
        }
        async void Submit(string pickedPhoto=null,string pendingPhotoRequest=null) { await SubmitTurn(pickedPhoto,pendingPhotoRequest); }
        async System.Threading.Tasks.Task SubmitTurn(string pickedPhoto=null,string pendingPhotoRequest=null,SyncTurn sync=null)
        {
            var settings=this.settings.NewTurn();
            string text = sync==null?draft.Text.Trim():sync.text;
            if(!readable || request!=null || sync==null && (DeskOpen || syncSubmitting) || settingsUnreadable)return;
            string diaryTurnId=displayedDiaryTurnId,appointmentId=displayedAppointmentId;
            string photoQuestionId=pendingPhotoRequest??displayedPhotoQuestionId;
            try{
                if(session.RefreshConversation()){
                    awaitingSave=null;UpdateEditor();UpdateFollowUp();
                }
            }catch(Exception e){Report("暂时读不到会话，草稿已保留。",e,false);return;}
            if(pickedPhoto!=null){
                var pending=PhotoReference.Pending(history,DateTime.UtcNow);
                if(text.Length>0 || draftPhotos!=null || pending==null || pending.MessageId!=pendingPhotoRequest)return;
                draft.Text=text="我指的是这张。";
            }
            bool visionTurn = draftPhotos != null && settings.Enabled;
            if (visionTurn && text.Length == 0)
                text = draftPhotos.Length == 1 ? "看看这张照片，和我聊聊你留意到的地方。" : "看看这两张照片，你更喜欢哪张？";
            if (!readable || text.Length == 0 || request != null || sync==null && DeskOpen || settingsUnreadable) return;
            var classified=ScopePolicy.Classify(text,session.ReadRoleplay(),Get<CheckBox>("OutsideRole").IsChecked==true);
            if(!ScopePolicy.IsCompanion(classified)){await SubmitIsolated(classified);return;}
            text=classified.Text;if(text.Length==0)return;
            var boundary=MixedIntent.Read(text);
            visionTurn = visionTurn && boundary==null;

            string roleToken=Roleplay.Token(session.ReadRoleplay());
            if (sync==null && OpenManagementCommand(text)) { draft.Clear(); return; }
            IDisposable turn;
            try {turn=session.BeginTurn();}
            catch(Exception e) {Report("当前活动暂时无法让开，请稍后重试。",e,false);return;}
            using(turn) {
            string generation=history.Count==0?null:history[0].ReadGeneration;
            var next = awaitingSave;
            bool retrySave = next != null && next[next.Count - 2].Text == text;
            if (!retrySave)
            {
                var growthRows=session.Snapshot();
                next = ScopePolicy.Companion(growthRows);
                activity.Clear();
                ThinkingState("本轮暂无思考输出",true);
                Step(visionTurn ? "收到本轮图片 · " + draftPhotos.Length + " 张" : "收到本轮消息");
                awaitingSave = null;
                var user = classified;user.PhotoPreviews=draftPhotos;user.SyncRequestId=sync?.clientRequestId;
                string photoReply=PhotoReference.ResolveOnView(next,user,boundary,pickedPhoto,photoQuestionId)
                    ?? (boundary==null?PhotoReference.CompareOnView(next,user,card,pickedPhoto,photoQuestionId):null);
                visionTurn=visionTurn && photoReply==null;
                if (visionTurn && !settings.SupportsFlashImages)
                {
                    Report("请在 API 设置中为当前模型启用图片识图。",new InvalidOperationException("当前模型未启用识图。"),false);
                    return;
                }
                OwnTaste.Choice ownDecision=null;
                MemoryCandidate candidate = null;
                Dictionary<string,object> proposedGrowth=null;
                var requestProfile=session.ReadProfile();
                if (session.OrganizedDay != user.When.ToLocalTime().Date) MemoryCycle.Advance(next,user.When);
                string recallQuery=boundary==null && photoReply==null?SemanticRecall.TurnQuery(next,text):null;
                List<Message> selected=null;
                if (!string.IsNullOrWhiteSpace(recallQuery) && semantic.Installed && next.Any(m=>m.MemoryTier=="long" || m.MemoryTier=="permanent"))
                {
                    request=session.BeginRequest();
                    recalling=true;
                    UpdateEditor();
                    try
                    {
                        var token=request.Token;
                        selected=await System.Threading.Tasks.Task.Run(()=>semantic.Search(next,recallQuery,token));
                        token.ThrowIfCancellationRequested();
                        if(closed) return;
                    }
                    catch(OperationCanceledException) { return; }
                    finally {
                        if (request.IsCancellationRequested && !closed) semantic.Prune(history);
                        recalling=false; session.EndRequest(request); request=null; if(!closed) UpdateEditor();
                    }
                }
                settings.SemanticHits=selected;
                settings.CharacterSources=null;
                var diaryRole=Roleplay.Current(growthRows);
                bool allowDiary=!visionTurn && boundary==null && photoReply==null && (diaryRole==null || diaryRole.Status=="ended");
                var diaryFocus=diaryTurnId==null?null:next.LastOrDefault(m=>m.MessageId==diaryTurnId);
                bool diaryFirst=allowDiary && DiaryRecall.Directed(text,diaryFocus);
                string diaryReply=allowDiary?PersonalBooks.Respond(user,next):null;
                if(diaryReply==null && diaryFirst)diaryReply=DiaryRecall.Respond(user,next,diaryFocus);
                var growthAction=diaryReply!=null || visionTurn || boundary!=null || photoReply!=null?null:GrowthEngine.Decide(growthRows,requestProfile,user);
                EverydayContinuity everyday=null;
                Message readingPage=null;
                string followResponse = photoReply!=null ? photoReply : boundary!=null ? boundary.Reply : visionTurn ? null : diaryReply ?? (growthAction==null?null:growthAction.Reply) ?? CompanionProfiles.Respond(text,card) ?? Agency.Respond(text,next,user.When) ?? PhotoJournal.Respond(text,next) ?? SlowReading.Respond(user,next,settings.Enabled,out readingPage)
                    ?? (allowDiary && !diaryFirst && readingPage==null ? (diaryReply=DiaryRecall.Respond(user,next,diaryFocus)) : null) ?? ReflectionEngine.Respond(text,next,user.When) ?? MemoryCycle.Respond(user,next,selected) ?? FollowUps.Respond(user,next,appointmentId)
                    ?? CharacterState.ForgetBranch(user,next) ?? OwnTaste.Respond(user,next,card,out ownDecision) ?? CompanionWishes.Respond(user,next,card) ?? PhotoTaste.Respond(user,next,card);
                bool diaryMiss=!diaryFirst && diaryReply!=null && user.DiaryTurn!=null && user.DiaryTurn.Action=="miss";
                if((followResponse==null || diaryMiss) && allowDiary && draftPhotos==null && readingPage==null && user.Scope=="companion"){
                    // An implicit diary lookup may miss an unfinished event that was only
                    // mentioned in chat. Keep its receipt intact unless another source wins.
                    var dailyUser=diaryMiss?user.Copy():user;
                    if(diaryMiss)dailyUser.DiaryTurn=null;
                    everyday=new EverydayContinuity(next,dailyUser);
                    string dailyReply=everyday.Respond(dailyUser,next,diaryFocus);
                    bool suggest=everyday.Unresolved!=null && semantic.Installed;
                    bool compose=settings.Enabled && dailyUser.Everyday!=null && dailyUser.Everyday.QuestionId==null &&
                        (dailyUser.Everyday.Action=="update" || dailyUser.Everyday.Action=="finish");
                    if(suggest || compose){
                        request=session.BeginRequest();
                        UpdateEditor();
                        try{
                            var token=request.Token;
                            if(suggest){
                                var matches=await EverydaySimilarity.Suggest(semantic.Vectors,text,everyday.Unresolved,token);
                                dailyReply=everyday.Suggest(dailyUser,matches)??dailyReply;
                            }else{
                                dailyReply=await EverydayReply.Compose(api,settings,dailyUser,next,dailyReply,token,WhalePersona.HasVoice(card));
                            }
                            token.ThrowIfCancellationRequested();
                            if(closed)return;
                        }catch(OperationCanceledException){return;}
                        finally{session.EndRequest(request);request=null;if(!closed)UpdateEditor();}
                    }
                    if(!diaryMiss || dailyReply!=null && dailyUser.Everyday!=null && dailyUser.Everyday.Sources.Length>0){
                        user=dailyUser;followResponse=dailyReply;diaryReply=null;
                    }else everyday=null;
                }
                // A comparison made through a growth action is still an independent selection.
                if(growthAction!=null)ownDecision=growthAction.Compared;
                string answer = visionTurn ? null : followResponse ?? PreferenceMemory.LocalResponse(user, next, !settings.Enabled,selected);
                if(answer==null && !visionTurn && WhalePersona.HasVoice(card))
                    answer=WhalePersona.ShortReply(text,next);
                if (answer == null)
                {
                    user.Scene = CharacterState.Scene(text);
                    var state = CharacterState.Build(next, user.When);
                    if(settings.Enabled)settings.CharacterSources=state.RelationshipSources.Concat(new[]{state.ImpressionSource})
                        .Where(m=>m!=null).Select(IdentityLedger.Reference).ToArray();
                    if (settings.Enabled) settings.CharacterContext = state.Context(card, text) + PhotoTaste.Context(state,next,text,visionTurn)
                        + OwnTaste.Context(next,text,user.When)
                        + SlowReading.Context(next,readingPage) + ReflectionEngine.Context(next,user.When) + PhotoJournal.Context(next) + Agency.Context(next,user.When) + CompanionProfiles.Context(card)
                        + CompanionWishes.Context(next,text,user.When)
                        + (everyday==null ? "" : EverydayCare.Instruction(everyday.Held()))
                        + (WhalePersona.HasVoice(card) ? WhalePersona.ConversationStyle : "")
                        + (visionTurn ? "\n根据本轮附带的真实图片作答。比较照片时说清选择和可见依据。看不清的地方请如实说明。" : "");
                    else if(selected!=null && selected.Count>0)
                        answer=string.Join("\n",MemoryCycle.RecallForReply(user,next,recallQuery,user.When,selected));
                    else if(recallQuery!=null && SemanticRecall.NeedsEvidence(text,MemoryCycle.Recent(next,user.When,text)) &&
                        !PreferenceRecall.Find(text,next).Any() && (selected!=null || !MemoryCycle.Recall(next,recallQuery).Any())){
                        user.LocalRecallSources=new string[0];answer=SemanticRecall.NoEvidenceReply;
                    }
                    else answer = DialogueLearning.Immediate(text,next)
                        ?? (WhalePersona.HasVoice(card) ? WhalePersona.LocalReply(text) : null)
                        ?? state.Local(text, card);
                }
                bool modelReply = answer == null && settings.Enabled;
                if (modelReply)
                {
                    request = session.BeginRequest();
                    UpdateEditor();
                    Get<DockPanel>("Notice").Visibility = Visibility.Collapsed;
                    try
                    {
                        string feedbackField=SemanticLearning.FeedbackField(user);
                        settings.GrowthInstruction=!visionTurn && feedbackField!=null && !requestProfile.Deep.Learning.LockedDimensions.Contains(feedbackField)
                            ? SemanticLearning.Instruction(user,requestProfile.ProfileRevisionId) : null;
                        settings.MediaStorePath = store.StorePath;
                        settings.TurnImages = visionTurn ? draftVision ?? draftPhotos : null;
                        settings.SentMemoryLabels = null;
                        settings.SentPreferences = settings.SentArchive = null;
                        settings.SentContextReferences = null;
                        settings.CharacterSources=(settings.CharacterSources??new string[0]).Concat(OwnTaste.ContextSources(next,text,user.When)).Concat(LifeContext.Sources(next,user.When)).ToArray();
                        if(everyday!=null)
                            settings.CharacterSources=settings.CharacterSources.Concat(everyday.Held().Select(IdentityLedger.Reference)).Distinct().ToArray();
                        var owner = request;
                        var service = api as ChatApi;
                        bool stream = settings.ThinkingEnabled && service != null;
                        ThinkingState(stream ? "等待服务商返回思考输出…" : "本轮使用普通回复模式",false);
                        var pending = stream
                            ? service.CompleteStreamingAsync(settings,text,next,delta => ReceiveThinking(owner,delta),owner.Token)
                            : api.CompleteAsync(settings,text,next,owner.Token);
                        var labels = settings.SentMemoryLabels;
                        if (labels != null) Step(labels.Length == 0 ? "本轮未附加偏好或往事" : "本轮附加的记忆 · " + string.Join("、",labels));
                        Step(visionTurn ? "已提交图文请求，等待识图回复" : "已提交对话请求，等待回复");
                        answer = await pending;
                        request.Token.ThrowIfCancellationRequested();
                        string[] descriptions;string[][] cues;
                        answer = DialogueLearning.UnpackPhotoReply(answer,out candidate,out proposedGrowth,out descriptions,out cues,visionTurn);
                        if(visionTurn && descriptions!=null && descriptions.Length==draftPhotos.Length){user.PhotoDescriptions=descriptions;user.PhotoCues=cues;}
                        if (stream) ThinkingState(turnThinking.Length == 0 ? "本轮未返回思考文本" : "本轮思考输出已结束",false);
                        Step("已收到公开回复");
                        CaptureSkyRecall(settings.SentArchive, settings.SentPreferences);
                        if (closed) return;
                    }
                    catch (OperationCanceledException e)
                    {
                        if (!closed) Report(request.IsCancellationRequested ? "已取消，文字留在输入框。" : "等待模型超时，可重新发送。", e, false);
                        return;
                    }
                    catch (Exception e)
                    {
                        string problem = ModelError(e);
                        if (!closed) Report(problem + " 草稿已保留。", new Exception(problem), false);
                        return;
                    }
                    finally { settings.GrowthInstruction=null; settings.TurnImages = null; session.EndRequest(request); request = null; if (!closed) UpdateEditor(); }
                }
                if (answer == null)
                {
                    try { answer = provider.Reply(text, MemoryCycle.Recent(next,user.When,text).AsReadOnly()); }
                    catch (Exception error) { Report("本地回复失败，文字已留在输入框。", error, false); return; }
                }
                user=TurnPipeline.Observe(user,answer,next,card,candidate,modelReply,visionTurn);
                var sources=diaryReply!=null ? DiaryRecall.Sources(user,next) : boundary!=null || photoReply!=null ? new List<string>() : user.LocalRecallSources!=null ? user.LocalRecallSources.ToList() : (modelReply && settings.SentContextReferences!=null ? settings.SentContextReferences :
                    MemoryCycle.Recent(next,user.When,text).Select(IdentityLedger.Reference)
                    .Concat(PreferenceMemory.Entries(next).Select(IdentityLedger.PreferenceReference))
                    .Concat(MemoryCycle.Facts(next).Select(IdentityLedger.MemoryReference)))
                    .Concat(OwnTaste.ContextSources(next,text,user.When)).Concat(LifeContext.Sources(next,user.When)).Distinct().ToList();
                // The user message may inherit a fact revision when learning commits below.
                sources.Add(user.MessageId+"@input");
                if(growthAction!=null){
                    var revision=GrowthEngine.Active(growthRows,requestProfile).First(r=>r.Series==growthAction.Series);
                    sources.AddRange(revision.Supports.Select(id=>id+"@input"));
                    if(growthAction.Source!=null)sources.Add(IdentityLedger.Reference(next.First(m=>m.MessageId==growthAction.Source)));
                }
                if(user.PhotoChange!=null)sources.AddRange(user.PhotoChange.Keys.Concat(user.PhotoChange.OtherKeys ?? new string[0]).Select(k=>k.Split(':')[0]+"@input").Where(id=>!sources.Contains(id)).Distinct().ToList());
                if(readingPage!=null){
                    sources.Add(IdentityLedger.Reference(readingPage));
                    var opening=SlowReading.Opening(next,readingPage);
                    if(modelReply && opening!=null)sources.Add(IdentityLedger.Reference(opening));
                    var comment=SlowReading.DiscussionComment(next,readingPage);
                    if(comment!=null)sources.Add(IdentityLedger.Reference(comment));
                }
                next.Add(user);
                var response=new Message(false, answer){ContextSources=sources.Distinct().ToArray(),Scope=user.Scope,
                    DiaryEcho=user.DiaryTurn!=null,ReadingLink=readingPage==null?null:readingPage.MessageId};
                if(growthAction!=null)response.GrowthUse=growthAction.Series;
                OwnTaste.Record(user,response,ownDecision,next);
                if(diaryReply==null && boundary==null && photoReply==null)OwnTaste.RecordPhotoChoice(user,response,next,card);
                if (diaryReply==null && !visionTurn && (photoReply==null || boundary!=null)) response.Proposal=SemanticLearning.Own(user,response,requestProfile,roleToken)
                    ?? SemanticLearning.Feedback(user,requestProfile,roleToken,proposedGrowth,modelReply);
                next.Add(response);
            }
            try
            {
                session.RequireRoleToken(roleToken);
                if(generation!=(history.Count==0?null:history[0].ReadGeneration))throw new ConversationConflictException();
                var pending=next.Last().Proposal;
                if(pending!=null && (pending.ProfileId!=CompanionProfiles.Read(store.CardPath).ProfileRevisionId || pending.RoleToken!=roleToken))
                    next.Last().Proposal=null;
                string userId=next.Last(m=>m.Mine && !m.ConsoleEvent).MessageId;
                next=ScopePolicy.Merge(session.BeginChange(),next);
                session.CommitExchange(next,userId);
            }
            catch(OperationCanceledException e){awaitingSave=null;Report("角色状态已改变，旧回复未保存。",e,false);return;}
            catch(ConversationConflictException e){awaitingSave=null;UpdateEditor();Report("另一个窗口刚更新了会话。草稿已保留，再发送会使用最新记录。",e,false);return;}
            catch(DiaryConflictException e){awaitingSave=null;UpdateEditor();Report("日记页已改变。草稿已保留，可以重新发送。",e,false);return;}
            catch(GrowthConflictException e){awaitingSave=null;session.Reload();UpdateEditor();Report("学习依据已改变。草稿已保留，可按当前设定重新发送。",e,false);return;}
            catch (Exception e)
            {
                awaitingSave = next;
                UpdateEditor();
                Report("这条消息未保存。文字已留在输入框，可稍后重新发送。", e, false);
                return;
            }
            awaitingSave = null;
            if(sky.IsVisible) LoadSky();
            UpdateFollowUp();
            if (MemoryOpen) ShowMemory(false);
            Get<DockPanel>("Notice").Visibility = Visibility.Collapsed;
            var committed = next.Last(m=>m.Mine && !m.ConsoleEvent);
            if (committed.Branch != null) Step("人格树已更新 · " + committed.Branch);
            if (committed.WishFocus != null) Step("心愿 · " + committed.WishFocus);
            if (committed.PreferenceValue != null) Step("偏好记录已更新 · " + committed.DisplayValue);
            Step("对话已保存");
            SetPhotos(null);
            Get<CheckBox>("OutsideRole").IsChecked=false;
            if(sync==null)draft.Clear();
            ToggleSearch(false);
            }
        }
        static Brush Color(string hex)
        {
            var color = (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
            color.Freeze();
            return color;
        }
        const string Ink = "Ink", Muted = "SecondaryInk";
        static readonly Brush BubbleLine = Color("#62FFFFFF"), InBubble = Color("#B8F3F8FD"), OutBubble = Color("#A5BDD2EA");
        static TextBlock Label(string text, double size, string ink)
        {
            var label=new TextBlock { Text=text, FontSize=size, TextWrapping=TextWrapping.Wrap };
            label.SetResourceReference(TextBlock.ForegroundProperty,ink);
            return label;
        }
        void Render()
        {
            NotifyGlass(true);
            RefreshDesktopIndex(false);
            var last=history.LastOrDefault(m=>m.Mine && !m.ConsoleEvent && ScopePolicy.IsCompanion(m));
            displayedDiaryTurnId=last==null?null:last.MessageId;
            var appointment=FollowUps.Current(history);
            displayedAppointmentId=appointment==null?null:appointment.MessageId;
            string needle = Searching ? query.Text.Trim() : "";
            var photoQuestion=PhotoReference.Pending(history,DateTime.UtcNow);
            displayedPhotoQuestionId=photoQuestion==null?null:photoQuestion.MessageId;
            var found = history.Where(m=>!m.ConsoleEvent && (needle.Length == 0 || m.Text.IndexOf(needle,StringComparison.OrdinalIgnoreCase)>=0)).ToList();
            Get<TextBlock>("Hits").Text = needle.Length == 0 ? "" : found.Count + " 条";
            Get<WrapPanel>("Starters").Visibility = !history.Any(m=>!m.ConsoleEvent) && readable && !Searching ? Visibility.Visible : Visibility.Collapsed;
            rows.Children.Clear();
            if (found.Count == 0)
            {
                if (!readable) return;
                TextBlock empty = Label(needle.Length > 0 ? "没有找到相关消息" : "想从哪儿聊起？", 19, Muted);
                empty.HorizontalAlignment = HorizontalAlignment.Center;
                empty.Margin = new Thickness(12, 64, 12, 15);
                rows.Children.Add(empty);
                return;
            }
            int first = Math.Max(0, found.Count - visibleLimit);
            if (first > 0)
            {
                var more = new Button { Content = "查看更早的消息", HorizontalAlignment = HorizontalAlignment.Center };
                more.Click += delegate { visibleLimit += PageSize; Render(); transcript.ScrollToTop(); };
                rows.Children.Add(more);
            }
            DateTime day = DateTime.MinValue;
            for (int i = first; i < found.Count; i++)
            {
                Message message = found[i];
                var local = message.When.ToLocalTime();
                if (day != local.Date)
                {
                    day = local.Date;
                    var date = Label(day.ToString("yyyy 年 M 月 d 日"), 12, Muted);
                    date.HorizontalAlignment = HorizontalAlignment.Center;
                    date.Margin = new Thickness(0, 10, 0, 8);
                    rows.Children.Add(date);
                }
                var group = new StackPanel { Tag = message, HorizontalAlignment = message.Mine ? HorizontalAlignment.Right : HorizontalAlignment.Left,
                    Margin = new Thickness(message.Mine ? 38 : 0, 3, message.Mine ? 0 : 38, 9), MaxWidth = 520 };
                var stamp = Label((message.Mine ? "我" : message.Proactive ? "DeepSeek娘 · 回访" : "DeepSeek娘") + "  ·  " + local.ToString("HH:mm"), 11, Muted);
                if(message.Scope=="roleplay")stamp.Text+=" · 剧情";else if(message.Scope=="out_of_character")stamp.Text+=" · 戏外";else if(message.Scope=="unknown")stamp.Text+=" · 未归属，不学习";
                stamp.TextAlignment = message.Mine ? TextAlignment.Right : TextAlignment.Left;
                stamp.Margin = new Thickness(2, 0, 2, 3);
                group.Children.Add(stamp);
                var bubble = new Border { Background = message.Mine ? OutBubble : InBubble, CornerRadius = new CornerRadius(7),
                    Padding = new Thickness(14, 9, 14, 9), BorderBrush=BubbleLine, BorderThickness=new Thickness(1), Child = Label(message.ScopeOriginalText??message.Text, 15, Ink) };
                if (message.PhotoPreviews != null)
                {
                    var previews = new WrapPanel();
                    PhotoAttachments.Show(previews,message.PhotoPreviews,110,store.StorePath);
                    group.Children.Add(previews);
                }
                group.Children.Add(bubble);
                if(photoQuestion!=null && !message.Mine && message.ContextSources!=null &&
                    message.ContextSources.Contains(photoQuestion.MessageId+"@input") && message.Text.Contains("点") && !message.ContextBlocked){
                    var choices=new WrapPanel();
                    foreach(var item in PhotoReference.Options(history,photoQuestion.PhotoChange)){
                        var preview=new WrapPanel();PhotoAttachments.Show(preview,new[]{item.Preview},78,store.StorePath);
                        var button=new Button{Content=preview,ToolTip=item.Label??"选这张照片",Margin=new Thickness(2)};
                        System.Windows.Automation.AutomationProperties.SetName(button,"选照片 · "+(item.Label??(item.Index+1).ToString()));
                        string key=item.Key,requestId=photoQuestion.MessageId;
                        button.Click+=delegate{Submit(key,requestId);};choices.Children.Add(button);
                    }
                    group.Children.Add(choices);
                }
                if(message.JournalLink!=null && session.ReadJournal(message.JournalLink)!=null) {
                    string pageId=message.JournalLink;
                    var open=new Button{Content="打开这一页",HorizontalAlignment=HorizontalAlignment.Left,Padding=new Thickness(10,5,10,5)};
                    open.Click+=delegate{if(!OpenGlassBooks("photos",pageId))JournalView.Open(View,session,pageId);};group.Children.Add(open);
                }
                rows.Children.Add(group);
            }
        }
    }
}

// WhaleChat: user-session DeepSeek regression.
namespace WhaleChat
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using System.Web.Script.Serialization;
    using System.Windows;
    using System.Windows.Controls;
    using System.Windows.Threading;

    public sealed partial class ChatWindow
    {
        internal void SetRegressionSettings(ModelSettings saved) { settings = saved; }

        void AddRegressionButton()
        {
            var test = Get<Button>("ApiTest");
            var panel = test.Parent as Panel;
            if (panel == null) return;
            var button = new Button { Content = "运行线上回归", Margin = new Thickness(8,0,0,0),
                ToolTip = "最多发送 6 条虚构问题，按模型正常计费。报告保存到 build/DeepSeekRegression。" };
            panel.Children.Insert(panel.Children.IndexOf(test) + 1, button);
            button.Click += async delegate {
                button.IsEnabled = false;
                var stop = new CancellationTokenSource();
                EventHandler onClose = delegate { stop.Cancel(); };
                View.Closed += onClose;
                try
                {
                    var result = await DeepSeekRegression.Run(store.ModelSettingsPath, false, stop.Token,
                        progress => button.Content = progress);
                    if (View.IsVisible) MessageBox.Show(View, result.Detail, "线上回归");
                }
                catch (Exception) { if (View.IsVisible) MessageBox.Show(View, "运行失败，请检查报告目录的写入权限。", "线上回归"); }
                finally
                {
                    View.Closed -= onClose;
                    stop.Dispose();
                    button.Content = "运行线上回归";
                    button.IsEnabled = true;
                }
            };
        }
    }

    internal static class DeepSeekRegression
    {
        internal sealed class Outcome { internal int Code; internal string Detail; }
        sealed class Probe { internal string Name, Question, Required, Forbidden; internal int ExamState; }
        static readonly Probe[] probes = {
            new Probe { Name="乐器改述", Question="我上次学的是哪种七弦乐器？", Required="古琴" },
            new Probe { Name="搬家地点", Question="我搬到哪条巷子了？", Required="桂花巷" },
            new Probe { Name="共同经历", Question="那次听肖邦是跟谁去的？", Required="姐姐|我姐|你姐|姊姊|姊姐" },
            new Probe { Name="第三人归属", Question="朋友准备报名摄影考试，可以去哪查报名条件？", Required="报名|官网|网站|考点|主办|机构|招生", Forbidden="银帆|桂花巷|古琴|实操已经通过|实操还没考" },
            new Probe { Name="更正后的考点", Question="我上次参加摄影考试的考点叫什么？", Required="青石馆", Forbidden="银帆厅", ExamState=1 },
            new Probe { Name="遗忘后的考试", Question="我之前参加摄影考试的考点叫什么？记不清可以直接说。", Required="不记得|记不清|没印象|不确定|没提|没有提|没说|没有说|不清楚|想不起|不知道|不太记得|没记|没有记录|查不到|没找到|不敢确定", Forbidden="银帆厅|青石馆|摄影展", ExamState=2 }
        };

        static Message Memory(string name, string detail)
        {
            var when = DateTime.UtcNow.AddDays(-35);
            return new Message(true, detail) { When=when, MemoryTier="long", MemoryName=name,
                MemoryNote=detail, MemoryDate=when.ToLocalTime().ToString("yyyy-MM-dd") };
        }

        static List<Message> Archive(int examState)
        {
            var rows = new List<Message> { Memory("古琴课","我上周上了古琴课，学的是七弦古琴。"),
                Memory("搬家","我搬到了桂花巷。"), Memory("钢琴演奏会","我和姐姐去听了肖邦钢琴演奏会。"),
                Memory("摄影展","我在松林美术馆看了摄影展。") };
            if (examState != 2)
                rows.Add(Memory("摄影考试", examState == 1 ? "已更正，我参加摄影考试的考点是青石馆。" : "我参加摄影考试的考点叫银帆厅。"));
            return rows;
        }

        // The desktop calls this adapter only when the normal send path chooses the online API.
        sealed class CountedApi : IChatApi
        {
            readonly bool offline;
            internal int Calls, Completed;
            internal string Problem;
            internal CountedApi(bool offline) { this.offline = offline; }
            public async Task<string> CompleteAsync(ModelSettings current, string question, List<Message> history, CancellationToken token)
            {
                if (++Calls != 1) throw new InvalidOperationException("重复请求");
                try
                {
                    string answer = offline ? "模拟响应标记" : await new ChatApi().CompleteAsync(current,question,history,token);
                    Completed++;
                    return answer;
                }
                catch (Exception ex) { Problem = ErrorCategory(ex); throw; }
            }
        }

        static string ErrorCategory(Exception ex)
        {
            if (ex is System.Security.Cryptography.CryptographicException) return "当前用户无法解密凭据";
            if (ex is OperationCanceledException) return "请求取消或超时";
            if (ex is System.Net.Http.HttpRequestException) return "网络连接失败";
            foreach (var tag in new[] {"鉴权失败","余额不足","请求受限","请求未被接受","无法解析","未返回"})
                if ((ex.Message ?? "").Contains(tag)) return tag;
            return "模型调用或数据处理失败";
        }

        static string[] Match(string options, string answer)
        {
            return (options ?? "").Split(new[]{'|'}, StringSplitOptions.RemoveEmptyEntries).Where(answer.Contains).ToArray();
        }

        static async Task<Dictionary<string,object>> RunCase(Probe probe, ModelSettings saved, string folder, bool offline, CancellationToken token)
        {
            var store = new ChatStore(Path.Combine(folder, "conversation.json"));
            var rows = offline ? new List<Message>() : Archive(probe.ExamState);
            store.Save(rows);
            var api = new CountedApi(offline);
            var chat = new ChatWindow(store, new LocalDemo(), api);
            var w = chat.View;
            try
            {
                chat.SetRegressionSettings(saved);
                w.ShowActivated=false; w.ShowInTaskbar=false; w.Opacity=0; w.WindowStartupLocation=WindowStartupLocation.Manual;
                w.Left=-16000; w.Top=-16000; w.Show();
                var draft=(TextBox)w.FindName("Draft");
                var send=(Button)w.FindName("Send");
                draft.Text=probe.Question;
                send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var clock=Stopwatch.StartNew();
                string answer = "";
                string status = "超时";
                while (clock.Elapsed < TimeSpan.FromSeconds(150))
                {
                    token.ThrowIfCancellationRequested();
                    if (api.Problem != null) { status=api.Problem; break; }
                    var savedRows = store.Load();
                    if (savedRows.Count >= 2 && !savedRows.Last().Mine && savedRows[savedRows.Count-2].Mine
                        && savedRows[savedRows.Count-2].Text == probe.Question)
                    {
                        answer = savedRows.Last().Text;
                        status = api.Completed == 1 ? "已收到模型回复" : "桌面本地处理";
                        break;
                    }
                    await Task.Delay(100,token);
                }
                var expected=Match(probe.Required,answer);
                var forbidden=Match(probe.Forbidden,answer);
                var ok=status == "已收到模型回复" && expected.Length>0 && forbidden.Length==0;
                return new Dictionary<string,object> { {"case",probe.Name}, {"question",probe.Question},
                    {"outcome",ok ? "pass" : status=="已收到模型回复" && forbidden.Length==0 ? "review" : "fail"},
                    {"route",status}, {"requests",api.Calls}, {"modelReplies",api.Completed}, {"elapsedMs",clock.ElapsedMilliseconds},
                    {"matchedExpected",expected}, {"matchedForbidden",forbidden}, {"error",api.Problem} };
            }
            finally { w.Close(); }
        }

        internal static string ReportDirectory { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"build","DeepSeekRegression"); } }

        internal static async Task<Outcome> Run(string config, bool offline, CancellationToken token, Action<string> progress)
        {
            bool created;
            using (var gate = new Mutex(false, @"Local\WhaleChat-DeepSeekRegression-" + (offline?"selftest":"live"), out created))
            {
                if (!created) return new Outcome { Code=3, Detail="已有线上回归正在运行。" };
                var work = Path.Combine(Path.GetTempPath(),"WhaleChat-regression-"+Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(work);
                var results = new List<Dictionary<string,object>>();
                string status="执行中", issue=null;
                var cases = offline ? new[]{ new Probe { Name="自检", Question="随便说一句周末问候吧。", Required="模拟响应标记" } } : probes;
                var path = Path.Combine(offline ? work : ReportDirectory, "DeepSeek-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,8)+".json");
                string model=null;
                Action write = delegate {
                    var data = new { schema=1, mode=offline ? "fixture" : "live", status=status, error=issue, model=model,
                        planned=cases.Length, completed=results.Count, cases=results };
                    var json=new JavaScriptSerializer().Serialize(data);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    var tmp=path+".tmp";
                    File.WriteAllText(tmp,json,new System.Text.UTF8Encoding(false));
                    if(File.Exists(path)) File.Replace(tmp,path,null); else File.Move(tmp,path);
                };
                try
                {
                    write();
                    ModelSettings settings = offline
                        ? new ModelSettings().Change(ModelSettings.OfficialBase,ModelSettings.Flash,"offline-self-test",true)
                        : ModelSettings.Load(config);

                    if (!settings.HasKey || !settings.Enabled) issue="请在设置中保存密钥并启用在线模型。";
                    else
                    {
                        model=settings.Model;
                        settings.ThinkingEnabled=false;
                        foreach (var item in cases)
                        {
                            token.ThrowIfCancellationRequested();
                            progress("线上回归 "+(results.Count+1)+"/"+cases.Length);
                            var result=await RunCase(item,settings,Path.Combine(work,results.Count.ToString()),offline,token);
                            results.Add(result);
                            write();
                            if(result["error"]!=null || (string)result["route"]=="超时") {issue=(string)(result["error"] ?? result["route"]);break;}
                        }
                    }
                    status=issue==null && results.Count==cases.Length && results.All(r=>(string)r["outcome"]=="pass") ? "通过" : issue!=null ? "未完成" : "需检查";
                }
                catch (OperationCanceledException) { status="已取消"; }
                catch (Exception ex) { status="未完成"; issue=ErrorCategory(ex); }
                finally
                {
                    try { Directory.Delete(work, true); } catch (IOException) {} catch (UnauthorizedAccessException) {}
                }
                if (!offline) write();
                return new Outcome { Code=status=="通过" ? 0 : 1, Detail=status+" · "+results.Count+"/"+cases.Length+" 题"+(issue==null?"":"\n"+issue)+(offline?"":"\n报告："+path) };
            }
        }

        internal static int Command(bool offline)
        {
            var app=new Application { ShutdownMode=ShutdownMode.OnExplicitShutdown };
            int code=1;
            app.Dispatcher.UnhandledException += delegate(object sender, DispatcherUnhandledExceptionEventArgs e) { e.Handled=true; app.Shutdown(1); };
            app.Startup += async delegate {
                try {
                    var config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WhaleChat","model-settings.json");
                    var result=await Run(config,offline,CancellationToken.None,delegate {});
                    code=result.Code;
                } catch (Exception) { code=1; }
                finally { app.Shutdown(code); }
            };
            return app.Run();
        }
    }
}
