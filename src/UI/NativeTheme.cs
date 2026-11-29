using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace WhaleChat
{
    internal static class NativeTheme
    {
        internal static readonly SolidColorBrush PaleFilm = new SolidColorBrush(Color.FromArgb(150,220,233,246));
        static readonly SolidColorBrush Base = new SolidColorBrush(Color.FromRgb(226,235,244));
        sealed class Material
        {
            internal int Transparency=55, Frost=1;
            internal bool Night;
            internal void SetNight(bool night)
            {
                if(Night==night)return;
                Night=night;Changed?.Invoke();
            }
            internal double Radius=-1, Highlight=.5;
            internal void UpdateOptics(double radius,double highlight)
            {
                if(Radius==radius && Highlight==highlight)return;
                Radius=radius; Highlight=highlight;
                if(Changed!=null)Changed();
            }
            internal event Action Changed;
            internal void Update(int transparency,int frost)
            {
                if(Transparency==transparency && Frost==frost)return;
                Transparency=transparency; Frost=frost;
                if(Changed!=null)Changed();
            }
        }
        // WPF resolves the private families from the same offline assets as WebView2.
        static readonly Uri FontFolder = new Uri(Path.Combine(Path.GetDirectoryName(typeof(NativeTheme).Assembly.Location), "design", "glass", "fonts") + Path.DirectorySeparatorChar);
        internal static readonly FontFamily UiFont = new FontFamily(FontFolder, "./#Sarasa UI SC, Microsoft YaHei UI, Segoe UI");
        internal static void Reveal(FrameworkElement content)
        {
            if(content==null || !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast)return;
            var offset = content.RenderTransform as TranslateTransform;
            if(offset==null || offset.IsFrozen)content.RenderTransform=offset=new TranslateTransform();
            offset.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(8,0,TimeSpan.FromMilliseconds(230)){
                FillBehavior=FillBehavior.Stop,EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}
            });
            content.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(0,1,new Duration(TimeSpan.FromMilliseconds(190))){
                FillBehavior=FillBehavior.Stop, EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}
            },HandoffBehavior.SnapshotAndReplace);
        }

        // Smooth only physical wheel detents in pixel-based viewers. Touchpads, editable
        // fields, virtualized lists and modifier gestures keep their native input behaviour.
        sealed class WheelMotion
        {
            ScrollViewer viewer;
            double start, goal;
            long since;
            internal WheelMotion(Window window)
            {
                window.PreviewMouseWheel+=Wheel;
                window.PreviewMouseDown+=delegate{Stop();};
                window.PreviewKeyDown+=delegate{Stop();};
                window.PreviewTouchDown+=delegate{Stop();};
                window.Deactivated+=delegate{Stop();};
                window.Closed+=delegate{Stop();};
            }
            static DependencyObject Parent(DependencyObject child)
            {
                var content=child as ContentElement;
                if(content!=null){
                    var framework=content as FrameworkContentElement;
                    return ContentOperations.GetParent(content) ?? (framework==null?null:framework.Parent);
                }
                if(child is Visual || child is System.Windows.Media.Media3D.Visual3D)return VisualTreeHelper.GetParent(child);
                return null;
            }
            void Wheel(object sender,MouseWheelEventArgs e)
            {
                if(e.Handled || Math.Abs(e.Delta)%120!=0 || !SystemParameters.ClientAreaAnimation ||
                    SystemParameters.HighContrast || Keyboard.Modifiers!=ModifierKeys.None){Stop();return;}
                ScrollViewer target=null;
                for(var node=e.OriginalSource as DependencyObject;node!=null;node=Parent(node)){
                    if(node is TextBoxBase || node is PasswordBox || node is ComboBox || node is RangeBase){Stop();return;}
                    var scroller=node as ScrollViewer;
                    if(target!=null || scroller==null || scroller.ScrollableHeight<=0)continue;
                    bool atEdge=e.Delta>0?scroller.VerticalOffset<=.1:scroller.VerticalOffset>=scroller.ScrollableHeight-.1;
                    if(!atEdge){if(scroller.CanContentScroll){Stop();return;}target=scroller;}
                }
                int lines=SystemParameters.WheelScrollLines;
                if(target==null || lines==0 || e.Delta==0){Stop();return;}
                double unit=lines<0?target.ViewportHeight:Math.Min(target.ViewportHeight,16.0*lines);
                double baseline=viewer==target?goal:target.VerticalOffset;
                if(viewer!=target){Stop();viewer=target;CompositionTarget.Rendering+=Frame;}
                start=target.VerticalOffset;
                goal=Math.Min(target.ScrollableHeight,Math.Max(0,baseline-e.Delta/120.0*unit));
                since=Stopwatch.GetTimestamp();
                e.Handled=true;
            }
            void Frame(object sender,EventArgs e)
            {
                if(!viewer.IsVisible || !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast){Stop();return;}
                double t=Math.Min(1,(Stopwatch.GetTimestamp()-since)/(Stopwatch.Frequency*.125));
                viewer.ScrollToVerticalOffset(goal+(start-goal)*Math.Pow(1-t,3));
                if(t>=1)Stop();
            }
            void Stop()
            {
                if(viewer==null)return;
                CompositionTarget.Rendering-=Frame;
                viewer=null;
            }
        }
        static readonly FontFamily HandFont = new FontFamily(FontFolder, "./#Charm, ./#JasonHandwriting2, ./#Klee One, ./#LXGW WenKai Screen, Microsoft YaHei UI");
        static readonly FontFamily JournalFont = new FontFamily(FontFolder, "./#Lora, ./#LXGW WenKai Screen, ./#Sarasa UI SC, Microsoft YaHei UI, Segoe UI");
        static readonly object MaterialKey=new object();
        internal static void Attach(Window window,Window owner)
        {
            TestWindowPlacement.Attach(window,owner);
            new WheelMotion(window);
            window.AddHandler(Selector.SelectionChangedEvent,new SelectionChangedEventHandler(delegate(object sender,SelectionChangedEventArgs args){
                var tabs=args.OriginalSource as TabControl;
                if(tabs!=null && tabs.IsVisible && args.AddedItems.Count>0 && args.RemovedItems.Count>0 && tabs.Template!=null)
                    Reveal(tabs.Template.FindName("PART_SelectedContentHost",tabs) as FrameworkElement);
            }));
            ResourceDictionary theme;
            using(var layout=typeof(NativeTheme).Assembly.GetManifestResourceStream("WhaleChat.NativeGlass.xaml"))
                theme=(ResourceDictionary)XamlReader.Load(layout);
            window.Resources.MergedDictionaries.Add(theme);
            window.Resources["UiFont"]=UiFont;
            window.Resources["JournalFont"]=JournalFont;
            window.Resources["HandFont"]=HandFont;
            window.FontFamily=UiFont;
            window.FontSize=14;
            window.SetResourceReference(Window.ForegroundProperty,"Ink");
            window.Background=SystemParameters.HighContrast ? SystemColors.WindowBrush : Base;
            var material=(owner==null?null:owner.Resources[MaterialKey] as Material) ?? new Material();
            window.Resources[MaterialKey]=material;
            Action refresh=delegate {
                ApplyResources(window,material,theme);
                if(owner!=null && PresentationSource.FromVisual(window)!=null)Apply(window,true,false);
            };
            ApplyResources(window,material,theme);
            System.ComponentModel.PropertyChangedEventHandler contrastChanged=delegate(object sender,System.ComponentModel.PropertyChangedEventArgs e) {
                if(e.PropertyName=="HighContrast" || e.PropertyName=="ClientAreaAnimation")refresh();
            };
            window.SourceInitialized+=delegate {
                material.Changed+=refresh;
                SystemParameters.StaticPropertyChanged+=contrastChanged;
                refresh();
            };
            window.Closed+=delegate {
                material.Changed-=refresh;
                SystemParameters.StaticPropertyChanged-=contrastChanged;
            };
        }
        static readonly int[] DefaultCorners={4,6,7,8,9,11,13};
        static void ApplyResources(Window window,Material material,ResourceDictionary theme)
        {
            foreach(int corner in DefaultCorners)
                window.Resources["MaterialCorner"+corner]=new CornerRadius(material.Radius<0?corner:material.Radius);
            if(SystemParameters.HighContrast){
                foreach(string key in new[]{"Ink","HandInk","SecondaryInk","WarningInk"})
                    window.Resources[key]=SystemColors.WindowTextBrush;
                window.Resources["AccentInk"]=SystemColors.HotTrackBrush;
                window.Resources["PrimaryBrush"]=SystemColors.HighlightBrush;window.Resources["PrimaryInk"]=SystemColors.HighlightTextBrush;
                foreach(string key in new[]{"ConsoleFilm","SheetFilm","PaneFilm","ControlFilm","WorkspaceFilm","SelectedFilm","DisclosureRest","FieldFilm","PopupFilm","HoverFilm","PressFilm","HintFilm"})
                    window.Resources[key]=SystemColors.WindowBrush;
                window.Resources["FocusLine"]=SystemColors.HighlightBrush;
                window.Resources["CutLine"]=SystemColors.WindowTextBrush;
                window.Resources["GlassLine"]=SystemColors.WindowTextBrush;
                return;
            }
            foreach(string key in new[]{"FocusLine","PrimaryBrush","PrimaryInk","Ink","HandInk","SecondaryInk","WarningInk","AccentInk","WorkspaceFilm","SelectedFilm","DisclosureRest","FieldFilm","PopupFilm","HoverFilm","PressFilm","CutLine","HintFilm"})
                if(material.Night && theme.Contains("Night"+key))window.Resources[key]=theme["Night"+key];
                else window.Resources.Remove(key);
            // A single tint behind the whole editor keeps adjacent sections on the same glass.
            string prefix=material.Night?"Night":"";
            var consoleFilm=((Brush)theme[prefix+"ConsoleFilm"]).Clone();
            consoleFilm.Opacity=.85-.45*material.Transparency/100.0;
            window.Resources["ConsoleFilm"]=consoleFilm;
            var edge=((Brush)theme[prefix+"GlassLine"]).Clone();
            edge.Opacity=material.Highlight;window.Resources["GlassLine"]=edge;
            foreach(string key in new[]{"ControlFilm","PaneFilm","SheetFilm"}){
                var source=(Brush)theme[prefix+key];
                if(source==null)continue;
                var brush=source.Clone();
                brush.Opacity=1-(key=="SheetFilm"?.36:.58)*material.Transparency/100.0;
                // Preserve luminous multi-stop frost; readability belongs to ink and local hints.
                if(key=="SheetFilm" && brush is GradientBrush sheet){
                    brush.Opacity=1;
                    foreach(var stop in sheet.GradientStops){
                        var color=stop.Color;color.A=(byte)Math.Round(Math.Max(0,Math.Min(255,color.A+(55-material.Transparency)*.8)));stop.Color=color;
                    }
                }
                window.Resources[key]=brush;
            }
        }
        internal static void SetScene(Window window,string tone)
        {
            ((Material)window.Resources[MaterialKey]).SetNight(tone=="night" || tone=="dusk");
        }
        internal static void SetOptics(Window window,string value)
        {
            var parts=(value??"").Split(',');
            double radius,highlight;
            var style=System.Globalization.NumberStyles.Float;
            var culture=System.Globalization.CultureInfo.InvariantCulture;
            if(parts.Length==2 && double.TryParse(parts[0],style,culture,out radius) && radius>=-1 && radius<=64 &&
               double.TryParse(parts[1],style,culture,out highlight) && highlight>=0 && highlight<=1)
                ((Material)window.Resources[MaterialKey]).UpdateOptics(radius,highlight);
        }
        internal static void SetMaterial(Window window,int transparency,int frost)
        {
            ((Material)window.Resources[MaterialKey]).Update(transparency,frost);
        }
        [StructLayout(LayoutKind.Sequential)]
        struct BlurBehind { public uint Flags; public int Enable; public IntPtr Region; public int Transition; }
        [DllImport("dwmapi.dll")]
        static extern int DwmEnableBlurBehindWindow(IntPtr hwnd,ref BlurBehind blur);
        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
        [StructLayout(LayoutKind.Sequential)]
        struct AccentPolicy { public int State,Flags; public uint Tint; public int Animation; }
        [StructLayout(LayoutKind.Sequential)]
        struct CompositionAttribute { public int Attribute; public IntPtr Data; public int Size; }
        [DllImport("user32.dll")]
        static extern int SetWindowCompositionAttribute(IntPtr hwnd,ref CompositionAttribute data);
        static void SetWindowFrost(IntPtr hwnd,int level)
        {
            // DWMSBT_TRANSIENTWINDOW uses the live background on Windows 11 22H2+.
            int backdrop=level==3?3:1;
            bool systemAcrylic=DwmSetWindowAttribute(hwnd,38,ref backdrop,sizeof(int))==0 && level==3;
            // Older compositors expose blur through WCA_ACCENT_POLICY.
            var policy=new AccentPolicy { State=systemAcrylic || level==0?0:level==1?3:4, Tint=level==3?0x24f4e9dfu:level==2?0x12f4e9dfu:0u };
            int size=Marshal.SizeOf(typeof(AccentPolicy));
            IntPtr buffer=Marshal.AllocHGlobal(size);
            try {
                Marshal.StructureToPtr(policy,buffer,false);
                var attr=new CompositionAttribute {Attribute=19,Data=buffer,Size=size};
                SetWindowCompositionAttribute(hwnd,ref attr);
            } catch(EntryPointNotFoundException) {
                // The alpha channel still works without the optional blur.
            } finally { Marshal.FreeHGlobal(buffer); }
        }
        
        internal static void ApplyCorners(Window window)
        {
            var source=PresentationSource.FromVisual(window) as HwndSource;
            if(source==null)return;
            bool maximized=window.WindowState==WindowState.Maximized;
            int preference=maximized?1:2;
            DwmSetWindowAttribute(source.Handle,33,ref preference,sizeof(int));
            var chrome=System.Windows.Shell.WindowChrome.GetWindowChrome(window);
            if(chrome!=null)chrome.CornerRadius=new CornerRadius(maximized?0:18);
        }
        internal static bool Apply(Window window,bool enabled,bool webContent)
        {
            var source=PresentationSource.FromVisual(window) as HwndSource;
            if(source==null || source.CompositionTarget==null)return false;
            ApplyCorners(window);
            var material=(Material)window.Resources[MaterialKey];
            enabled=enabled && !SystemParameters.HighContrast;
            var blur=new BlurBehind {Flags=1,Enable=enabled?1:0};
            bool active=DwmEnableBlurBehindWindow(source.Handle,ref blur)==0 && enabled;
            // DWM acrylic can drop WPF's hardware alpha surface (UIA remains visible).
            // Rasterize this window's WPF content reliably; WebView keeps its own GPU compositor.
            source.CompositionTarget.RenderMode=active?RenderMode.SoftwareOnly:RenderMode.Default;
            SetWindowFrost(source.Handle,active?material.Frost:0);
            source.CompositionTarget.BackgroundColor=active?Colors.Transparent:Base.Color;
            if(!active)window.Background=SystemParameters.HighContrast ? SystemColors.WindowBrush : Base;
            else if(webContent)window.Background=Brushes.Transparent;
            else window.Background=new SolidColorBrush(Color.FromArgb((byte)Math.Round(255*(1-material.Transparency/100.0)),232,241,249));
            return active;
        }
    }
}
