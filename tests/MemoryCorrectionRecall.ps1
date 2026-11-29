param([string]$AssemblyPath='build/WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop';$bin=(Resolve-Path $AssemblyPath).Path
[void][Reflection.Assembly]::LoadFrom($bin)
Add-Type -TypeDefinition @'
using System;using System.Threading;using System.Threading.Tasks;using WhaleChat;
public sealed class CorrectionNoVectors:ILocalVectors {public bool Installed{get{return false;}} public Task<float[][]> Encode(string[] s,CancellationToken t){throw new Exception("Lexical test must not encode");}public void Dispose(){}}
'@ -ReferencedAssemblies $bin
$dir=Join-Path $env:WHALECHAT_TEST_ROOT ('c'+[guid]::NewGuid().ToString('N').Substring(0,8));$store=[WhaleChat.ChatStore]::new((Join-Path $dir 'conversation.json'))
$rows=[Collections.Generic.List[WhaleChat.Message]]::new();$m=[WhaleChat.Message]::new($true,'收音机原话：陶瓷电容');$m.MemoryName='收音机';$m.MemoryNote='最后换了陶瓷电容';$m.MemoryTier='long';$m.MemoryDate=$m.When.ToString('yyyy-MM-dd');$rows.Add($m);$store.Save($rows)
$index=[WhaleChat.SemanticRecall]::new($dir,[CorrectionNoVectors]::new());$checks=0
function Check($ok,$label){if(!$ok){throw $label};$script:checks++;Write-Host "PASS $label"}
function Search($list,$query){return ,($index.Search($list,$query,[Threading.CancellationToken]::None).GetAwaiter().GetResult())}
try {
 $m=$store.Load()[0];$id=$m.MemoryId;$store.ReviseMemory('edit-1',$id,$m.Revision,'最后换了云母电容',$false,$false);$rows=$store.Load()
 Check ($rows[0].ContextBlocked -and $rows[0].Text.Contains('陶瓷电容')) 'old utterance remains blocked and preserved verbatim'
 Check ((Search $rows '收音机')[0].MemoryNote.Contains('云母电容')) 'current corrected fact remains recallable through its receipt'
 $w=[WhaleChat.Message]::new($true,'不应召回');$w.MemoryName='封锁事件';$w.MemoryNote='无更正回执';$w.MemoryTier='long';$w.ContextBlocked=$true;$rows.Add($w)
 Check ((Search $rows '封锁事件').Count -eq 0) 'blocked record without an exact correction receipt stays unavailable'
 $rows[0].MemoryNote='未经回执修改的值';Check ((Search $rows '收音机').Count -eq 0) 'receipt does not authorize a different value'
 $rows=$store.Load();$receipt=$rows|Where-Object RequestId -eq 'edit-1';$receipt.ContextBlocked=$true
 Check ((Search $rows '收音机').Count -eq 0) 'blocked receipt cannot authorize a corrected fact'
 $m=$store.Load()[0];$store.ReviseMemory('edit-2',$id,$m.Revision,'最后换了薄膜电容',$false,$false);$rows=$store.Load()
 Check ((Search $rows '收音机')[0].MemoryNote.Contains('薄膜电容')) 'second revision follows its new exact receipt'
 $store.ReviseMemory('forget',$id,$rows[0].Revision,'',$true,$false)
 Check ((Search $store.Load() '收音机').Count -eq 0) 'forget retires corrected facts even though old receipts remain'
}finally{$index.Dispose()}
Write-Host "$checks correction checks"
