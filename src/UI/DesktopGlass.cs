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
using System.Web.Script.Serialization;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        const string GlassPage = "https://ui.whalechat.test/index.html";
        WebView2 glass;
        bool glassReady, glassQueued, glassHistoryDirty;
        int glassLimit = PageSize;
        readonly JavaScriptSerializer glassJson = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

        static readonly SolidColorBrush GlassBackground = new SolidColorBrush(System.Windows.Media.Color.FromRgb(222,231,240));
        readonly DispatcherTimer glassStartupTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(12) };
        bool glassStarting;

        // Called before Application.Run shows the window, including its first non-client frame.
        internal void PrepareGlassStartup()
        {
            View.Loaded += BeginGlassLoad;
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
            Get<TextBlock>("WorkbenchTitle").Visibility=Get<DockPanel>("RolePage").Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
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
                string assets = Path.Combine(root, "design", "companion-ui");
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
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.SetVirtualHostNameToFolderMapping("ui.whalechat.test",assets,CoreWebView2HostResourceAccessKind.Deny);
                string mediaDirectory=Path.Combine(store.DataDirectory,"media");
                Directory.CreateDirectory(mediaDirectory);
                core.SetVirtualHostNameToFolderMapping("media.whalechat.test",mediaDirectory,CoreWebView2HostResourceAccessKind.DenyCors);
                core.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs e) { e.Cancel = e.Uri != GlassPage; };
                core.NewWindowRequested += delegate(object sender, CoreWebView2NewWindowRequestedEventArgs e) { e.Handled = true; };
                core.PermissionRequested += delegate(object sender, CoreWebView2PermissionRequestedEventArgs e) { e.State=CoreWebView2PermissionState.Deny; };
                core.WebMessageReceived += OnGlassMessage;
                core.ProcessFailed += delegate { if (!closed) DisableGlass(); };
                core.NavigationCompleted += delegate(object sender, CoreWebView2NavigationCompletedEventArgs e) { if (!e.IsSuccess && !closed) DisableGlass(); };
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
            CaptionHeight=0, ResizeBorderThickness=new Thickness(5), CornerRadius=new CornerRadius(14),
            GlassFrameThickness=new Thickness(0), UseAeroCaptionButtons=false
        };
        WindowChrome workbenchChrome;
        void ToggleMaximize()
        {
            View.WindowState=View.WindowState==WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
        bool desktopBackdrop;

        void SyncWindowFrame()
        {
            SyncGlassViewport();
            bool maximized=View.WindowState==WindowState.Maximized;

            var button=Get<Button>("WorkbenchMaximize");
            button.Content=maximized?"\uE923":"\uE922";
            string label=maximized?"还原窗口":"最大化";
            System.Windows.Automation.AutomationProperties.SetName(button,label);
            button.ToolTip=label;
            PostGlass(new {kind="windowState",maximized=maximized,desktopBackdrop=desktopBackdrop});
        }
        void SyncGlassViewport(){if(glass!=null)glass.Margin=new Thickness(0);}
        bool OpenGlassDestination(string page)
        {
            if(!glassReady || Get<ContentControl>("GlassHost").IsVisible)return false;
            SwitchDesk(null);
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
        bool OpenGlassDestination(string page){return false;}
    }
}
#endif
