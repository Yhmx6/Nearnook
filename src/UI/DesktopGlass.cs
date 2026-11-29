#if DESKTOP_GLASS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Shell;
using System.Windows.Media;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        const string GlassPage = "https://ui.whalechat.test/index.html";
        WebView2 glass;
        bool glassReady, glassQueued, glassHistoryDirty, glassProfileDirty;
        int glassLimit = PageSize;
        string glassPage = "chat", glassLocate;
        string commandReturnSection;
        System.Windows.IInputElement commandReturnFocus;
        readonly JavaScriptSerializer glassJson = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        static readonly SolidColorBrush GlassBackground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(222,231,240));
        readonly DispatcherTimer glassStartupTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        bool glassStarting;

        // Called before Application.Run shows the window, including its first non-client frame.
        bool companionUi;
        internal void PrepareGlassStartup(bool useCompanionUi = false)
        {
            companionUi = useCompanionUi;
            View.Loaded += BeginGlassLoad;
            View.PreviewKeyDown += (sender,e)=>{
                if(glassReady && DeskOpen && e.Key==System.Windows.Input.Key.K && System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control){e.Handled=true;OpenGlassCommands();}
            };
            if (DeskOpen || !readable || settingsUnreadable) return;
            Get<DockPanel>("DesktopShell").Visibility=Visibility.Collapsed;
            Get<ContentControl>("GlassHost").Visibility=Visibility.Visible;
            Get<ContentControl>("GlassHost").Margin=new Thickness(0);
            View.Background=GlassBackground;
            WindowChrome.SetWindowChrome(View,glassChrome);
        }
        async void BeginGlassLoad(object sender, RoutedEventArgs args)
        {
            View.Loaded-=BeginGlassLoad;
            glassStarting=true;
            glassStartupTimer.Tick+=GlassStartupExpired;
            glassStartupTimer.Start();
            View.Closed+=delegate { EndGlassStartup(); };
            try {
                await StartGlass();
            } catch(Exception error) {
                System.Diagnostics.Trace.WriteLine(error);
                // This path also works when the WebView2 SDK itself cannot be loaded.
                if(!closed && glassStarting){
                    EndGlassStartup();
                    RestoreNativeStartup();
                }
            }
        }
        void EndGlassStartup()
        {
            glassStarting=false;
            glassStartupTimer.Stop();
            glassStartupTimer.Tick-=GlassStartupExpired;
        }
        void GlassStartupExpired(object sender, EventArgs args)
        {
            if(!closed && glassStarting)DisableGlass();
        }
        void RestoreNativeStartup()
        {
            if(!companionUi) SetDeskDock(false);
            Get<TextBlock>("WorkbenchTitle").Visibility=CurrentDeskSection()=="role"?Visibility.Collapsed:Visibility.Visible;
            Get<ContentControl>("GlassHost").Visibility=Visibility.Collapsed;
            Get<DockPanel>("DesktopShell").Visibility=Visibility.Visible;
            Get<DockPanel>("WorkbenchCaption").Visibility=Visibility.Collapsed;
            desktopBackdrop=NativeTheme.Apply(View,false,false);
            WindowChrome.SetWindowChrome(View,null);
        }
        async System.Threading.Tasks.Task StartGlass()
        {
            var host = Get<ContentControl>("GlassHost");
            var back = Get<Button>("ReturnToGlass");
            try {
                string root = AppDomain.CurrentDomain.BaseDirectory;
                string assets = Path.Combine(root, "design", companionUi ? "companion-ui" : "glass");
                if (!File.Exists(Path.Combine(assets,"index.html"))) { DisableGlass(); return; }
                string arch = IntPtr.Size == 4 ? "x86" : (string.Equals(Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE"), "ARM64",StringComparison.OrdinalIgnoreCase) ? "arm64" : "x64");
                CoreWebView2Environment.SetLoaderDllFolderPath(Path.Combine(root,"vendor","WebView2","runtimes","win-"+arch,"native"));
                var env = await CoreWebView2Environment.CreateAsync(null,Path.Combine(store.DataDirectory,"WebView"),null);
                if (closed || !glassStarting) return;
                glass = new WebView2 { DefaultBackgroundColor=System.Drawing.Color.Transparent };
                host.Content = glass;
                // Keep a laid-out HWND while the page receives its first snapshot.
                host.Visibility = Visibility.Visible;
                View.Closed += delegate { if (glass != null) {glassReady=false; glass.Dispose(); glass=null;} };
                await glass.EnsureCoreWebView2Async(env);
                if (closed || !glassStarting) return;
                glass.ZoomFactorChanged+=delegate {SyncGlassViewport();};
                var core = glass.CoreWebView2;
                core.Settings.IsNonClientRegionSupportEnabled = true;
                View.StateChanged += delegate { if(glassReady) SyncWindowFrame(); };
                Get<Button>("WorkbenchMinimize").Click += delegate { SystemCommands.MinimizeWindow(View); };
                Get<Button>("WorkbenchMaximize").Click += delegate { ToggleMaximize(); };
                Get<Button>("WorkbenchClose").Click += delegate { SystemCommands.CloseWindow(View); };
                core.Settings.AreHostObjectsAllowed = false;
                if(SpeechTestDriver)await core.AddScriptToExecuteOnDocumentCreatedAsync("window.whaleSpeechTestDriver='deterministic';");
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.SetVirtualHostNameToFolderMapping("ui.whalechat.test",assets,CoreWebView2HostResourceAccessKind.Deny);
                string mediaDirectory=Path.Combine(store.DataDirectory,"media");
                Directory.CreateDirectory(mediaDirectory);
                core.SetVirtualHostNameToFolderMapping("media.whalechat.test",mediaDirectory,CoreWebView2HostResourceAccessKind.DenyCors);
                if (!companionUi) {
                    var catalog=(from stem in new[]{"coast-day","coast-night","coast-dusk","mountain-dawn"}
                                 from ext in new[]{".mp4",".webm"}
                                 let name=stem+ext where File.Exists(Path.Combine(assets,"wallpapers",name)) select name).ToArray();
                    await core.AddScriptToExecuteOnDocumentCreatedAsync("window.whaleRuntimeVideos="+glassJson.Serialize(catalog)+";");
                    if(closed || !glassStarting)return;
                }
                core.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e) { e.Cancel = e.Uri != GlassPage; };
                core.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
                core.PermissionRequested += delegate(object sender, CoreWebView2PermissionRequestedEventArgs e) { e.State=CoreWebView2PermissionState.Deny; };
                if(companionUi) core.WebMessageReceived += OnCompanionUiMessage;
                else core.WebMessageReceived += OnGlassMessage;
                core.ProcessFailed += delegate { if (!closed) DisableGlass(); };
                core.NavigationCompleted += delegate(object sender, CoreWebView2NavigationCompletedEventArgs e) { if (!e.IsSuccess && !closed) DisableGlass(); };
                Get<Button>("DeskMemoryList").Click+=delegate {OpenDeskSection("memory");};
                Get<Button>("DeskMemoryMap").Click+=delegate {OpenDeskSection("sky");};
                View.SizeChanged+=delegate {if(deskDocked)LayoutDeskDock();};
                Get<DockPanel>("WorkbenchCaption").MouseLeftButtonDown+=delegate(object sender,System.Windows.Input.MouseButtonEventArgs args){
                    if(!deskDocked || args.Handled)return;
                    if(args.ClickCount==2)ToggleMaximize();else View.DragMove();
                };
                back.Click += delegate { OpenGlassDestination("chat"); };
                core.Navigate(GlassPage);
            } catch (Exception e) {
                System.Diagnostics.Trace.WriteLine(e);
                if (!closed && glassStarting) DisableGlass();
            }
        }
        void DisableGlass()
        {
            EndGlassStartup();
            glassReady=false;
            RestoreNativeStartup();
            Get<ContentControl>("GlassHost").Content=null;
            if(glass!=null){glass.Dispose();glass=null;}
        }
        readonly WindowChrome glassChrome = new WindowChrome {
            CaptionHeight=0, ResizeBorderThickness=new Thickness(5), CornerRadius=new CornerRadius(18),
            GlassFrameThickness=new Thickness(0), UseAeroCaptionButtons=false
        };
        WindowChrome workbenchChrome;
        void ToggleMaximize()
        {
            View.WindowState=View.WindowState==WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
        bool desktopBackdrop;
        string glassSceneTone="day";
        int frostLevel=1;
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd,uint message,IntPtr wParam,IntPtr lParam);
        void SyncWindowFrame()
        {
            NativeTheme.ApplyCorners(View);
            SyncGlassViewport();
            bool maximized=View.WindowState==WindowState.Maximized;

            var button=Get<Button>("WorkbenchMaximize");
            button.Content=maximized?"\uE923":"\uE922";
            string label=maximized?"还原窗口":"最大化";
            System.Windows.Automation.AutomationProperties.SetName(button,label);
            button.ToolTip=label;
            PostGlass(new {kind="windowState",minimized=View.WindowState==WindowState.Minimized,maximized=maximized,desktopBackdrop=desktopBackdrop});
        }
        bool deskDocked;
        string shownSection;
        string CurrentDeskSection()
        {
            if(!DeskOpen)return null;
            if(ApiOpen)return "api";
            if(Get<DockPanel>("RolePage").Visibility==Visibility.Visible)return "role";
            if(Get<DockPanel>("SkyPage").Visibility==Visibility.Visible)return "sky";
            if(Get<ScrollViewer>("BehaviorPage").Visibility==Visibility.Visible)return "behavior";
            return "memory";
        }
        // WebView2's native scrollbar intersection paints an opaque system square behind
        // transparent web content. Keep the intersection outside the window on the free axis.
        void SyncGlassViewport()
        {
            if(glass==null)return;
            if(companionUi){glass.Margin=new Thickness(0);return;}
            bool topStrip=deskDocked && View.ActualWidth<760;
            double right=topStrip?Math.Ceiling(SystemParameters.VerticalScrollBarWidth)+2:0;
            double bottom=topStrip?0:Math.Ceiling(SystemParameters.HorizontalScrollBarHeight)+2;
            glass.Margin=new Thickness(0,0,-right,-bottom);
            if(glassReady)PostGlass(new {kind="viewportInset",right=right/glass.ZoomFactor,bottom=bottom/glass.ZoomFactor});
        }
        void LayoutDeskDock()
        {
            var host=Get<ContentControl>("GlassHost");
            var shell=Get<DockPanel>("DesktopShell");
            var caption=Get<DockPanel>("WorkbenchCaption");
            bool side=deskDocked && View.ActualWidth>=760;
            Grid.SetRow(host,deskDocked?0:1);
            Grid.SetRowSpan(host,side?2:1);
            host.Height=deskDocked && !side?102:double.NaN;
            host.Width=side?234:double.NaN;
            host.HorizontalAlignment=side?HorizontalAlignment.Left:HorizontalAlignment.Stretch;
            shell.Margin=caption.Margin=new Thickness(side?234:0,0,0,0);
            caption.Visibility=side?Visibility.Visible:Visibility.Collapsed;
            Get<Button>("ReturnToGlass").Visibility=deskDocked?Visibility.Collapsed:Visibility.Visible;
            SyncGlassViewport();
            if(deskDocked)PostGlass(new {kind="deskLayout",side=side,width=View.ActualWidth,height=View.ActualHeight});
        }
        void SetDeskDock(bool open)
        {
            deskDocked=open;
            LayoutDeskDock();
            Get<Border>("NavRail").Visibility=open?Visibility.Collapsed:Visibility.Visible;
            Get<Border>("DeskCategoryBar").Visibility=open?Visibility.Collapsed:Visibility.Visible;
            Get<Border>("MemoryViews").Visibility=Visibility.Collapsed;
            Get<Image>("DeskWallpaper").Visibility=open?Visibility.Visible:Visibility.Collapsed;
            Get<DockPanel>("DesktopShell").Visibility=open?Visibility.Visible:Visibility.Collapsed;
            if(open)Get<TextBlock>("WorkbenchTitle").Visibility=Visibility.Collapsed;
            if(!open)shownSection=null;
        }
        void SyncDeskSection()
        {
            if(commandReturnSection!=null)return;
            string section=CurrentDeskSection();
            if(section==null){
                if(deskDocked){SetDeskDock(false);glassPage="chat";PostGlass(new {kind="deskSection",section=""});PostGlass(new {kind="navigate",page="chat"});}
                return;
            }
            if(!deskDocked)SetDeskDock(true);
            Get<TextBlock>("WorkbenchTitle").Visibility=Visibility.Collapsed;
            Get<Border>("MemoryViews").Visibility=(section=="memory" || section=="sky")?Visibility.Visible:Visibility.Collapsed;
            Get<Button>("DeskMemoryList").FontWeight=section=="memory"?FontWeights.SemiBold:FontWeights.Normal;
            Get<Button>("DeskMemoryMap").FontWeight=section=="sky"?FontWeights.SemiBold:FontWeights.Normal;
            if(section!=shownSection){
                string panel=section=="role"?"RolePage":section=="api"?"ApiPanel":section=="behavior"?"BehaviorPage":section=="sky"?"SkyPage":"MemoryPanel";
                NativeTheme.Reveal(Get<FrameworkElement>(panel));
                shownSection=section;glassPage="desk";
                PostGlass(new {kind="deskSection",section=section,revision=card.ProfileVersion});
            }
        }
        void OpenDeskSection(string section)
        {
            if(section=="devices"){
                OpenDeskSection("api");
                var current=(DependencyObject)Get<TextBlock>("QwenStatus");
                while(current!=null && !(current is Expander))current=LogicalTreeHelper.GetParent(current) ?? VisualTreeHelper.GetParent(current);
                var expander=current as Expander;
                if(expander!=null){expander.IsExpanded=true;expander.BringIntoView();}
                return;
            }
            string name;
            switch(section){
                case "memory":name="MemoryToggle";break;
                case "sky":name="SkyToggle";break;
                case "role":name="NearToggle";break;
                case "behavior":name="BehaviorToggle";break;
                case "api":name="ApiToggle";break;
                default:return;
            }
            if(DeskOpen && CurrentDeskSection()==section)return;
            var button=Get<Button>(name);
            if(button.IsEnabled)button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            else PostGlass(new {kind="notice",text="当前操作结束后可打开这个分区。"});
        }
        void SetDeskWallpaper(string value)
        {
            var image=Get<Image>("DeskWallpaper");
            image.Source=null;
            if(string.IsNullOrEmpty(value)||value.Length>12000000)return;
            const string mediaOrigin="https://media.whalechat.test/";
            bool localMedia=value.StartsWith(mediaOrigin,StringComparison.Ordinal);
            int comma=value.IndexOf(',');
            if(!localMedia && (comma<0 || !new[]{"data:image/png;base64","data:image/webp;base64","data:image/jpeg;base64"}.Contains(value.Substring(0,comma))))return;
            try {
                var bytes=localMedia ? MediaStore.Bytes("media:"+value.Substring(mediaOrigin.Length),store.StorePath) : Convert.FromBase64String(value.Substring(comma+1));
                using(var source=new MemoryStream(bytes)){
                    var bitmap=new System.Windows.Media.Imaging.BitmapImage();
                    bitmap.BeginInit();bitmap.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                    bitmap.DecodePixelWidth=1600;bitmap.StreamSource=source;bitmap.EndInit();bitmap.Freeze();
                    image.Source=bitmap;
                }
            }catch(Exception e){System.Diagnostics.Trace.WriteLine(e);}
        }
        bool GlassWorkbench { get { return glassReady && !companionUi; } }
        bool OpenGlassBooks(string tab = "photos", string id = null)
        {
            if(!GlassWorkbench)return false;
            if(!readable || awaitingSave!=null)return true;
            SwitchDesk(null);SetDeskDock(false);glassPage="books";ShowGlass(true);
            PostGlass(new {kind="bookDestination",tab=tab,id=id});NotifyGlass(true);
            return true;
        }
        bool OpenGlassDestination(string page)
        {
            if(!glassReady || Get<ContentControl>("GlassHost").IsVisible)return false;
            SwitchDesk(null);
            glassPage=page;
            ShowGlass(true);
            PostGlass(new {kind="navigate",page=page});
            NotifyGlass(true);
            return true;
        }
        void ShowGlass(bool show)
        {
            Get<ContentControl>("GlassHost").Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            Get<DockPanel>("DesktopShell").Visibility = show ? Visibility.Collapsed : Visibility.Visible;
            Get<DockPanel>("WorkbenchCaption").Visibility=!show && glassReady?Visibility.Visible:Visibility.Collapsed;
            if(!show && glassReady && workbenchChrome==null) {
                workbenchChrome=(WindowChrome)glassChrome.Clone();
                workbenchChrome.CaptionHeight=32;
            }
            WindowChrome.SetWindowChrome(View,show?glassChrome:glassReady?workbenchChrome:null);
            desktopBackdrop=NativeTheme.Apply(View,glassReady,show);
            if(show){
                SyncWindowFrame();
                if(glass!=null)glass.Focus();
            }
        }
        void OnGlassMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (closed || e.Source != GlassPage || glass == null) return;
            try {
                var data = glassJson.Deserialize<Dictionary<string,string>>(e.WebMessageAsJson);
                string action, value;
                if (data==null || !data.TryGetValue("action",out action)) return;
                data.TryGetValue("value",out value);
                if (action=="ready") {
                    EndGlassStartup();
                    glassReady=true; glassProfileDirty=true; ShowGlass(!DeskOpen && readable && !settingsUnreadable); NotifyGlass(true);return;
                }
                if (!glassReady || !Get<ContentControl>("GlassHost").IsVisible) return;
                if(NativeCapture(action))return;
                if(GlassSpeechMessage(action,data))return;
                session.Touch(DateTime.UtcNow);
                if(GlassWorkbenchMessage(action,data))return;
                switch(action) {
                    case "commandOpen": OpenGlassCommands();return;
                    case "commandClose":
                        var section=commandReturnSection;var focus=commandReturnFocus;commandReturnSection=null;commandReturnFocus=null;
                        if(section!=null){
                            if(value=="cancel"){SetDeskDock(true);SyncDeskSection();View.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(()=>{if(focus!=null)System.Windows.Input.Keyboard.Focus(focus);}));}
                            else SwitchDesk(null);
                        }
                        return;
                    case "commandIndex":
                        SendGlassPage("books");SendGlassPage("growth");PostGlass(new {kind="commandIndexReady"});return;
                    case "resize":
                        int edge;
                        if(View.WindowState==WindowState.Normal && int.TryParse(value,out edge) && edge>=1 && edge<=8){
                            ReleaseCapture();
                            PostMessage(new WindowInteropHelper(View).Handle,0x0112,new IntPtr(0xF000+edge),IntPtr.Zero);
                        }
                        return;
                    case "sceneTone":
                        if(value=="day" || value=="dawn" || value=="dusk" || value=="night")glassSceneTone=value;
                        NativeTheme.SetScene(View,value);return;
                    case "optics":
                        NativeTheme.SetOptics(View,value);
                        return;
                    case "material":
                        var values=(value ?? "").Split(',');
                        int amount, level;
                        if(values.Length==2 && int.TryParse(values[0],out amount) && amount>=0 && amount<=100 &&
                           int.TryParse(values[1],out level) && level>=0 && level<=3){
                            bool frostChanged=level!=frostLevel;
                            frostLevel=level;
                            NativeTheme.SetMaterial(View,amount,frostLevel);
                            var wallpaper=Get<Image>("DeskWallpaper");
                            wallpaper.Opacity=1-.22*amount/100.0;
                            wallpaper.Effect=frostLevel==0?null:new System.Windows.Media.Effects.BlurEffect{Radius=frostLevel==1?18:frostLevel==2?24:32};
                            if(frostChanged && desktopBackdrop)NativeTheme.Apply(View,true,true);
                        }
                        return;
                    case "window":
                        if(value=="minimize") SystemCommands.MinimizeWindow(View);
                        else if(value=="maximize")ToggleMaximize();
                        else if(value=="close") SystemCommands.CloseWindow(View);
                        return;
                    case "touch": return;
                    case "handoff": if(request==null) draft.Text=value??""; return;
                    case "send":
                        if (request!=null || DeskOpen) break;
                        draft.Text=value??"";
                        if(send.IsEnabled) Submit();
                        else PostGlass(new {kind="notice", text="请填写消息，或到控制台检查模型与照片设置。"});
                        break;
                    case "cancel":
                        if(request!=null) session.Interrupt("用户取消当前请求",DateTime.UtcNow);
                        break;
                    case "photo": if(Get<Button>("AttachPhotos").IsEnabled)ChoosePhotos(); break;
                    case "removePhoto":
                        int n;
                        if(request==null && draftPhotos!=null && int.TryParse(value,out n) && n>=0 && n<draftPhotos.Length){
                            var photos=draftPhotos.Where((p,i)=>i!=n).ToArray();
                            var vision=draftVision==null?null:draftVision.Where((p,i)=>i!=n).ToArray();
                            SetPhotos(photos.Length==0?null:photos);draftVision=vision;
                        }
                        break;
                    case "quickQuiet":
                    case "quickCancelFollowUp":
                    case "quickRoleplay":
                    case "quickOutsideRole":
                        string expected;
                        data.TryGetValue("expected",out expected);
                        GlassShortcut(action,value,expected);
                        break;
                    case "profile": glassProfileDirty=true; break;
                    case "locate":
                        var entries=history.Where(m=>!m.ConsoleEvent).ToList();
                        int index=entries.FindIndex(m=>m.MessageId==value && !m.ContextBlocked && m.MemoryTier!="removed");
                        if(index<0){PostGlass(new {kind="notice",text="这条原话已无法定位。"});break;}
                        glassLimit=Math.Max(glassLimit,entries.Count-index);
                        glassPage="chat"; glassLocate=value; glassHistoryDirty=true;
                        break;
                    case "older": glassLimit+=PageSize; glassHistoryDirty=true; break;
                    case "deskWallpaper": SetDeskWallpaper(value);return;
                    case "deskSection": if(deskDocked)OpenDeskSection(value);break;
                    case "page":
                        if(value=="chat" || value=="books" || value=="growth" || value=="desk"){
                            if(value=="desk"){if(!DeskOpen)OpenDeskSection(request==null?"memory":"role");}
                            else {
                                if(deskDocked){SwitchDesk(null);SetDeskDock(false);PostGlass(new {kind="deskSection",section=""});}
                                glassPage=value;SendGlassPage();
                            }
                        }
                        break;
                    case "manage":
                        if(value=="books" && OpenGlassBooks()){PostGlass(new {kind="notice",text="可直接筛选、批注和整理手记。"});break;}
                        if(value=="growth" && GlassWorkbench){OpenDeskSection("role");if(near!=null)((TabItem)near.View.FindName("TimelineTab")).IsSelected=true;break;}
                        string control;
                        switch (value) {
                            case "books": control="BooksNav"; break;
                            case "growth": control="GrowthNav"; break;
                            case "sky": control="SkyToggle"; break;
                            case "api": control="ApiToggle"; break;
                            case "memory": control="MemoryToggle"; break;
                            case "behavior": control="BehaviorToggle"; break;
                            default: return;
                        }
                        var button=Get<Button>(control);
                        if(button.IsEnabled)button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        else PostGlass(new {kind="notice",text="请等待当前操作结束后再打开。"});
                        break;
                    case "retry": Reload(); break;
                }
                NotifyGlass(false);
            } catch(Exception error) {
                System.Diagnostics.Trace.WriteLine(error);
                PostGlass(new {kind="notice",text=error is InvalidOperationException?error.Message:"操作未完成，请在当前分区重试。"}); NotifyGlass(false);
            }
        }
        void OpenGlassCommands()
        {
            if(DeskOpen){
                commandReturnSection=CurrentDeskSection();commandReturnFocus=System.Windows.Input.Keyboard.FocusedElement;
                SetDeskDock(false);glassPage="chat";ShowGlass(true);PostGlass(new {kind="deskSection",section=""});PostGlass(new {kind="navigate",page="chat"});NotifyGlass(true);
            }
            PostGlass(new {kind="openCommands"});
        }
        void GlassShortcut(string action,string value,string expected)
        {
            if (!readable || request!=null || awaitingSave!=null || DeskOpen || glassPage!="chat")
                throw new InvalidOperationException("请等待当前操作结束。");
            session.RefreshConversation();
            if(action=="quickRoleplay" && value=="open"){
                OpenDeskSection("role");
                if(near!=null)((TabControl)near.View.FindName("CharacterTabs")).SelectedIndex=9;
                return;
            }
            if(action=="quickQuiet" || action=="quickCancelFollowUp"){
                bool saved=ChangeData("BehaviorResult",delegate(List<Message> next,Message stamp){
                    if(action=="quickQuiet"){
                        bool current=FollowUps.Quiet(next);
                        if(expected!=(current?"true":"false"))throw new InvalidOperationException("安静模式已改变，请重新选择。");
                        stamp.QuietMode=!current;
                    }else{
                        var entry=FollowUps.Current(next);
                        if(entry==null || entry.MessageId!=expected)throw new InvalidOperationException("约定已更新，请核对当前话题。");
                        next[next.IndexOf(entry)]=entry.WithFollowUpState("cancelled");
                    }
                });
                if(!saved)PostGlass(new {kind="notice",text=Get<TextBlock>("BehaviorResult").Text});
                UpdateFollowUp();return;
            }
            var role=session.ReadRoleplay();
            if(Roleplay.Token(role)!=expected)throw new InvalidOperationException("角色状态已改变，请重新选择。");
            var outside=Get<CheckBox>("OutsideRole");
            if(action=="quickOutsideRole"){
                if(role!=null && (role.Status=="active" || role.Status=="paused"))outside.IsChecked=value=="true";
            }else if(new[]{"diner","pause","resume","end"}.Contains(value)){
                session.ChangeRoleplay(value=="diner"?"start":value,value=="diner"?WhalePersona.Diner():null,expected,Guid.NewGuid().ToString("N"));
                outside.IsChecked=false;RoleChanged();
            }
        }

        partial void NotifyGlassThinking()
        {
            if(companionUi || !glassReady || closed || request==null)return;
            int count=Math.Min(600,turnThinking.Length);
            PostGlass(new {kind="thinking",status=thinkingStatus,text=turnThinking.ToString(turnThinking.Length-count,count)});
        }

        partial void NotifyGlass(bool historyChanged)
        {
            if(companionUi){NotifyCompanionUi(historyChanged);return;}
            if(!glassReady || closed) return;
            glassHistoryDirty |= historyChanged;
            if(glassQueued) return;
            glassQueued=true;
            View.Dispatcher.BeginInvoke(new Action(delegate {
                glassQueued=false;
                if(!glassReady || closed) return;
                try {
                    if(Get<ContentControl>("GlassHost").IsVisible)SyncDeskSection();
                    if(glassHistoryDirty) {
                        glassHistoryDirty=false;
                        var rows=history.Where(m=>!m.ConsoleEvent).ToList();
                        int first=Math.Max(0,rows.Count-glassLimit);
                        // Deliver bounded batches even when the saved conversation contains many photos.
                        PostGlass(new {kind="historyStart",older=first>0});
                        for(int i=first;i<rows.Count;i+=20){
                            var messages=rows.Skip(i).Take(20).Select(m=> new {
                                id=m.MessageId, sender=m.Mine?"user":"bot", text=m.Text??"",
                                spokenLength=m.SpokenLength,speechState=m.SpeechState,speechInterrupted=m.SpeechInterrupted,
                                day=m.When.ToLocalTime().ToString("yyyy年M月d日"), time=m.When.ToLocalTime().ToString("HH:mm"),
                                scope=m.Scope, proactive=m.Proactive, photos=(m.PhotoPreviews??new string[0]).Select((p,k)=>new {src=PhotoUrl(p),title="照片 "+(k+1)}).Where(p=>p.src!=null).ToArray()
                            }).ToArray();
                            PostGlass(new {kind="historyBatch",messages=messages});
                        }
                        PostGlass(new {kind="historyEnd"});
                        if(glassLocate!=null){PostGlass(new {kind="locate",id=glassLocate});glassLocate=null;}
                        glassProfileDirty=true;
                        SendGlassPage();
                    }
                    if(glassProfileDirty && readable){
                        glassProfileDirty=false;
                        var s=session.ReadState(DateTime.UtcNow);
                        PostGlass(new {kind="profile",mood=s.Mood+"/10",thought=s.Thought,facts=new[]{card.Self,s.Impression,s.Relationship}});
                    }
                    var role=session.ReadRoleplay();
                    var mark=SlowReading.Pages(history).LastOrDefault();
                    if(mark!=null && mark.Reading.Part+1>=SlowReading.Book(mark.Reading.Book,history).Parts.Length)mark=null;
                    var companion=new {quiet=FollowUps.Quiet(history),hasFollowUp=pendingFollowUp!=null,
                        followUp=pendingFollowUp==null?"":FollowUps.Describe(pendingFollowUp),followId=pendingFollowUp==null?"":pendingFollowUp.MessageId,
                        roleplayStatus=role==null?"none":role.Status,roleplayName=role==null?"":role.Definition.Name,token=Roleplay.Token(role),
                        outsideRole=Get<CheckBox>("OutsideRole").IsChecked==true,readingTitle=mark==null?"":SlowReading.Position(mark,history)};
                    PostGlass(new { kind="editor",ownedWindows=View.OwnedWindows.Count,companion,recalling,busy=request!=null||syncSubmitting,draft=draft.Text,notice=Get<DockPanel>("Notice").Visibility==Visibility.Visible?Get<TextBlock>("Issue").Text:"",
                        retry=Get<DockPanel>("Notice").Visibility==Visibility.Visible && Get<Button>("Retry").Visibility==Visibility.Visible,model=settings.Enabled?"在线 · "+settings.Model:"本地模拟对话",
                        photos=(draftPhotos??new string[0]).Select(PhotoUrl).ToArray() });
                } catch(Exception error) {System.Diagnostics.Trace.WriteLine(error);DisableGlass();}
            }),DispatcherPriority.Background);
        }
        void SendGlassPage(string destination = null)
        {
            destination=destination??glassPage;
            if(!readable || destination=="chat")return;
            if(destination=="books"){
                var books=session.OpenBooks();
                PostGlass(GlassBookshelf.Snapshot(history));
                PostGlass(new {kind="bookStart",journalPaused=PhotoJournal.Paused(history),readingDaily=SlowReading.Daily(history,DateTime.UtcNow),readingMuted=SlowReading.Muted(history,DateTime.UtcNow)});
                foreach(var leaf in books.Album){
                    var page=leaf.Row.Journal;
                    PostGlass(new {kind="album",id=page.Id,captionVersion=page.CaptionVersion,savedAt=page.Saved.ToLocalTime().ToString("yyyy-MM-dd HH:mm"),sourceText=leaf.Source.Text??"",
                        agencyNote=leaf.Row.Goal!=null?Agency.Describe(history,leaf.Row,DateTime.UtcNow):"",diaryDay=books.Diary.FirstOrDefault(p=>p.AlbumId==page.Id)?.Day??"",
                        title=page.Title,caption=page.Caption,reason=page.Reason,
                        date=page.Saved.ToLocalTime().ToString("yyyy-MM-dd"),source=leaf.Source.MessageId,src=PhotoUrl(leaf.Source.PhotoPreviews[page.PhotoIndex])});
                }
                var reading=SlowReading.Pages(history).AsEnumerable().Reverse().Select(row=>{
                    var page=row.Reading;var book=SlowReading.Book(page.Book,history);var part=book.Parts[page.Part];
                    var comment=SlowReading.LastComment(history,row);
                    var link=history.LastOrDefault(m=>!m.ConsoleEvent && !m.ContextBlocked && m.ReadingLink==row.MessageId && ScopePolicy.IsCompanion(m));
                    return new {pageId=row.MessageId,bookId=page.Book,title=book.Label,chapter=(page.Part+1)+"/"+book.Parts.Length+" · "+part.Title,quote=part.Text,
                        feeling=page.Feeling,comment=comment==null?"":comment.Text,day=row.When.ToLocalTime().ToString("yyyy-MM-dd"),
                        source=row.MessageId,chatSource=row.ConsoleEvent?(link==null?null:link.MessageId):row.MessageId};
                }).ToArray();
                var readIds=new HashSet<string>(reading.Select(p=>p.source));
                var albumSources=books.Album.ToDictionary(p=>p.Row.MessageId,p=>p.Source.MessageId);
                PostGlass(new {kind="diary",reading,items=books.Diary.Where(d=>!readIds.Contains(d.SourceId))
                    .OrderByDescending(d=>d.When).Select(d=>new {diaryId=d.SourceId,albumId=d.AlbumId??"",day=d.Day,title=d.Heading,summary=d.Body,
                        source=albumSources.ContainsKey(d.SourceId)?albumSources[d.SourceId]:d.SourceId}).ToArray()});
            } else if(destination=="growth"){
                var s=session.ReadState(DateTime.UtcNow);
                var activeSeries=new HashSet<string>(GrowthEngine.Active(history,card).Select(r=>r.Id));
                var moments=new List<Dictionary<string,object>>();
                Action<DateTime,string,string,string,Dictionary<string,object>> add=(time,kind,title,body,fields)=>{
                    fields["id"]=kind+":"+time.Ticks+":"+title;
                    fields["time"]=time;fields["date"]=time.ToLocalTime().ToString("yyyy-MM-dd");fields["kind"]=kind;fields["title"]=title;fields["body"]=body;moments.Add(fields);
                };
                foreach(var m in history.Where(m=>m.Growth!=null && !m.ContextBlocked)){
                    var g=m.Growth;
                    var effect=history.LastOrDefault(r=>r.GrowthUse==g.Series && !r.ContextBlocked && !r.ConsoleEvent);
                    add(m.When,"跨日成长",GrowthEngine.Label(g.Field)+" · "+NearWindow.StageLabel(g.Stage),g.Reason,new Dictionary<string,object>{
                        {"series",g.Series},{"stage",g.Stage},{"live",activeSeries.Contains(g.Id)},
                        {"delta",g.Before.ToString("0.##")+" → "+g.After.ToString("0.##")},{"contexts",string.Join("、",g.Contexts??new string[0])},
                        {"source",(g.Supports??new string[0]).FirstOrDefault()??m.MessageId},{"approveTarget",effect==null?"":effect.MessageId}});
                }
                var excluded=new HashSet<string>(history.Where(m=>m.GrowthCommand=="exclude").Select(m=>m.GrowthTarget));
                foreach(var p in SemanticLearning.Current(history,card).Where(p=>!excluded.Contains(p.SourceId))){
                    var source=history.FirstOrDefault(m=>m.MessageId==p.SourceId);
                    add(source==null?DateTime.MinValue:source.When,"成长候选",GrowthEngine.Label(p.Field)+" · 观察中","适用情境："+p.Condition+(string.IsNullOrEmpty(p.Quote)?"":" · 「"+p.Quote+"」"),
                        new Dictionary<string,object>{{"source",p.SourceId},{"proposalSource",p.SourceId}});
                }
                foreach(var b in s.Branches.Where(b=>b.Sources.Count>0))add(b.Sources.Last().When,"兴趣枝条",b.Name+" · "+b.Stage,b.Sources.Last().Text,new Dictionary<string,object>{{"source",b.Sources.Last().MessageId},{"branch",b.Name}});
                foreach(var b in s.OwnTastes.Where(b=>b.Support.Count>0))add(b.Support.Last().When,"自主审美",b.Label,b.Direction+" · "+b.Stage+"（支持 "+b.Support.Count+"）",new Dictionary<string,object>{{"source",b.Support.Last().OwnChoice.SourceId},{"evidenceId",b.Support.Last().OwnChoice.Id}});
                foreach(var r in card.ProfileHistory??new List<CompanionProfileRevision>())add(r.When,"她的设定","人格设定 · Rev "+r.Number,r.Actor,new Dictionary<string,object>{{"revisionId",r.Id},{"current",r.Id==card.ProfileRevisionId}});
                var reflection=ReflectionEngine.Current(history,DateTime.UtcNow).Where(r=>ReflectionEngine.Stage(r,DateTime.UtcNow)=="有效").OrderByDescending(r=>r.LatestEvidence).FirstOrDefault();
                var supports=reflection==null?new string[0]:reflection.Supports??new string[0];
                var supportIds=new HashSet<string>(supports);
                foreach(var row in history.Where(r=>r.OwnChoice!=null && supportIds.Contains(r.OwnChoice.Id)))supportIds.Add(row.OwnChoice.SourceId);
                var reflectionSource=history.LastOrDefault(m=>!m.ContextBlocked && !m.ConsoleEvent && supportIds.Contains(m.MessageId));
                var latestReading=SlowReading.Pages(history).LastOrDefault();
                var portrait=new {mood=s.Mood,thought=s.Thought,branches=s.Branches.Where(b=>b.Sources.Count>0).Select(b=>new {name=b.Name,stage=b.Stage,sources=b.Sources.Select(r=>r.MessageId).ToArray()}).ToArray(),
                    bookId=latestReading?.Reading.Book,bookTitle=latestReading==null?"":SlowReading.Book(latestReading.Reading.Book,history).Title,
                    rhythm=SlowReading.Muted(history,DateTime.UtcNow)?"今天暂歇":SlowReading.Daily(history,DateTime.UtcNow)?"每天共读":"随心共读",
                    reflection=reflection?.Statement??"",reflectionSource=reflectionSource?.MessageId};
                PostGlass(new {kind="growth",portrait,moments=moments.OrderByDescending(m=>(DateTime)m["time"]).ToArray(),learningEnabled=card.Deep.Learning.Enabled,profileRevisionId=card.ProfileRevisionId,facts=new[]{card.Self,s.Impression,s.Relationship}});
            } else if(destination=="desk" && deskDocked){
                PostGlass(new {kind="deskSection",section=CurrentDeskSection(),revision=card.ProfileVersion});
            }
        }
        static string PhotoUrl(string base64)
        {
            if(string.IsNullOrEmpty(base64))return null;
            var name=MediaStore.FileName(base64);
            if(name!=null)return "https://media.whalechat.test/"+name;
            try {return "data:image/jpeg;base64,"+Convert.ToBase64String(Convert.FromBase64String(base64));}
            catch(FormatException){return null;}
        }
        void PostGlass(object payload)
        {
            if(glass!=null && glassReady) glass.CoreWebView2.PostWebMessageAsJson(glassJson.Serialize(payload));
        }
    }
}
#else
namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        bool GlassWorkbench { get { return false; } }
        bool OpenGlassBooks(string tab = "photos",string id = null){return false;}
        bool OpenGlassDestination(string page){return false;}
    }
}
#endif
