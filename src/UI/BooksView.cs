using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace WhaleChat
{
    internal sealed class BooksView
    {
        readonly Window view;
        readonly CompanionSession session;
        readonly DispatcherTimer clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        PersonalBooks books;
        long seen=-1;
        DateTime localDay;
        string albumId,diaryDay;
        bool binding;
        List<string> keys=new List<string>();
        T Get<T>(string name) where T:FrameworkElement{return (T)view.FindName(name);}
        bool IsDiary {get{return Get<TabItem>("DiaryTab").IsSelected;}}

        internal static void Open(Window owner,CompanionSession session,bool diary,string selectedDay=null)
        {
            if(session==null)return;
            var window=owner.OwnedWindows.Cast<Window>().FirstOrDefault(w=>w.Tag is BooksView);
            if(window!=null){var open=(BooksView)window.Tag;if(selectedDay!=null)open.diaryDay=selectedDay;open.Select(diary);window.Activate();return;}
            new BooksView(owner,session,diary,selectedDay);
        }
        BooksView(Window owner,CompanionSession session,bool diary,string selectedDay)
        {
            this.session=session;diaryDay=selectedDay;
            using(var stream=typeof(BooksView).Assembly.GetManifestResourceStream("WhaleChat.Books.xaml"))view=(Window)XamlReader.Load(stream);
            view.Owner=owner;
            NativeTheme.Attach(view,owner);
            view.Tag=this;
            view.Width=Math.Min(view.Width,Math.Min(owner.ActualWidth>0?owner.ActualWidth:owner.Width,SystemParameters.WorkArea.Width));
            view.Height=Math.Min(view.Height,Math.Min(owner.ActualHeight>0?owner.ActualHeight:owner.Height,SystemParameters.WorkArea.Height));
            Get<TabControl>("BooksTabs").SelectionChanged+=(s,e)=>{if(e.OriginalSource==s && !binding)Render();};
            Get<ComboBox>("PageIndex").SelectionChanged+=delegate{
                int i=Get<ComboBox>("PageIndex").SelectedIndex;if(binding || i<0 || i>=keys.Count)return;
                if(IsDiary)diaryDay=keys[i];else albumId=keys[i];Render();
            };
            Get<Button>("NewerPage").Click+=delegate{Move(-1);};Get<Button>("OlderPage").Click+=delegate{Move(1);};
            Get<Button>("FromAlbumToDiary").Click+=delegate{
                var page=books.Diary.FirstOrDefault(p=>p.AlbumId==albumId);
                if(page!=null){diaryDay=page.Day;Select(true);}
            };
            clock.Tick+=delegate{Refresh(false);};view.Closed+=delegate{clock.Stop();};
            Select(diary);view.Show();clock.Start();
        }
        void Select(bool diary)
        {
            binding=true;Get<TabControl>("BooksTabs").SelectedIndex=diary?1:0;binding=false;Refresh(true);
        }
        void Move(int delta)
        {
            var picker=Get<ComboBox>("PageIndex");var i=picker.SelectedIndex+delta;
            if(i>=0 && i<keys.Count)picker.SelectedIndex=i;
        }
        void Refresh(bool force)
        {
            try{
                long stamp=session.BooksChangedAt;DateTime today=DateTime.Today;
                if(!force && seen==stamp && today==localDay)return;
                books=session.OpenBooks();seen=stamp;localDay=today;Render();
            }catch(Exception e){
                if(!(e is IOException || e is UnauthorizedAccessException || e is System.Runtime.Serialization.SerializationException))throw;
                books=new PersonalBooks(new List<Message>(),DateTime.UtcNow);seen=-1;Render();
                Get<TextBlock>("AlbumTitle").Text=Get<TextBlock>("DiaryDate").Text="本子暂时打不开，正在重试。";
            }
        }
        void Render()
        {
            if(books==null)return;
            binding=true;
            try{
                var picker=Get<ComboBox>("PageIndex");bool diary=IsDiary;
                keys=diary?books.Diary.Select(p=>p.Day).Distinct().OrderByDescending(k=>k,StringComparer.Ordinal).ToList():books.Album.Select(p=>p.Key).ToList();
                int index=Math.Max(0,keys.IndexOf(diary?diaryDay:albumId));
                picker.ItemsSource=diary?keys:books.Album.Select(p=>p.Label).ToList();
                picker.SelectedIndex=keys.Count==0?-1:index;picker.IsEnabled=keys.Count>0;
                Get<Button>("NewerPage").IsEnabled=index>0;Get<Button>("OlderPage").IsEnabled=index+1<keys.Count;
                // Clear the other tab too: withdrawn material must disappear from the open window.
                Get<Image>("AlbumImage").Source=null;Get<StackPanel>("DiaryBody").Children.Clear();
                if(diary){diaryDay=keys.Count==0?null:keys[index];DrawDiary();}
                else{albumId=keys.Count==0?null:keys[index];DrawAlbum(keys.Count==0?null:books.Album[index]);}
            }finally{binding=false;}
        }
        void DrawAlbum(AlbumLeaf leaf)
        {
            var p=leaf==null?null:leaf.Row.Journal;
            Get<TextBlock>("AlbumTitle").Text=p==null?"还没有入册的照片":p.Title;
            Get<TextBlock>("AlbumDate").Text=p==null?"她从你分享的照片中选好一张、写好题注后，就会放在这里。":p.Saved.ToLocalTime().ToString("yyyy 年 M 月 d 日");
            Get<TextBlock>("AlbumCaption").Text=p==null?"":p.Caption;
            Get<TextBlock>("AlbumReason").Text=p==null?"":p.Reason;
            Get<Border>("AlbumFrame").Visibility=Get<Button>("FromAlbumToDiary").Visibility=p==null?Visibility.Collapsed:Visibility.Visible;
            if(!books.Diary.Any(entry=>entry.AlbumId==albumId))Get<Button>("FromAlbumToDiary").Visibility=Visibility.Collapsed;
            if(p!=null){
                using(var stream=new MemoryStream(MediaStore.Bytes(leaf.Source.PhotoPreviews[p.PhotoIndex],leaf.Source.ReadPath))){
                    var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;image.StreamSource=stream;image.EndInit();image.Freeze();
                    Get<Image>("AlbumImage").Source=image;
                }
            }
            Get<ScrollViewer>("AlbumScroll").ScrollToTop();
        }
        void DrawDiary()
        {
            var panel=Get<StackPanel>("DiaryBody");
            Get<TextBlock>("DiaryDate").Text=diaryDay??"日记本还是空的";
            if(diaryDay==null)panel.Children.Add(JournalView.Text("有了读书短笺或入册照片，她会留下日记。你也可以说“记进日记：……”让她记下一件事。",15));
            foreach(var p in books.Diary.Where(x=>x.Day==diaryDay)){
                var heading=JournalView.Text(p.Heading,13);heading.FontWeight=FontWeights.SemiBold;panel.Children.Add(heading);
                var body=JournalView.Passage(p.Body,17);body.LineHeight=28;panel.Children.Add(body);
                var actions=new WrapPanel();panel.Children.Add(actions);
                if(p.AlbumId!=null){
                    string id=p.AlbumId;var link=new Button{Content="看这张照片",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,0,0,12)};
                    link.Click+=delegate{albumId=id;Select(false);};actions.Children.Add(link);
                }
                var remove=new Button{Content="从日记移除",Margin=new Thickness(0,0,0,12)};
                string source=p.SourceId;bool confirm=false;
                remove.Click+=delegate{
                    if(!confirm){confirm=true;remove.Content="确认移除这段";return;}
                    try{session.OmitDiaryPassage(source);Refresh(true);}
                    catch(Exception e){panel.Children.Add(JournalView.Text("移除未保存："+e.GetBaseException().Message,14));}
                };
                actions.Children.Add(remove);
            }
            Get<ScrollViewer>("DiaryScroll").ScrollToTop();
        }
    }
}
