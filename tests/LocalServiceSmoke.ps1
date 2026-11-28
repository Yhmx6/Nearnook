param([string]$DataRoot=[IO.Path]::GetTempPath())
$ErrorActionPreference='Stop'
$exe=Join-Path (Split-Path $PSScriptRoot -Parent) 'build/WhaleChat.PowerShell.dll'
$asm=[Reflection.Assembly]::LoadFrom($exe)
$dir=Join-Path $DataRoot ([guid]::NewGuid().ToString('N'))
$null=[IO.Directory]::CreateDirectory($dir)
$fake=Join-Path $dir 'llama-server.exe'
$class=@'
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Web.Script.Serialization;
class Fixture {
    static string Arg(string[] args,string key) {return args[Array.IndexOf(args,key)+1];}
    public class Body { public string model; public string[] input; }
    static void Main(string[] args) {
        if(Arg(args,"--host")!="127.0.0.1" || Arg(args,"--pooling")!="last" || Array.IndexOf(args,"--embeddings")<0) return;
        string key=Arg(args,"--api-key");
        var sock=new TcpListener(IPAddress.Loopback,int.Parse(Arg(args,"--port"))); sock.Start();
        File.WriteAllText("fixture.pid",Process.GetCurrentProcess().Id.ToString());
        for(;;) using(var client=sock.AcceptTcpClient()) using(var stream=client.GetStream()) {
            var reader=new StreamReader(stream,Encoding.UTF8,false,1024,true);
            string line=reader.ReadLine(), header; bool auth=false; int size=0;
            while(!string.IsNullOrEmpty(header=reader.ReadLine())) {
                if(header=="Authorization: Bearer "+key) auth=true;
                if(header.StartsWith("Content-Length: ",StringComparison.OrdinalIgnoreCase)) size=int.Parse(header.Substring(16));
                if(header.ToLowerInvariant().Contains("100-continue")) { var ok=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");stream.Write(ok,0,ok.Length); }
            }
            string json="{}"; bool good=auth;
            if(line.StartsWith("POST /v1/embeddings ")) {
                // This fixture sends ASCII inputs, so byte and character counts match.
                var buf=new char[size]; reader.ReadBlock(buf,0,size);
                var body=new JavaScriptSerializer().Deserialize<Body>(new string(buf));
                good=good && body.model=="qwen-memory" && body.input.Length==2 && body.input[1]=="second";
                json="{\"data\":[{\"index\":1,\"embedding\":[0,1]},{\"index\":0,\"embedding\":[1,0]}]}";
            } else good=good && line.StartsWith("GET /health ");
            var bytes=Encoding.ASCII.GetBytes("HTTP/1.1 "+(good?"200 OK":"400 Bad Request")+"\r\nConnection: close\r\nContent-Length: "+json.Length+"\r\n\r\n"+json);
            stream.Write(bytes,0,bytes.Length);
        }
    }
}
'@
$engine=$null
try {
    $opts=New-Object System.CodeDom.Compiler.CompilerParameters
    $opts.GenerateExecutable=$true; $opts.OutputAssembly=$fake
    [void]$opts.ReferencedAssemblies.Add('System.Web.Extensions.dll')
    [void]$opts.ReferencedAssemblies.Add('System.dll')
    $compiler=New-Object Microsoft.CSharp.CSharpCodeProvider
    try {$r=$compiler.CompileAssemblyFromSource($opts,$class)} finally {$compiler.Dispose()}
    if($r.Errors.HasErrors) {throw ($r.Errors | Out-String)}
    [IO.File]::WriteAllText((Join-Path $dir 'Qwen3-Embedding-0.6B-Q8_0.gguf'),'synthetic')
    $ctor=[WhaleChat.LocalQwen].GetConstructor([Reflection.BindingFlags]'Instance,NonPublic',$null,[type[]]@([string]),$null)
    $engine=$ctor.Invoke([object[]]@($dir.PSObject.BaseObject))
    $values=$engine.Encode([string[]]@('first','second'),[Threading.CancellationToken]::None).GetAwaiter().GetResult()
    if($values.Length -ne 2 -or $values[0][0] -ne 1 -or $values[1][1] -ne 1) {throw 'response order was not restored'}
    Write-Host 'PASS: starts hidden helper on loopback, passes auth and pooling, posts model and array, restores embedding order'
    $child=[Diagnostics.Process]::GetProcessById([int][IO.File]::ReadAllText((Join-Path $dir 'fixture.pid')))
    $engine.Dispose()
    if(!$child.WaitForExit(3000)) {throw 'local helper survived disposal'}
    $child.Dispose()
    Write-Host 'PASS: owned helper exits when the client closes'
} finally {
    if($engine) {$engine.Dispose()}
    foreach($f in [IO.Directory]::GetFiles($dir)) {[IO.File]::Delete($f)}
    [IO.Directory]::Delete($dir,$false)
}
