#if DESKTOP_GLASS
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace WhaleChat
{
    public sealed partial class ChatWindow
    {
        // Read-only capture barrier, available only to explicitly isolated acceptance processes.
        bool NativeCapture(string action)
        {
            if(action!="nativeCapture")return false;
            string root=Environment.GetEnvironmentVariable("WHALECHAT_TEST_ROOT");
            if(string.IsNullOrEmpty(root) || !Path.GetFullPath(store.DataDirectory).StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return true;
            var timer=new DispatcherTimer {Interval=TimeSpan.FromMilliseconds(320)};
            timer.Tick+=delegate {
                timer.Stop();View.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate {
                    View.UpdateLayout();
                    var pages=new[]{"RolePage","ApiPanel","MemoryPanel","BehaviorPage","SkyPage"}.Select(n=>Get<FrameworkElement>(n)).Where(p=>p.IsVisible).Select(p=>new{name=p.Name,opacity=p.Opacity}).ToArray();
                    var film=View.TryFindResource("SheetFilm") as GradientBrush;
                    PostGlass(new {kind="nativeCapture",pages,alphas=film?.GradientStops.Select(s=>s.Color.A/255.0*film.Opacity).ToArray(),skyNight=sky!=null&&sky.Night,idle=true,delayMs=320});
                }));
            };
            timer.Start();return true;
        }
    }
}
#endif
