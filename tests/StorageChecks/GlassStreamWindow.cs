using System;
using System.IO;
using System.IO.Pipes;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using WhaleChat;

// The production ChatApi reads a real SSE stream. The test controls when its final
// chunk arrives, so it can inspect the mounted WebView while the request is pending.
internal sealed class GlassStreamWindow : HttpMessageHandler
{
    readonly string directory;
    GlassStreamWindow(string directory) { this.directory=directory; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        string body=await request.Content.ReadAsStringAsync(token);
        if(!body.Contains("\"stream\":true"))
            return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent("{\"choices\":[{\"message\":{\"content\":\"{}\"}}]}")};
        string pipeName=Guid.NewGuid().ToString("N");
        var sender=new NamedPipeServerStream(pipeName,PipeDirection.Out,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous);
        var receiver=new NamedPipeClientStream(".",pipeName,PipeDirection.In,PipeOptions.Asynchronous);
        var accepted=sender.WaitForConnectionAsync(token);
        await receiver.ConnectAsync(token);
        await accepted;
        _=Deliver(sender,token);
        return new HttpResponseMessage(HttpStatusCode.OK){Content=new StreamContent(receiver)};
    }
    async Task Deliver(Stream output,CancellationToken token)
    {
        using(output)
        using(var writer=new StreamWriter(output,new UTF8Encoding(false)){AutoFlush=true})
        {
            try{
                await writer.WriteLineAsync("data: {\"choices\":[{\"delta\":{\"reasoning_content\":\"起点"+new string('潮',650)+"灯塔\"}}]}\n");
                for(int i=0;i<300 && !File.Exists(Path.Combine(directory,"finish"));i++)await Task.Delay(100,token);
                await writer.WriteLineAsync("data: {\"choices\":[{\"delta\":{\"content\":\"听见海风了。\"},\"finish_reason\":\"stop\"}]}\n\ndata: [DONE]\n");
            }catch(OperationCanceledException){}catch(IOException){}
        }
    }
    internal static void Run(string directory)
    {
        var store=new ChatStore(Path.Combine(directory,"conversation.json"));
        var settings=new ModelSettings().Change("https://glass-test.invalid/v1","local-stream-probe","isolated-fixture",true);
        settings.ThinkingEnabled=true;settings.Save(store.ModelSettingsPath);
        using var http=new HttpClient(new GlassStreamWindow(directory));
        var app=new Application();
        var chat=new ChatWindow(store,new LocalDemo(),new ChatApi(http));
        chat.PrepareGlassStartup();app.Run(chat.View);
    }
}
