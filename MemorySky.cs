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
        internal static readonly Color[] Colors = {Color.FromRgb(25,104,98), Color.FromRgb(46,91,144), Color.FromRgb(126,86,28), Color.FromRgb(101,73,126)};
        readonly DispatcherTimer pulse = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        readonly System.Diagnostics.Stopwatch elapsed = new System.Diagnostics.Stopwatch();
        readonly List<KeyValuePair<MemoryStar,Point>> hits = new List<KeyValuePair<MemoryStar,Point>>();
        double yaw, pitch, zoom = 1;
        Point press, previous;
        bool dragging;
        internal MemorySkyView()
        {
            Focusable = true;
            ToolTip = "拖动旋转 · 滚轮缩放 · 点击光点查看关系";
            pulse.Tick += delegate { if(elapsed.Elapsed.TotalSeconds >= 3) pulse.Stop(); InvalidateVisual(); };
            IsVisibleChanged += delegate { if(!IsVisible) pulse.Stop(); };
            MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs e) {
                Focus(); press = previous = e.GetPosition(this); dragging = false; CaptureMouse();
            };
            MouseMove += delegate(object sender, MouseEventArgs e) {
                if(!IsMouseCaptured) return;
                var p=e.GetPosition(this);
                if ((p-press).Length > 3) dragging = true;
                if (dragging) Rotate(p-previous);
                previous=p;
            };
            MouseLeftButtonUp += delegate(object sender, MouseButtonEventArgs e) {
                if(!IsMouseCaptured) return;
                ReleaseMouseCapture();
                if(dragging) return;
                var p=e.GetPosition(this);
                var hit=hits.OrderBy(h=>(h.Value-p).LengthSquared).FirstOrDefault();
                if(Pick!=null) Pick(hit.Key!=null && (hit.Value-p).Length<=13 ? hit.Key : null);
            };
            MouseWheel += delegate(object sender,MouseWheelEventArgs e) { zoom=Math.Max(.55,Math.Min(2.7, zoom*Math.Pow(1.15,e.Delta/120.0))); InvalidateVisual(); e.Handled=true; };
        }
        internal void Rotate(Vector motion)
        {
            yaw+=motion.X*0.009;
            pitch=Math.Max(-1.45,Math.Min(1.45,pitch+motion.Y*0.009));
            InvalidateVisual();
        }
        internal void ResetCamera() {yaw=pitch=0; zoom=1; InvalidateVisual();}
        internal void Replay() { pulse.Stop(); if(IsVisible && Stars.Any(n=>n.Recalled)) {elapsed.Restart();pulse.Start();} InvalidateVisual(); }
        static SolidColorBrush Paint(Color c,byte alpha) {var b=new SolidColorBrush(Color.FromArgb(alpha,c.R,c.G,c.B));b.Freeze();return b;}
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
        void Caption(DrawingContext dc,string text,Point p,Brush brush)
        {
            dc.DrawText(new FormattedText(text,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(NativeTheme.UiFont,FontStyles.Normal,FontWeights.Normal,FontStretches.Normal),12,brush,VisualTreeHelper.GetDpi(this).PixelsPerDip),p);
        }
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            hits.Clear();
            var ink=TryFindResource("Ink") as Brush ?? Brushes.MidnightBlue;
            var secondary=TryFindResource("SecondaryInk") as Brush ?? Brushes.SlateGray;
            // A transparent plot keeps the shared console glass visible and receives mouse input between stars.
            dc.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize));
            var locations = new Dictionary<MemoryStar,Point>();
            var depths = new Dictionary<MemoryStar,double>();
            foreach(var star in Stars) { double z; locations[star]=Project(star.Place,out z); depths[star]=z; }
            Point center=new Point(ActualWidth/2,ActualHeight/2);
            double t=(elapsed.Elapsed.TotalSeconds%1.4)/1.4;
            if(Selected==null) {
                foreach(var cluster in Stars.GroupBy(n=>n.Kind)) {
                    var points=cluster.Select(s=>locations[s]).ToList();
                    var p=new Point(Math.Max(4,Math.Min(ActualWidth-60,points.Average(v=>v.X)-18)),Math.Max(4,points.Min(v=>v.Y)-26));
                    Caption(dc,MemoryStar.Kinds[cluster.Key]+" · "+points.Count,p,ink);
                }
            }
            if(Selected!=null && locations.ContainsKey(Selected)) {
                var origin=locations[Selected];
                foreach(var star in Stars.Where(n=>n!=Selected)) {
                    int link=Selected.Link(star); if(link==0) continue;
                    var pen=new Pen(Paint(Colors[Selected.Kind],148),1);
                    if(link==1) pen.DashStyle=DashStyles.Dot;
                    dc.DrawLine(pen,origin,locations[star]);
                }
                if(!Selected.Row.ConsoleEvent) {
                    var source=origin+new Vector(origin.X<ActualWidth/2?24:-38,origin.Y<ActualHeight/2?29:-29);
                    dc.DrawLine(new Pen(secondary,1),origin,source);
                    dc.DrawEllipse(secondary,null,source,2.5,2.5);
                    Caption(dc,"原话",source+new Vector(4,-8),secondary);
                }
            }
            foreach(var star in Stars.OrderBy(s=>depths[s])) {
                var p=locations[star]; hits.Add(new KeyValuePair<MemoryStar,Point>(star,p));
                var color=Colors[star.Kind];
                double radius=3.6+depths[star];
                dc.DrawEllipse(Paint(color,28),null,p,radius+4,radius+4);
                bool related=Selected==null || star==Selected || Selected.Link(star)>0 || star.Recalled;
                dc.DrawEllipse(Paint(color,related?(byte)242:(byte)105),null,p,radius,radius);
                if(star.Recalled) {
                    dc.DrawEllipse(null,new Pen(Brushes.DarkGoldenrod,1.5),p,radius+5,radius+5);
                    if(pulse.IsEnabled) {
                        dc.DrawLine(new Pen(Paint(color,65),1),p,center);
                        dc.DrawEllipse(Brushes.DarkGoldenrod,null,p+(center-p)*t,2.5,2.5);
                    }
                }
                if(star==Selected) {
                    dc.DrawEllipse(null,new Pen(ink,1.5),p,radius+8,radius+8);
                    string title=star.Title??"";
                    if(title.Length>11) title=title.Substring(0,11)+"…";
                    Caption(dc,title,new Point(Math.Max(2,Math.Min(p.X+10,ActualWidth-90)), Math.Max(2,p.Y-21)),ink);
                }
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
                side.BorderThickness=narrow?new Thickness(0,1,0,0):new Thickness(1,0,0,0);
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
