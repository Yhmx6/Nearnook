using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace WhaleChat
{
    internal static class App
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int dwProcessId);
        const int ASFW_ANY = -1;

        [STAThread]
        public static int Main(string[] args)
        {
            if (args.Length == 1 && (args[0] == "--deepseek-regression" || args[0] == "--deepseek-regression-self-test"))
                return DeepSeekRegression.Command(args[0] == "--deepseek-regression-self-test");
            try
            {
                int folderFlag = Array.IndexOf(args,"--data-dir");
                if (folderFlag >= 0 && (folderFlag + 1 >= args.Length || args[folderFlag + 1].StartsWith("--")))
                    throw new ArgumentException("请在 --data-dir 后指定存档目录。");
                string folder = folderFlag >= 0
                    ? Path.GetFullPath(args[folderFlag + 1])
                    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WhaleChat");
                string file = Path.GetFullPath(Path.Combine(folder, "conversation.json"));
                string id;
                using (var sha = SHA256.Create())
                    id = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(file.ToUpperInvariant()))).Replace("-", "");
                using (var guard = new Mutex(false, "Local\\WhaleChat-" + id))
                {
                    bool owner;
                    try { owner = guard.WaitOne(1200, false); }
                    catch (AbandonedMutexException) { owner = true; }
                    if (!owner)
                    {
                        try {
                            using (var activate = EventWaitHandle.OpenExisting("Local\\WhaleChat-Activate-" + id)) {
                                AllowSetForegroundWindow(ASFW_ANY);
                                activate.Set();
                            }
                        } catch (WaitHandleCannotBeOpenedException) {
                            MessageBox.Show("聊天窗口已经打开，可从任务栏切换。", "念隅 · Nearnook", MessageBoxButton.OK, MessageBoxImage.Information);
                        }
                        return 0;
                    }
                    try {
                    using (var activate = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\WhaleChat-Activate-" + id)) {
                    var application = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
                    var chat = new ChatWindow(new ChatStore(file), new LocalDemo());
                    application.MainWindow = chat.View;
                    var registration = ThreadPool.RegisterWaitForSingleObject(activate, delegate {
                        try {
                            chat.View.Dispatcher.BeginInvoke(new Action(delegate {
                                if (chat.View.Dispatcher.HasShutdownStarted || !chat.View.IsLoaded) return;
                                if (chat.View.WindowState == WindowState.Minimized) chat.View.WindowState = WindowState.Normal;
                                chat.View.Show();
                                chat.View.Activate();
                                SetForegroundWindow(new WindowInteropHelper(chat.View).Handle);
                            }));
                        } catch (InvalidOperationException) { /* Dispatcher already shutting down. */ }
                    }, null, Timeout.Infinite, false);
                    try {
                    if (Array.IndexOf(args,"--api-settings") >= 0)
                        chat.View.Loaded += delegate { chat.OpenApiSettings(); };
#if DESKTOP_GLASS
                    if (!Array.Exists(args, a => a == "--api-settings" || a == "--classic"))
                    {
                        chat.PrepareGlassStartup(Array.IndexOf(args,"--companion-ui") >= 0);
                    }
#endif
                    return application.Run(chat.View);
                    } finally { registration.Unregister(null); }
                    }
                    } finally { guard.ReleaseMutex(); }
                }
            }
            catch (Exception error)
            {
                MessageBox.Show("无法打开聊天窗口。\n" + error.GetBaseException().Message,
                    "念隅 · Nearnook", MessageBoxButton.OK, MessageBoxImage.Warning);
                return 1;
            }
        }
    }
}
