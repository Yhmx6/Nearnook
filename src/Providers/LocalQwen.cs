using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace WhaleChat
{
    public interface ILocalVectors : IDisposable
    {
        bool Installed { get; }
        Task<float[][]> Encode(string[] input, CancellationToken token);
    }

    public sealed class LocalQwen : ILocalVectors
    {
        const string Model = "qwen-memory";
        readonly object lifecycle=new object();
        readonly string root;
        public LocalQwen() : this(Environment.GetEnvironmentVariable("WHALECHAT_QWEN_ROOT") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WhaleChat", "qwen-0.6b-q8-b11404")) {}
        internal LocalQwen(string root) { this.root=root; }
        readonly HttpClient http = new HttpClient(new HttpClientHandler { UseProxy=false, AllowAutoRedirect=false, UseCookies=false })
            { Timeout=TimeSpan.FromSeconds(40), MaxResponseContentBufferSize=2*1024*1024 };
        Process server;
        Uri endpoint;
        string key;
        bool ready, disposed;
        string Exe { get { return Path.Combine(root,"llama-server.exe"); } }
        string Weights { get { return Path.Combine(root,"Qwen3-Embedding-0.6B-Q8_0.gguf"); } }
        public bool Installed { get { return File.Exists(Exe) && File.Exists(Weights); } }

        async Task Start(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            Process child=EnsureProcess();
            if(ready) return;
            using(var timer=CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                timer.CancelAfter(TimeSpan.FromSeconds(40));
                while(!ready)
                {
                    timer.Token.ThrowIfCancellationRequested();
                    if(child.HasExited) throw new IOException("本地模型进程提前退出。");
                    using(var req=Make(HttpMethod.Get,"health"))
                    {
                        try { using(var response=await http.SendAsync(req,timer.Token).ConfigureAwait(false)) ready=response.IsSuccessStatusCode; }
                        catch(HttpRequestException) { }
                    }
                    if(!ready) await Task.Delay(200,timer.Token).ConfigureAwait(false);
                }
            }
        }
        Process EnsureProcess()
        {
            lock(lifecycle) return GetOrStartProcess();
        }
        Process GetOrStartProcess()
        {
            if(disposed) throw new ObjectDisposedException("LocalQwen");
            if(server!=null && server.HasExited) { server.Dispose(); server=null; ready=false; }
            if(server==null)
            {
                if(!Installed) throw new FileNotFoundException("本地 Qwen 尚未安装。");
                var socket=new TcpListener(IPAddress.Loopback,0);
                int port;
                try { socket.Start(); port=((IPEndPoint)socket.LocalEndpoint).Port; }
                finally { socket.Stop(); }
                endpoint=new Uri("http://127.0.0.1:"+port+"/");
                key=Guid.NewGuid().ToString("N");
                var start=new ProcessStartInfo(Exe, "-m \""+Weights+"\" --host 127.0.0.1 --port "+port+
                    " --alias "+Model+" --api-key "+key+" --embeddings --pooling last -c 4096 -b 2048 -ub 2048 -np 1 -t 4")
                    { WorkingDirectory=root, UseShellExecute=false, CreateNoWindow=true, WindowStyle=ProcessWindowStyle.Hidden };
                server=Process.Start(start);
            }
            return server;
        }
        HttpRequestMessage Make(HttpMethod method,string path)
        {
            var req=new HttpRequestMessage(method,new Uri(endpoint,path));
            req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",key);
            return req;
        }
        public sealed class Row { public int index {get;set;} public float[] embedding {get;set;} }
        public sealed class Result { public Row[] data {get;set;} }
        public async Task<float[][]> Encode(string[] input,CancellationToken token)
        {
            await Start(token).ConfigureAwait(false);
            using(var req=Make(HttpMethod.Post,"v1/embeddings"))
            {
                var json=new JavaScriptSerializer();
                req.Content=new StringContent(json.Serialize(new { model=Model, input=input, encoding_format="float" }),Encoding.UTF8,"application/json");
                using(var response=await http.SendAsync(req,token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    var result=json.Deserialize<Result>(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    if(result==null || result.data==null || result.data.Length!=input.Length || result.data.Any(r=>r==null))
                        throw new InvalidDataException("向量响应条数不符。");
                    var rows=result.data.OrderBy(r=>r.index).ToArray();
                    for(int i=0;i<rows.Length;i++) if(rows[i].index!=i) throw new InvalidDataException("向量响应顺序无效。");
                    return rows.Select(r=>r.embedding).ToArray();
                }
            }
        }
        public void Dispose()
        {
            lock(lifecycle) CloseProcess();
        }
        void CloseProcess()
        {
            if(disposed) return;
            disposed=true;
            if(server!=null)
            {
                try { if(!server.HasExited) server.Kill(); }
                catch(InvalidOperationException) { }
                catch(Win32Exception) { }
                server.Dispose();
            }
            http.Dispose();
        }
    }
}
