using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows;

namespace WhaleChat
{
    internal static class App
    {
#if DESKTOP_GLASS
        static System.Reflection.Assembly ResolveGlassSdk(object sender, ResolveEventArgs args)
        {
            string name = new System.Reflection.AssemblyName(args.Name).Name;
            if (name != "Microsoft.Web.WebView2.Wpf" && name != "Microsoft.Web.WebView2.Core") return null;
            string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "vendor", "WebView2", "lib", "net462", name + ".dll");
            return File.Exists(file) ? System.Reflection.Assembly.LoadFrom(file) : null;
        }
#endif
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
                bool owner;
                using (var guard = new Mutex(true, @"Local\WhaleChat-" + id, out owner))
                {
                    if (!owner)
                    {
                        MessageBox.Show("聊天窗口已经打开，可从任务栏切换。", "鲸鱼娘", MessageBoxButton.OK, MessageBoxImage.Information);
                        return 0;
                    }
                    var application = new Application();
                    var chat = new ChatWindow(new ChatStore(file), new LocalDemo());
                    if (Array.IndexOf(args,"--api-settings") >= 0)
                        chat.View.Loaded += delegate { chat.OpenApiSettings(); };
#if DESKTOP_GLASS
                    if (!Array.Exists(args, a => a == "--api-settings" || a == "--classic"))
                    {
                        AppDomain.CurrentDomain.AssemblyResolve += ResolveGlassSdk;
                        chat.PrepareGlassStartup();
                    }
#endif
                    return application.Run(chat.View);
                }
            }
            catch (Exception error)
            {
                MessageBox.Show("无法打开聊天窗口。\n" + error.GetBaseException().Message,
                    "鲸鱼娘", MessageBoxButton.OK, MessageBoxImage.Warning);
                return 1;
            }
        }
    }
}
