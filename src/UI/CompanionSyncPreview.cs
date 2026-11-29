#if DESKTOP_GLASS
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Web.WebView2.Wpf;

namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        Border syncPreview;
        WebView2 syncPreviewBrowser;
        WindowChrome previewChrome;
        Visibility previewGlassVisibility, previewShellVisibility, previewCaptionVisibility;
        async void OpenSyncPreview()
        {
            if(!GlassWorkbench || companionSync==null || syncPreview!=null)return;
            int epoch=companionSyncEpoch;
            var pairing=new UriBuilder(companionSync.PairingLink){Host="127.0.0.1"}.Uri;
            var host=Get<ContentControl>("GlassHost");var shell=Get<DockPanel>("DesktopShell");var caption=Get<DockPanel>("WorkbenchCaption");
            previewGlassVisibility=host.Visibility;previewShellVisibility=shell.Visibility;previewCaptionVisibility=caption.Visibility;
            host.Visibility=shell.Visibility=caption.Visibility=Visibility.Collapsed;
            previewChrome=WindowChrome.GetWindowChrome(View);WindowChrome.SetWindowChrome(View,glassChrome);
            // A single HWND fills the overlay, avoiding WPF/WebView airspace seams at a mixed title strip.
            var browser=new WebView2();syncPreviewBrowser=browser;
            var surface=new Border{Child=browser,Background=System.Windows.Media.Brushes.White};
            syncPreview=surface;Grid.SetRowSpan(surface,2);((Grid)View.Content).Children.Add(surface);
            try {
                await browser.EnsureCoreWebView2Async(glass.CoreWebView2.Environment);
                if(syncPreview!=surface || epoch!=companionSyncEpoch || companionSync==null)return;
                browser.CoreWebView2.Settings.AreDevToolsEnabled=false;
                browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled=false;
                browser.CoreWebView2.NewWindowRequested+=delegate(object sender,Microsoft.Web.WebView2.Core.CoreWebView2NewWindowRequestedEventArgs args){args.Handled=true;};
                browser.CoreWebView2.PermissionRequested+=delegate(object sender,Microsoft.Web.WebView2.Core.CoreWebView2PermissionRequestedEventArgs args){args.State=Microsoft.Web.WebView2.Core.CoreWebView2PermissionState.Deny;};
                browser.CoreWebView2.DownloadStarting+=delegate(object sender,Microsoft.Web.WebView2.Core.CoreWebView2DownloadStartingEventArgs args){args.Cancel=true;};
                browser.CoreWebView2.NavigationStarting+=delegate(object sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationStartingEventArgs args){
                    Uri destination;
                    args.Cancel=!Uri.TryCreate(args.Uri,UriKind.Absolute,out destination) || destination.Scheme!="http" || destination.Host!="127.0.0.1" || destination.Port!=pairing.Port || destination.AbsolutePath!="/companion";
                };
                browser.CoreWebView2.WebMessageReceived+=delegate(object sender,Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs args){
                    Uri source;
                    if(!Uri.TryCreate(args.Source,UriKind.Absolute,out source) || source.Host!="127.0.0.1" || source.Port!=pairing.Port || source.AbsolutePath!="/companion")return;
                    try{if(args.TryGetWebMessageAsString()=="closePreview")CloseSyncPreview();}catch(ArgumentException){/* Non-string messages do not represent host commands. */}
                };
                browser.CoreWebView2.NavigationCompleted+=async delegate(object sender,Microsoft.Web.WebView2.Core.CoreWebView2NavigationCompletedEventArgs args){
                    if(!args.IsSuccess || syncPreview!=surface)return;
                    try { await browser.CoreWebView2.ExecuteScriptAsync("document.documentElement.dataset.sceneTone='"+glassSceneTone+"';(()=>{const back=document.createElement('button');back.textContent='‹ 返回工作台';back.style.cssText='position:fixed;top:12px;left:16px;z-index:10000;border:0;border-radius:999px;height:34px;padding:0 14px;background:var(--wc-control-base);color:var(--wc-ink-1);font:500 14px var(--wc-font-ui);cursor:pointer';back.onclick=()=>chrome.webview.postMessage('closePreview');document.body.prepend(back);document.body.style.paddingTop='60px';})()"); } catch(Exception error){System.Diagnostics.Trace.WriteLine(error);}
                };
                browser.CoreWebView2.Navigate(pairing.AbsoluteUri);
            } catch(Exception error){System.Diagnostics.Trace.WriteLine(error);if(syncPreview==surface)CloseSyncPreview();}
        }
        void CloseSyncPreview()
        {
            if(syncPreview==null)return;
            ((Grid)View.Content).Children.Remove(syncPreview);syncPreview=null;
            syncPreviewBrowser?.Dispose();syncPreviewBrowser=null;
            WindowChrome.SetWindowChrome(View,previewChrome);previewChrome=null;
            Get<ContentControl>("GlassHost").Visibility=previewGlassVisibility;
            Get<DockPanel>("DesktopShell").Visibility=previewShellVisibility;
            Get<DockPanel>("WorkbenchCaption").Visibility=previewCaptionVisibility;
        }
    }
}
#else
namespace WhaleChat { public sealed partial class ChatWindow { void OpenSyncPreview(){} void CloseSyncPreview(){} } }
#endif
