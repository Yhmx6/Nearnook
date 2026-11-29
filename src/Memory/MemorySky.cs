using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using System.Windows.Threading;

namespace WhaleChat
{
    internal sealed class MemoryStar
    {
        internal Message Row;
        internal int Kind;
        internal Point3D Place;
        internal bool Recalled;
        internal static readonly string[] Kinds = {"近期", "长期", "永久", "偏好"};
        internal string Title { get { return Kind == 3 ? Row.PreferenceKey + " · " + Row.DisplayValue : Row.MemoryName; } }
        internal string Note { get { return Kind == 3 ? Row.DisplayValue : Row.MemoryNote; } }
        public override string ToString() { return Kinds[Kind] + " · " + Title; }
        internal int Link(MemoryStar other)
        {
            if (Row == other.Row && !Row.ConsoleEvent) return 2;
            if (!string.IsNullOrEmpty(Row.Branch) && Row.Branch == other.Row.Branch) return 2;
            if (Kind == 3 && other.Kind == 3 && Row.PreferenceKey == other.Row.PreferenceKey) return 1;
            var a = Kind == 3 ? Row.PreferenceValue : Row.MemoryName;
            var b = other.Kind == 3 ? other.Row.PreferenceValue : other.Row.MemoryName;
            if (!string.IsNullOrEmpty(a) && a.Length >= 2 && ((other.Note ?? "").Contains(a) || other.Title.Contains(a))) return 1;
            if (!string.IsNullOrEmpty(b) && b.Length >= 2 && ((Note ?? "").Contains(b) || Title.Contains(b))) return 1;
            return 0;
        }
    }

