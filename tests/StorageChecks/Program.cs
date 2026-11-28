using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using WhaleChat;

static class Program
{
    static void Check(bool ok,string label)
    {
        if (!ok) throw new InvalidOperationException(label);
        Console.WriteLine("PASS "+label);
    }
    static double Measure(Action action)
    {
        var watch=Stopwatch.StartNew(); action(); return watch.Elapsed.TotalMilliseconds;
    }
    static string Photo(int seed)
    {
        var pixels=new byte[224*224*3];
        new Random(seed).NextBytes(pixels);
        var bitmap=BitmapSource.Create(224,224,96,96,PixelFormats.Rgb24,null,pixels,224*3);
        var encoder=new JpegBitmapEncoder { QualityLevel=75 };
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream=new MemoryStream(); encoder.Save(stream);
        return Convert.ToBase64String(stream.ToArray());
    }
    [STAThread]
    static void Main(string[] args)
    {
        if(args.Length==3 && args[0]=="--glass26" && args[1]=="--data-dir"){GlassStreamWindow.Run(args[2]);return;}
        string root=args[0], report=args[1];
        var store=new ChatStore(Path.Combine(root,"conversation.json"));
        var settings=ModelSettings.Load(store.ModelSettingsPath);
        Check(settings.ReadKey()=="synthetic-key-from-framework","Framework DPAPI → .NET 8");
        settings.Change(settings.BaseUrl,settings.Model,"synthetic-key-from-net8",true).Save(store.ModelSettingsPath);
        using var session=new CompanionSession(store);
        var originalBytes=File.ReadAllBytes(store.StorePath);
        session.Reload();
        var old=session.Snapshot().Single();
        Check(File.ReadAllBytes(store.StorePath).SequenceEqual(originalBytes) && old.When==new DateTime(2023,11,14,22,13,20,DateTimeKind.Utc),"旧存档只读加载与 /Date/ 时间戳");
        Check(session.ReadProfile().Identity=="旧版鲸鱼娘" && session.ReadProfile().Nature=="慢慢来","旧人格字段");
        session.SaveCard(session.ReadProfile());
        var photoKey=PhotoReference.Key(old,0);
        Check(PhotoJournal.ImageValid(old.PhotoPreviews[0]),"旧内联照片可解码");
        var migrate=session.Snapshot();
        session.Commit(migrate);
        var stored=session.Snapshot()[0];
        Check(PhotoReference.Key(stored,0)==photoKey && PhotoJournal.ImageValid(stored.PhotoPreviews[0],store.StorePath)
            && MediaStore.ToBase64(stored.PhotoPreviews[0],store.StorePath)==old.PhotoPreviews[0],"照片外置后保留身份、WPF 解码与识图字节");
        var wire=new MilestoneWire {Response="{\"choices\":[{\"message\":{\"content\":\"ok\"},\"finish_reason\":\"stop\"}]}"};
        using var http=new System.Net.Http.HttpClient(wire);
        var api=new ChatApi(http);
        settings.TurnImages=stored.PhotoPreviews;settings.MediaStorePath=store.StorePath;
        api.CompleteAsync(settings,"看看这张",new List<Message>(),default).GetAwaiter().GetResult();
        Check(wire.Bodies[0].Contains(old.PhotoPreviews[0]) && !wire.Bodies[0].Contains("media:"),"外置图片通过真实协议编码交给 HTTP 桩");
        var duplicate=new Message(true,"再次分享") { PhotoPreviews=old.PhotoPreviews, When=old.When.AddTicks(4567) };
        var repeated=session.Snapshot(); repeated.Add(duplicate); session.CommitExchange(repeated,duplicate.MessageId);
        var beforeNoOp=File.ReadAllBytes(store.StorePath);
        session.Commit(session.Snapshot());
        Check(File.ReadAllBytes(store.StorePath).SequenceEqual(beforeNoOp),"刚提交带亚毫秒时间的消息，未改动时仍不换代");
        session.CommitExchange(repeated,duplicate.MessageId);
        Check(repeated.Count==2 && Directory.GetFiles(Path.Combine(root,"media"),"*.jpg").Length==1,"重复发送与相同照片去重");
        var noOp=File.ReadAllBytes(store.StorePath);
        session.Commit(session.Snapshot());
        Check(File.ReadAllBytes(store.StorePath).SequenceEqual(noOp),"无改动保存字节稳定");
        var stale=session.Snapshot(); var current=session.Snapshot();
        current[0].PhotoDescriptions=new[]{"一盏灯"}; session.Commit(current);
        bool conflict=false;
        try {session.Commit(stale);} catch(ConversationConflictException){conflict=true;}
        Check(conflict && store.Load()[0].PhotoDescriptions[0]=="一盏灯","同修订号字段修改仍落盘，旧世代写入被拒绝");
        var nested=new Message(true,"测试") { PhotoCues=new[]{new[]{"灯"}}, PhotoChange=new PhotoChange{Keys=new[]{"旧键"}} };
        var copy=MessageGraph.Clone(nested);copy.PhotoCues[0][0]="海";copy.PhotoChange.Keys[0]="新键";
        Check(nested.PhotoCues[0][0]=="灯" && nested.PhotoChange.Keys[0]=="旧键" && !MessageGraph.Equal(copy,nested),"嵌套契约和交错数组完全隔离");
        var downloaded=new DownloadedText { Title="合成书目", Sections=new[]{"初次读到。"} };
        var firstBook=downloaded.Book();
        var detached=MessageGraph.Clone(downloaded);detached.Sections[0]="修订段落。";
        Check(downloaded.Sections[0]=="初次读到。" && !ReferenceEquals(firstBook,detached.Book()),"慢读已解析缓存从分离副本重建");
        foreach(var label in MilestoneWire.Run()) Console.WriteLine("PASS net8 "+label);

        var benchStore=new ChatStore(Path.Combine(root,"bench","conversation.json"));
        using var bench=new CompanionSession(benchStore);
        var rows=Enumerable.Range(0,500).Select(i=>new Message(i%2==0,"合成消息 "+i)).ToList();
        for(int i=0;i<20;i++) rows[i].PhotoPreviews=new[]{Photo(i)};
        bench.Commit(rows);
        var warm=bench.Snapshot();
        Check(Directory.GetFiles(Path.Combine(benchStore.DataDirectory,"media"),"*.jpg").Length==20,"500 条和 20 张不同照片");
        var dc=new DataContractJsonSerializer(typeof(List<Message>));
        Action legacy=()=>{using var stream=new MemoryStream();dc.WriteObject(stream,warm);stream.Position=0;dc.ReadObject(stream);};
        legacy();
        double oldMs=Measure(legacy);
        var snapshots=Enumerable.Range(0,30).Select(i=>Measure(()=>bench.Snapshot())).OrderBy(n=>n).ToArray();
        var times=new List<double>();
        for(int i=0;i<5;i++){
            var next=bench.Snapshot();var user=new Message(true,"下一轮 "+i);
            next.Add(user);next.Add(new Message(false,"收到"));
            times.Add(Measure(()=>bench.CommitExchange(next,user.MessageId)));
        }
        long size=new FileInfo(benchStore.StorePath).Length;
        Check(size<400000 && snapshots[15]<50 && times.Max()<1000,"聊天 JSON 体积及热路径耗时");
        var metrics=new {runtime=Environment.Version.ToString(),messages=500,photos=20,finalRows=bench.Snapshot().Count,
            jsonBytes=size,mediaBytes=Directory.GetFiles(Path.Combine(benchStore.DataDirectory,"media")).Sum(p=>new FileInfo(p).Length),
            snapshotMedianMs=snapshots[15],serializedSnapshotMs=oldMs,exchangeMs=times};
        File.WriteAllText(report,JsonSerializer.Serialize(metrics,new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine(File.ReadAllText(report));
    }
}
