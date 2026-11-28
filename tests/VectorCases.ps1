# Included by ModelSmoke. Synthetic vectors test integration; LiveQwen tests the real model.
$fixtureSource=@'
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using WhaleChat;
public class VectorFixture : ILocalVectors {
    public int Documents,Queries;
    public bool Broken,Invalid,Hold;
    public readonly ManualResetEventSlim Entered=new ManualResetEventSlim(false), Release=new ManualResetEventSlim(false);
    public bool Installed {get {return true;}}
    public Task<float[][]> Encode(string[] input,CancellationToken token) {
        token.ThrowIfCancellationRequested();
        if(Hold) { Entered.Set(); Release.Wait(10000); }
        if(Broken) throw new System.IO.IOException("fixture offline");
        return Task.FromResult(input.Select(s=>{
            bool q=s.StartsWith("Instruct:");
            if(q) Queries++; else Documents++;
            var v=new float[Invalid ? 3 : 1024];
            int pos=s.Contains("拍照") || s.Contains("摄影") ? 0 : s.Contains("钢琴") ? 1 : (q ? 2 : (Invalid ? 2 : 3));
            v[pos]=1; return v;
        }).ToArray());
    }
    public void Dispose() {}
}
'@
$options=New-Object System.CodeDom.Compiler.CompilerParameters
$options.GenerateInMemory=$true
[void]$options.ReferencedAssemblies.Add($exe)
[void]$options.ReferencedAssemblies.Add('System.Core.dll')
$compiler=New-Object Microsoft.CSharp.CSharpCodeProvider
try { $compiled=$compiler.CompileAssemblyFromSource($options,$fixtureSource) } finally { $compiler.Dispose() }
if ($compiled.Errors.HasErrors) { throw $compiled.Errors[0].ErrorText }
$vectors=$compiled.CompiledAssembly.CreateInstance('VectorFixture')
$w.Close()
$items=$store.Load()
foreach($pair in @(@('相机资质','考过了摄影师资格考试'),@('剧院演出','听了钢琴独奏'))) {
    $m=[WhaleChat.Message]::new($true,'合成事件'); $m.MemoryTier='long'
    $m.MemoryName=$pair[0]; $m.MemoryNote=$pair[1]; $m.MemoryDate=$m.When.ToString('yyyy-MM-dd')
    $items.Add($m); $items.Add([WhaleChat.Message]::new($false,'记录'))
}
$store.Save($items)
function VectorWindow {
    $view=[WhaleChat.ChatWindow]::new($store,$local,$api,$vectors).View
    $view.WindowStartupLocation='Manual'; $view.Left=-15000; $view.Top=-15000
    $view.ShowActivated=$false; $view.ShowInTaskbar=$false; $view.Show(); return $view
}
$w=VectorWindow
$cache=Join-Path $folder 'qwen-06b-q8-v1-index'
try {
    $calls=$fixture.Count
    Say '回忆往事：拍照那个证'; Drain
    Check ($store.Load()[-1].Text.Contains('相机资质') -and $fixture.Count -eq $calls -and $vectors.Documents -ge 2) 'explicit fuzzy recall works locally with relevant active long-term ID'
    $docs=$vectors.Documents
    $w.Close(); $w=VectorWindow
    Say '还记得我拍照考过的证吗'; Drain
    $lines=($fixture.Body | ConvertFrom-Json).messages
    Check (($lines | Where-Object {$_.content.StartsWith('相关往事')}).content.Contains('相机资质') -and $vectors.Documents -eq $docs) 'normal online conversation uses selected memory and cached documents across restart'
    Say '回忆往事：钢琴那晚'; Drain
    Check ($store.Load()[-1].Text.Contains('剧院演出')) 'second topic uses a distinct vector'
    DeskAdd '测试生日' '5月4日' 0; $q=$vectors.Queries; Say '回忆往事：测试生日'
    Check ($store.Load()[-1].Text.Contains('5月4日') -and $vectors.Queries -eq $q) 'exact permanent lookup bypasses embedding requests'
    $n=@(Get-ChildItem -LiteralPath $cache -Filter '*.qv').Count
    $beforeRows=$store.Load().Count; $beforeCalls=$fixture.Count
    $vectors.Hold=$true
    (Ctrl Draft).Text='还记得我拍照考过的证吗'; Click Send
    WaitFor { $vectors.Entered.IsSet }
    try {
        $lock=[IO.File]::Open($file,'Open','Read','Read')
        try {DeskForget '相机资质'; Check ((Ctrl CancelRequest).IsVisible -and @($store.Load()|Where-Object MemoryName -eq '相机资质').Count -eq 1) 'failed deletion keeps committed source during retrieval'}
        finally {$lock.Dispose()}
        DeskForget '相机资质'
    } finally {$vectors.Hold=$false; $vectors.Release.Set()}
    WaitFor { !(Ctrl Draft).IsReadOnly }
    Check ($fixture.Count -eq $beforeCalls -and $store.Load().Count -eq $beforeRows+1 -and (Ctrl Draft).Text -eq '还记得我拍照考过的证吗') 'late vector result issues no model call or reply, retains draft, and cannot restore forgotten source'
    Check (@(Get-ChildItem -LiteralPath $cache -Filter '*.qv').Count -eq $n-1) 'forget prunes vector cache'
    Say '回忆往事：拍照那个证'
    Check (!$store.Load()[-1].Text.Contains('相机资质')) 'forgotten event cannot reappear through vector search'
    DeskAdd '饮品' '乌龙'; $q=$vectors.Queries; Say '回忆：饮品'
    Check ($vectors.Queries -eq $q -and $store.Load()[-1].Text.Contains('乌龙')) 'explicit preference recall remains lexical'
    Say '回忆往事：怎么清洗滤网'
    Check ($store.Load()[-1].Text.Contains('没有找到')) 'unrelated query can return zero results'
    DeskCorrect '剧院演出' '钢琴独奏加了安可曲'
    $before=$vectors.Documents; Say '回忆往事：钢琴那晚'
    Check ($store.Load()[-1].Text.Contains('加了安可曲') -and $vectors.Documents -eq $before+1) 'correction re-embeds only the changed summary'
    $vectors.Broken=$true; Say '回忆往事：钢琴'
    Check ($store.Load()[-1].Text.Contains('剧院演出')) 'offline embedding runtime falls back to lexical recall'
    $vectors.Broken=$false; $vectors.Invalid=$true; Say '回忆往事：没见过的新话题'
    Check ($store.Load()[-1].Text.Contains('没有找到')) 'malformed vectors allow an empty fallback result'
} finally {
    if([IO.Directory]::Exists($cache)) {foreach($f in [IO.Directory]::GetFiles($cache,'*.qv')) {[IO.File]::Delete($f)}; [IO.Directory]::Delete($cache,$false)}
}