    // Stars occupy a stable three-dimensional volume. All picking and drawing use the same camera projection.
    internal sealed class MemorySkyView : FrameworkElement
    {
        internal List<MemoryStar> Stars = new List<MemoryStar>();
        internal MemoryStar Selected;
        internal Action<MemoryStar> Pick;
        internal Action OpenSelected;
        internal MemoryStar Hovered;
        internal static readonly Color[] Colors = {Color.FromRgb(22,124,128), Color.FromRgb(40,100,172), Color.FromRgb(168,106,30), Color.FromRgb(106,78,184)};
        internal static readonly Color[] NightColors = {Color.FromRgb(92,230,223), Color.FromRgb(110,184,255), Color.FromRgb(255,208,122), Color.FromRgb(182,156,255)};
        static readonly RadialGradientBrush[] Halos = Colors.Concat(NightColors).Select(Halo).ToArray();
        static readonly DependencyProperty ToneInkProperty=DependencyProperty.Register("ToneInk",typeof(Brush),typeof(MemorySkyView),new FrameworkPropertyMetadata(Brushes.MidnightBlue,FrameworkPropertyMetadataOptions.AffectsRender));
        internal bool Night { get {var ink=GetValue(ToneInkProperty) as SolidColorBrush;return ink!=null && (.2126*ink.Color.R+.7152*ink.Color.G+.0722*ink.Color.B)>160;} }
        readonly DispatcherTimer pulse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        readonly System.Diagnostics.Stopwatch elapsed = new System.Diagnostics.Stopwatch();
        readonly List<KeyValuePair<MemoryStar,Point>> hits = new List<KeyValuePair<MemoryStar,Point>>();
        double yaw, pitch, zoom = 1;
        Point press, previous;
        bool dragging;
        internal MemorySkyView()
        {
            Focusable = true;
            SetResourceReference(ToneInkProperty,"Ink");
            Cursor=Cursors.Arrow;
            ToolTip = "拖动旋转 · 滚轮缩放 · 方向键选择 · Home 归位 · Enter 查看详情";
            pulse.Tick += delegate { if(elapsed.Elapsed.TotalSeconds >= 3 || !SystemParameters.ClientAreaAnimation || SystemParameters.HighContrast) pulse.Stop(); InvalidateVisual(); };
            IsVisibleChanged += delegate { if(!IsVisible) pulse.Stop(); };
            MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
                Focus(); press = previous = e.GetPosition(this); dragging = false; CaptureMouse();
            };
            MouseMove += delegate(object sender, MouseEventArgs e) {
                var p=e.GetPosition(this);
                if(!IsMouseCaptured) { Hover(p);return; }
                if ((p-press).Length > 3) dragging = true;
                if (dragging) {Hovered=null;Cursor=Cursors.SizeAll;Rotate(p-previous);}
                previous=p;
            };
            MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                if(!IsMouseCaptured) return;
                bool moved=dragging;ReleaseMouseCapture();dragging=false;
                var p=e.GetPosition(this);
                Hover(p);if(moved)return;
                Choose(Hit(p));
            };
            MouseLeave+=delegate {if(!IsMouseCaptured){Hovered=null;Cursor=Cursors.Arrow;InvalidateVisual();}};
            LostMouseCapture+=delegate {dragging=false;Hovered=null;Cursor=Cursors.Arrow;InvalidateVisual();};
            KeyDown+=delegate(object sender,KeyEventArgs e){if(Navigate(e.Key))e.Handled=true;};
            MouseWheel += delegate(object sender,MouseWheelEventArgs e) { zoom=Math.Max(.55,Math.Min(2.7, zoom*Math.Pow(1.15,e.Delta/120.0))); InvalidateVisual(); e.Handled=true; };
        }
        internal MemoryStar Hit(Point p)
        {
            MemoryStar found=null;double distance=13*13;
            foreach(var hit in hits){double d=(hit.Value-p).LengthSquared;if(d<=distance){distance=d;found=hit.Key;}}
            return found;
        }
        internal void Hover(Point p){var next=Hit(p);Cursor=next==null?Cursors.Arrow:Cursors.Hand;if(Hovered!=next){Hovered=next;InvalidateVisual();}}
        void Choose(MemoryStar star){Selected=star;Pick?.Invoke(star);InvalidateVisual();}
        internal bool Navigate(Key key)
        {
            if(key==Key.Home || key==Key.D0 || key==Key.NumPad0){ResetCamera();return true;}
            if(key==Key.Enter){if(Selected!=null && Stars.Contains(Selected))OpenSelected?.Invoke();return true;}
            int direction=key==Key.Right||key==Key.Down?1:key==Key.Left||key==Key.Up?-1:0;
            if(direction==0)return false;
            if(Stars.Count>0){int i=Stars.IndexOf(Selected);Choose(Stars[(i<0?(direction>0?0:Stars.Count-1):(i+direction+Stars.Count)%Stars.Count)]);}
            return true;
        }
        internal void Rotate(Vector motion)
        {
            yaw+=motion.X*0.009;
            pitch=Math.Max(-1.45,Math.Min(1.45,pitch+motion.Y*0.009));
            InvalidateVisual();
        }
        internal void ResetCamera() {yaw=pitch=0; zoom=1; InvalidateVisual();}
        internal void Replay() { pulse.Stop(); if(IsVisible && SystemParameters.ClientAreaAnimation && !SystemParameters.HighContrast && Stars.Any(n=>n.Recalled)) {elapsed.Restart();pulse.Start();} InvalidateVisual(); }
        static SolidColorBrush Paint(Color c,byte alpha) {var b=new SolidColorBrush(Color.FromArgb(alpha,c.R,c.G,c.B));b.Freeze();return b;}
        static RadialGradientBrush Halo(Color color){var b=new RadialGradientBrush();foreach(var stop in new[]{new GradientStop(Color.FromArgb(95,color.R,color.G,color.B),0),new GradientStop(Color.FromArgb(28,color.R,color.G,color.B),.48),new GradientStop(Color.FromArgb(0,color.R,color.G,color.B),1)})b.GradientStops.Add(stop);b.Freeze();return b;}
        internal static Point3D Position(int kind,int seed)
        {
            var rand=new Random(seed);
            double a=rand.NextDouble()*2*Math.PI, h=rand.NextDouble()*2-1;
            double radius=.11+.39*Math.Pow(rand.NextDouble(),1.0/3), planar=radius*Math.Sqrt(1-h*h);
            return new Point3D((kind%2==0?-.48:.48)+Math.Cos(a)*planar,(kind<2?-.40:.40)+h*radius,Math.Sin(a)*planar+(kind%2==0?.13:-.13));
        }
        Point Project(Point3D p,out double depth)
        {
            double x=Math.Cos(yaw)*p.X+Math.Sin(yaw)*p.Z, z=-Math.Sin(yaw)*p.X+Math.Cos(yaw)*p.Z;
            double y=Math.Cos(pitch)*p.Y-Math.Sin(pitch)*z;
            depth=Math.Sin(pitch)*p.Y+Math.Cos(pitch)*z;
            double scale=.49*Math.Min(ActualWidth,ActualHeight)*zoom*2.8/(2.8-depth);
            return new Point(ActualWidth/2+x*scale,ActualHeight/2+y*scale);
        }
        void Caption(DrawingContext dc,string text,Point p,Brush brush,bool pill=false)
        {
            var label=new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(NativeTheme.UiFont,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),12,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip);
            if(pill){p.X=Math.Max(8,Math.Min(p.X,ActualWidth-label.Width-14));p.Y=Math.Max(6,Math.Min(p.Y,ActualHeight-label.Height-8));var fill=SystemParameters.HighContrast?SystemColors.WindowBrush:Paint(Night?Color.FromRgb(22,38,64):Color.FromRgb(244,250,255),235);dc.DrawRoundedRectangle(fill,null,new Rect(p.X-7,p.Y-4,label.Width+14,label.Height+8),10,10);}
            dc.DrawText(label,p);
        }
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            hits.Clear();
            var ink=TryFindResource("Ink") as Brush ?? Brushes.MidnightBlue;
            var secondary=TryFindResource("SecondaryInk") as Brush ?? Brushes.SlateGray;
            var palette=Night?NightColors:Colors;
            if(Hovered!=null && !Stars.Contains(Hovered)){Hovered=null;Cursor=Cursors.Arrow;}
            // A transparent plot keeps the shared console glass visible and receives mouse input between stars.
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
            var locations = new Dictionary<MemoryStar,Point>();
            var depths = new Dictionary<MemoryStar,double>();
            foreach(var star in Stars) { double z; locations[star]=Project(star.Place,out z); depths[star]=z; }
            Func<Point,bool> nearPill=p=>Stars.Where(s=>s==Selected || s==Hovered).Any(s=>Math.Abs(p.X-(locations[s].X+13))<90 && Math.Abs(p.Y-(locations[s].Y-27))<26);
            Point center=new Point(ActualWidth/2,ActualHeight/2);
            double t=(elapsed.Elapsed.TotalSeconds%1.4)/1.4;
            if(Selected==null) {
                foreach(var cluster in Stars.GroupBy(n=>n.Kind)) {
                    var points=cluster.Select(s=>locations[s]).ToList();
                    var p=new Point(Math.Max(4,Math.Min(ActualWidth-60,points.Average(v=>v.X)-18)),Math.Max(4,points.Min(v=>v.Y)-26));
                    if(!nearPill(p))Caption(dc,MemoryStar.Kinds[cluster.Key]+" · "+points.Count,p,ink);
                }
            }
            if(Selected!=null && locations.ContainsKey(Selected)) {
                var origin=locations[Selected];
                foreach(var star in Stars.Where(n=>n!=Selected)) {
                    int link=Selected.Link(star); if(link==0) continue;
                    var pen=new Pen(Paint(palette[Selected.Kind],148),1);
                    if(link==1) pen.DashStyle=DashStyles.Dot;
                    dc.DrawLine(pen,origin,locations[star]);
                }
                if(!Selected.Row.ConsoleEvent) {
                    var source=origin+new Vector(origin.X<ActualWidth/2?24:-38,origin.Y<ActualHeight/2?29:-29);
                    dc.DrawLine(new Pen(secondary,1),origin,source);
                    dc.DrawEllipse(secondary,null,source,2.5,2.5);
                    if(!nearPill(source+new Vector(4,-8)))Caption(dc,"原话",source+new Vector(4,-8),secondary);
                }
            }
            foreach(var star in Stars.OrderBy(s=>depths[s])) {
                var p=locations[star]; hits.Add(new KeyValuePair<MemoryStar,Point>(star,p));
                var color=palette[star.Kind];
                double perspective=2.8/(2.8-depths[star]),radius=3.6*perspective;
                dc.DrawEllipse(Halos[(Night?4:0)+star.Kind],null,p,10*perspective,10*perspective);
                bool related=Selected==null || star==Selected || Selected.Link(star)>0 || star.Recalled;
                dc.DrawEllipse(Paint(color,related?(byte)242:(byte)105),null,p,radius,radius);
                if(star.Recalled) {
                    dc.DrawEllipse(Halos[(Night?4:0)+2],new Pen(Paint(palette[2],235),1.5),p,radius+5,radius+5);
                    if(pulse.IsEnabled) {
                        dc.DrawLine(new Pen(Paint(color,65),1),p,center);
                        var head=p+(center-p)*t;
                        dc.DrawEllipse(Halos[(Night?4:0)+2],null,head,8,8);
                        dc.DrawEllipse(Paint(palette[2],255),null,head,2.5,2.5);
                    }
                }
                if(star==Selected || star.Recalled)dc.DrawEllipse(Brushes.White,null,p,1.4,1.4);
                if(star==Hovered)dc.DrawEllipse(null,new Pen(Paint(Night?Color.FromRgb(230,246,255):Color.FromRgb(102,148,171),230),1.2),p,radius+7,radius+7);
                if(star==Selected) {
                    dc.DrawEllipse(null,new Pen(ink,1.5),p,radius+8,radius+8);
                }
            }
            // Labels are drawn last so no constellation edge crosses their glyphs.
            foreach(var star in Stars.Where(s=>s==Selected || s==Hovered)){
                string title=star.Title??"";if(title.Length>16)title=title.Substring(0,16)+"…";
                var p=locations[star];Caption(dc,title,new Point(p.X+13,p.Y-27),ink,true);
            }
            if(Stars.Count==0) Caption(dc,"暂无匹配的记忆",new Point(Math.Max(4,center.X-42),Math.Max(4,center.Y-10)),secondary);
        }
    }

    public sealed partial class ChatWindow
    {
        MemorySkyView sky;
        List<MemoryStar> skyRecords = new List<MemoryStar>();
        HashSet<Message> sentArchive = new HashSet<Message>(), sentPrefs = new HashSet<Message>();
        IEnumerable<Message> SkyMemoryRows()
        {
            var today=DateTime.Today;
            return session.ReadArchive().Concat(history.Where(m=>m.Mine && m.MemoryTier=="recent" && m.When.ToLocalTime().Date>=today.AddDays(-6) && m.When.ToLocalTime().Date<=today));
        }
        void CaptureSkyRecall(List<Message> archive,List<Message> prefs)
        {
            sentArchive=new HashSet<Message>(archive ?? new List<Message>());
            sentPrefs=new HashSet<Message>(prefs ?? new List<Message>());
            if(sky!=null && sky.IsVisible) LoadSky();
        }
        void InitMemorySky()
        {
            sky=new MemorySkyView(); Get<Grid>("SkyHost").Children.Add(sky);
            Get<Button>("SkyToggle").Click+=delegate {SwitchDesk("SkyPage");LoadSky();sky.Replay();};
            Get<TextBox>("SkySearch").TextChanged+=delegate {FilterSky();};
            Get<ComboBox>("SkyFilter").SelectionChanged+=delegate {FilterSky();};
            Get<Button>("SkyReset").Click+=delegate {Get<TextBox>("SkySearch").Clear();Get<ComboBox>("SkyFilter").SelectedIndex=0;SelectStar(null);sky.ResetCamera();};
            Get<Button>("SkyReplay").Click+=delegate {sky.Replay();};
            Get<ComboBox>("SkyPicker").SelectionChanged+=delegate {SelectStar(Get<ComboBox>("SkyPicker").SelectedItem as MemoryStar);};
            sky.Pick=SelectStar;
            sky.OpenSelected=delegate {var button=Get<Button>("SkyManage");if(button.IsEnabled && button.IsVisible)button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
            Get<Button>("SkyManage").Click+=delegate {
                var item=sky.Selected; if(item==null) return;
                ShowMemory(true);
                var picker=Get<ComboBox>("RecordPicker");
                var record=picker.Items.Cast<Record>().FirstOrDefault(r=>r.Row==item.Row && r.Preference==(item.Kind==3));
                if(record!=null) {picker.SelectedItem=record; if(!record.Row.ConsoleEvent) LocateRecord();}
            };
            var layout=Get<Grid>("SkyLayout");
            layout.SizeChanged+=delegate {
                bool narrow=layout.ActualWidth<540;
                var side=Get<ScrollViewer>("SkySide");
                Grid.SetColumn(side,narrow?0:1);Grid.SetRow(side,narrow?1:0);
                side.BorderThickness=new Thickness(0);
                var surface=side.Parent as Border;if(surface!=null){Grid.SetColumn(surface,narrow?0:1);Grid.SetRow(surface,narrow?1:0);}
                side.Width=narrow?double.NaN:205;side.MaxHeight=narrow?Math.Min(170,layout.ActualHeight*.47):double.PositiveInfinity;
            };
        }
        void LoadSky()
        {
            var prefs=new HashSet<Message>(PreferenceMemory.Entries(history));
            var facts=new HashSet<Message>(SkyMemoryRows());
            skyRecords.Clear();
            for(int i=0;i<history.Count;i++) {
                var row=history[i];
                if(facts.Contains(row)) AddStar(row,row.MemoryTier=="recent"?0:row.MemoryTier=="long"?1:2,i,sentArchive.Contains(row));
                if(prefs.Contains(row)) AddStar(row,3,i,sentPrefs.Contains(row));
            }
            FilterSky();
        }
        void AddStar(Message row,int kind,int index,bool recalled)
        {
            int seed=unchecked(index*1877+kind*317+(int)row.When.ToUniversalTime().TimeOfDay.TotalSeconds);
            skyRecords.Add(new MemoryStar{Row=row,Kind=kind,Place=MemorySkyView.Position(kind,seed),Recalled=recalled});
        }
        void FilterSky()
        {
            string query=Get<TextBox>("SkySearch").Text.Trim();
            int kind=Get<ComboBox>("SkyFilter").SelectedIndex-1;
            var stars=skyRecords.Where(s=>(kind<0||s.Kind==kind) && (query.Length==0||((s.Title??"")+" "+s.Note).IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0)).Reverse().ToList();
            var selected=sky.Selected;
            sky.Stars=stars;
            Get<ComboBox>("SkyPicker").ItemsSource=stars;
            SelectStar(stars.Contains(selected)?selected:null);
            Get<TextBlock>("SkyCount").Text=stars.Count+" / "+skyRecords.Count+" 条记忆";
            Get<Button>("SkyReplay").IsEnabled=stars.Any(s=>s.Recalled);
        }
        void SelectStar(MemoryStar star)
        {
            sky.Selected=star;
            Get<ComboBox>("SkyPicker").SelectedItem=star;
            Get<TextBlock>("SkyTitle").Text=star==null?"记忆星图":star.Title;
            Get<TextBlock>("SkyMeta").Text=star==null?"青 · 近期　蓝 · 长期\n金 · 永久　紫 · 偏好":MemoryStar.Kinds[star.Kind]+" · "+star.Row.When.ToLocalTime().ToString("yyyy-MM-dd");
            Get<TextBlock>("SkyDescription").Text=star==null?"拖动旋转，滚轮缩放。点选光点或从列表选择一条记忆。":star.Note;
            Get<TextBlock>("SkyEvidence").Text=star==null?"实线连接原话或同一人格枝条。虚线表示话题相近。金色光圈标出本次运行中上次在线回复附带的记忆。":
                (star.Row.ConsoleEvent?"来源 · 控制台手动添加":"原话 · "+PreferenceMemory.Source(star.Row))+(star.Recalled?"\n上次在线回复附带了这条记忆。":"");
            Get<Button>("SkyManage").Visibility=star==null?Visibility.Collapsed:Visibility.Visible;
            Get<Button>("SkyManage").IsEnabled=request==null && awaitingSave==null;
            sky.InvalidateVisual();
        }
    }
}
