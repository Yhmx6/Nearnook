using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace WhaleChat
{
    // Small, bounded HTTP/1.1 transport. No URL ACL, firewall edits, cookies or CORS.
    public sealed class CompanionSyncServer : IDisposable
    {
        readonly TcpListener listener;
        readonly CompanionSession session;
        readonly Func<SyncTurn,Task<SyncResult>> submit;
        readonly HashSet<TcpClient> clients=new HashSet<TcpClient>();
        readonly string page;
        readonly HashSet<string> hosts;
        volatile bool stopped;
        public string Token {get;private set;}
        public int Port {get;private set;}
        public bool Lan {get;private set;}
        public string PairingLink {get;private set;}
        public CompanionSyncServer(CompanionSession session,Func<SyncTurn,Task<SyncResult>> submit,string page,bool lan=false)
        {
            this.session=session;this.submit=submit;this.page=page;Lan=lan;
            var bytes=new byte[32];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
            Token=Convert.ToBase64String(bytes).TrimEnd('=').Replace('+','-').Replace('/','_');
            listener=new TcpListener(lan?IPAddress.Any:IPAddress.Loopback,0);listener.Start(8);Port=((IPEndPoint)listener.LocalEndpoint).Port;
            hosts=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"127.0.0.1:"+Port,"localhost:"+Port};
            var addresses=System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Where(n=>n.OperationalStatus==System.Net.NetworkInformation.OperationalStatus.Up)
                .SelectMany(n=>n.GetIPProperties().UnicastAddresses).Select(a=>a.Address).Where(a=>a.AddressFamily==AddressFamily.InterNetwork && !IPAddress.IsLoopback(a)).ToArray();
            if(lan)foreach(var address in addresses)hosts.Add(address+":"+Port);
            PairingLink="http://"+(lan && addresses.Length>0?addresses[0].ToString():"127.0.0.1")+":"+Port+"/companion#token="+Token;
            Task.Run((Func<Task>)Accept);
        }
        async Task Accept()
        {
            while(!stopped){
                TcpClient client;
                try{client=await listener.AcceptTcpClientAsync().ConfigureAwait(false);}catch(ObjectDisposedException){break;}catch(SocketException){break;}
                lock(clients){if(stopped || clients.Count>=8){client.Close();continue;}clients.Add(client);}
                _=Task.Run(()=>Serve(client));
            }
        }
        static string Line(Stream stream,int limit)
        {
            var bytes=new List<byte>();int value;
            while((value=stream.ReadByte())>=0){if(value==10){if(bytes.Count==0 || bytes[bytes.Count-1]!=13)throw new InvalidDataException();return Encoding.ASCII.GetString(bytes.ToArray(),0,bytes.Count-1);}bytes.Add((byte)value);if(bytes.Count>limit)throw new InvalidDataException();}
            throw new EndOfStreamException();
        }
        static bool EqualToken(string a,string b){int diff=a.Length^b.Length;for(int i=0;i<b.Length;i++)diff|=b[i]^(i<a.Length?a[i]:0);return diff==0;}
        async Task Serve(TcpClient client)
        {
            using(client)try{
                client.ReceiveTimeout=5000;client.SendTimeout=5000;
                // A fixed deadline also bounds slow headers that send one byte at a time.
                using(var deadline=new Timer(_=>{try{client.Close();}catch{}},null,7000,Timeout.Infinite)){
                    var stream=client.GetStream();var first=Line(stream,2048).Split(' ');
                    if(first.Length!=3 || first[2]!="HTTP/1.1" || !first[1].StartsWith("/") || first[1].StartsWith("//")){Write(stream,400,"{}");return;}
                    var headers=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);int size=0;
                    while(true){string line=Line(stream,4096);size+=line.Length;if(size>8192)throw new InvalidDataException();if(line.Length==0)break;int split=line.IndexOf(':');if(split<=0 || headers.ContainsKey(line.Substring(0,split)))throw new InvalidDataException();headers.Add(line.Substring(0,split),line.Substring(split+1).Trim());}
                    string host,origin;
                    if(!headers.TryGetValue("Host",out host) || !hosts.Contains(host) || headers.TryGetValue("Origin",out origin) && origin!="http://"+host){Write(stream,403,"{}");return;}
                    string path=first[1].Split('?')[0];
                    if(first[0]=="GET" && path=="/companion"){Write(stream,200,page,"text/html; charset=utf-8");return;}
                    // Only these shipped, public presentation assets are exposed. No arbitrary paths.
                    if(first[0]=="GET" && new[]{"/theme.css","/fonts/SarasaUiSC-Regular.ttf","/fonts/SarasaUiSC-SemiBold.ttf","/fonts/Charm-Regular.ttf","/fonts/KleeOne-Regular.ttf","/fonts/JasonHandwriting2.ttf","/fonts/LXGWWenKaiScreen.ttf","/fonts/Lora-Regular.ttf"}.Contains(path)){
                        string asset=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"design","glass",path.Substring(1).Replace('/',Path.DirectorySeparatorChar));
                        if(File.Exists(asset))WriteBytes(stream,200,File.ReadAllBytes(asset),path.EndsWith(".css")?"text/css; charset=utf-8":"font/ttf");
                        else Write(stream,404,"{}");
                        return;
                    }
                    string auth;
                    if(!headers.TryGetValue("Authorization",out auth) || !EqualToken(auth,"Bearer "+Token)){Write(stream,401,"{}");return;}
                    var json=new JavaScriptSerializer{MaxJsonLength=32768};
                    if(first[0]=="GET" && path=="/api/companion/state"){
                        string since=null;int q=first[1].IndexOf('?');if(q>=0)foreach(var item in first[1].Substring(q+1).Split('&'))if(item.StartsWith("sinceVersion="))since=Uri.UnescapeDataString(item.Substring(13));
                        Write(stream,200,session.SyncState(since));return;
                    }
                    if(first[0]!="POST" || path!="/api/companion/turn" && path!="/api/companion/device-ack"){Write(stream,404,"{}");return;}
                    string length,contentType;int count;
                    if(headers.ContainsKey("Transfer-Encoding") || !headers.TryGetValue("Content-Length",out length) || !int.TryParse(length,out count) || count<1 || count>32768 || !headers.TryGetValue("Content-Type",out contentType) || contentType.Split(';')[0].Trim()!="application/json"){Write(stream,400,"{}");return;}
                    var body=new byte[count];int offset=0;while(offset<count){int n=stream.Read(body,offset,count-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
                    string text=new UTF8Encoding(false,true).GetString(body);
                    // Model generation can outlive the socket. Its durable receipt remains retryable.
                    deadline.Change(Timeout.Infinite,Timeout.Infinite);
                    SyncResult result;
                    if(path=="/api/companion/turn")result=await submit(json.Deserialize<SyncTurn>(text)).ConfigureAwait(false);
                    else{var data=json.Deserialize<Dictionary<string,string>>(text);Func<string,string> get=k=>data.ContainsKey(k)?data[k]:null;result=session.AcknowledgeSyncDevice(get("actionId"),get("receiptId"),get("outcome"),get("detail"));}
                    if(!stopped)Write(stream,result.status,json.Serialize(result));
                }
            }catch(ArgumentException){try{Write(client.GetStream(),400,"{}");}catch{}}
            catch(Exception){try{Write(client.GetStream(),500,"{\"state\":\"failed\",\"message\":\"请求未完成，请查询原请求编号。\"}");}catch{} /* A disconnected peer never repeats a committed turn. */}
            finally{lock(clients)clients.Remove(client);}
        }
        static void Write(Stream stream,int status,string text,string type="application/json; charset=utf-8")
        {
            WriteBytes(stream,status,Encoding.UTF8.GetBytes(text),type);
        }
        static void WriteBytes(Stream stream,int status,byte[] body,string type)
        {
            var header=Encoding.ASCII.GetBytes("HTTP/1.1 "+status+" "+(status==200?"OK":"Result")+"\r\nContent-Type: "+type+"\r\nContent-Length: "+body.Length+"\r\nConnection: close\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nX-Content-Type-Options: nosniff\r\nContent-Security-Policy: default-src 'none'; script-src 'unsafe-inline'; style-src 'self' 'unsafe-inline'; font-src 'self'; connect-src 'self'; img-src data:; frame-ancestors 'none'; form-action 'none'; base-uri 'none'\r\n\r\n");
            stream.Write(header,0,header.Length);stream.Write(body,0,body.Length);
        }
        public void Dispose(){stopped=true;listener.Stop();Token="";lock(clients){foreach(var client in clients)client.Close();clients.Clear();}}
    }
}
