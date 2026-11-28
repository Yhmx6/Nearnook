param([string]$AssemblyPath='build\WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase,System.Net.Http,System.Web.Extensions
$null=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
function Check($ok,$label){if(!$ok){throw "FAILED: $label"};Write-Host "PASS: $label"}
function Hash($p){(Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash}
$dir=Join-Path $PWD ('build\identity-fixture-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $dir
$file=Join-Path $dir 'conversation.json'
$store=[WhaleChat.ChatStore]::new($file)
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
$tea=[WhaleChat.Message]::new($true,'我喜欢桂花乌龙');$tea.PreferenceKey='饮品';$tea.PreferenceValue='桂花乌龙'
$rows.Add($tea);$rows.Add([WhaleChat.Message]::new($false,'我记得你爱喝桂花乌龙'))
$drawing=[WhaleChat.Message]::new($true,'我的画稿还没画完，接下来要画窗边的小猫');$drawing.PhotoPreviews=@('photos/one.jpg','photos/two.jpg')
$rows.Add($drawing);$rows.Add([WhaleChat.Message]::new($false,'下次继续画小猫'))
$store.Save($rows)
# Recreate a legacy archive through JSON, preserving the serializer's date encoding.
$legacy=[IO.File]::ReadAllText($file) | ConvertFrom-Json
foreach($r in $legacy){foreach($key in @('MessageId','MemoryId','PreferenceId','Owner','Revision','SourceIds')){$r.PSObject.Properties.Remove($key)}}
[IO.File]::WriteAllText($file,($legacy|ConvertTo-Json -Depth 10),[Text.UTF8Encoding]::new($false))
$before=Hash $file
$preview=$store.PreviewMigration();$again=$store.PreviewMigration()
Check ((Hash $file)-eq $before -and !(Test-Path ($file+'.pre-identity.bak'))) 'preview leaves legacy bytes untouched and creates no backup'
Check (($preview.MessageId -join '|') -eq ($again.MessageId -join '|')) 'preview IDs deterministic across reloads'
Check (@($preview.MessageId|Select-Object -Unique).Count -eq 4) 'all legacy messages receive unique IDs'
Check (($preview.Text -join '|') -eq ($legacy.Text -join '|') -and ($preview[2].PhotoPreviews -join '|') -eq 'photos/one.jpg|photos/two.jpg') 'migration preserves order text and image references'
$store.Save($preview)
Check ((Hash ($file+'.pre-identity.bak')) -eq $before) 'first write keeps exact legacy backup'
$reopen=$store.Load()
Check (($preview.MessageId -join '|') -eq ($reopen.MessageId -join '|')) 'persisted IDs survive restart'
$store.Save($reopen)
Check ((Hash ($file+'.pre-identity.bak')) -eq $before) 'second save does not overwrite migration backup'
$id=$reopen[0].PreferenceId;$revision=$reopen[0].Revision
$store.ReviseMemory('correct-1',$id,$revision,'茉莉花茶',$false,$false)
$corrected=$store.Load()
Check ($corrected[0].PreferenceId -eq $id -and $corrected[0].Revision -eq ($revision+1) -and $corrected[0].PreferenceValue -eq '茉莉花茶') 'correction preserves fact ID and increments version'
$hash=Hash $file
$store.ReviseMemory('correct-1',$id,$revision,'茉莉花茶',$false,$false)
Check ((Hash $file)-eq $hash) 'duplicate request is byte-for-byte idempotent'
$conflict=$false;try{$store.ReviseMemory('correct-1',$id,$revision,'柠檬茶',$false,$false)}catch{$conflict=$true}
Check ($conflict -and (Hash $file)-eq $hash) 'request ID cannot be reused with changed arguments'
$conflict=$false;try{$store.ReviseMemory('stale',$id,$revision,'柠檬茶',$false,$false)}catch{$conflict=$true}
Check ($conflict -and (Hash $file)-eq $hash) 'old version rejected without mutation'
$conflict=$false;try{$store.Save($reopen)}catch{$conflict=$true}
Check ($conflict -and (Hash $file)-eq $hash) 'stale whole-session snapshot cannot overwrite a correction'
$recent=[WhaleChat.MemoryCycle]::Recent($corrected,[datetime]::UtcNow,'我的画稿画到哪里了')
Check (($recent.Text -join '|').Contains('窗边的小猫') -and !($recent.Text -join '|').Contains('桂花乌龙')) 'forgetting old tea retains independent unfinished drawing context'
$settings=[WhaleChat.ModelSettings]::new()
$payload=[WhaleChat.ChatApi].GetMethod('Payload',[Reflection.BindingFlags]'Static,NonPublic')
$body=$payload.Invoke($null,@($settings,'我的画稿画到哪里了',$corrected,$false))
Check ($body.Contains('窗边的小猫') -and !$body.Contains('桂花乌龙')) 'actual model payload keeps drawing and excludes obsolete tea'
$store.ReviseMemory('forget-1',$id,$corrected[0].Revision,'',$true,$false)
$forgotten=$store.Load()
Check ($forgotten[0].PreferenceId -eq $id -and !$forgotten[0].PreferenceValue -and $forgotten[0].Revision -eq 3) 'forget keeps versioned tombstone'
Check ($forgotten[0].Text -eq '我喜欢桂花乌龙') 'original chat remains available for manual inspection'
Check (@([WhaleChat.PreferenceMemory]::Entries($forgotten)).Count -eq 0) 'forgotten preference absent after restart'
$hash=Hash $file;$store.ReviseMemory('forget-1',$id,2,'',$true,$false)
Check ((Hash $file)-eq $hash) 'replayed forget does not append receipt or resurrect value'
$hash=Hash $file
$lock=[IO.File]::Open($file,[IO.FileMode]::Open,[IO.FileAccess]::Read,[IO.FileShare]::None)
$failed=$false;try{$store.ReviseMemory('blocked',$id,3,'茶',$false,$false)}catch{$failed=$true}finally{$lock.Dispose()}
Check ($failed -and (Hash $file)-eq $hash) 'locked archive fails without mutation'
# Provenance has versions; only dependent replies are invalidated.
$new=[Collections.Generic.List[WhaleChat.Message]]::new()
$u=[WhaleChat.Message]::new($true,'我喜欢红茶');$u.PreferenceKey='饮品';$u.PreferenceValue='红茶';$new.Add($u)
$a=[WhaleChat.Message]::new($false,'我记住你的口味了');$a.ContextSources=@([WhaleChat.IdentityLedger]::Reference($u));$new.Add($a)
$u2=[WhaleChat.Message]::new($true,'画稿正在画猫');$new.Add($u2)
$a2=[WhaleChat.Message]::new($false,'下次补上胡须');$a2.ContextSources=@([WhaleChat.IdentityLedger]::Reference($u2));$new.Add($a2)
$other=[WhaleChat.ChatStore]::new((Join-Path $dir 'provenance.json'));$other.Save($new)
$other.ReviseMemory('forget',$new[0].PreferenceId,1,'',$true,$false)
$out=$other.Load();$context=[WhaleChat.MemoryCycle]::Recent($out,[datetime]::UtcNow,'画稿')
Check (!($context.Text -contains '我记住你的口味了') -and ($context.Text -contains '下次补上胡须')) 'new replies invalidate by exact provenance while independent reply survives'
$natural=[Collections.Generic.List[WhaleChat.Message]]::new()
$first=[WhaleChat.Message]::new($true,'我喜欢喝乌龙茶')
$null=[WhaleChat.DialogueLearning]::Learn($first,$natural,$null);$natural.Add($first)
$natural.Add([WhaleChat.Message]::new($false,'记住了'))
$ns=[WhaleChat.ChatStore]::new((Join-Path $dir 'natural.json'));$ns.Save($natural)
$stable=$natural[0].PreferenceId
$second=[WhaleChat.Message]::new($true,'我不喜欢喝乌龙茶')
$null=[WhaleChat.DialogueLearning]::Learn($second,$natural,$null);$natural.Add($second);$natural.Add([WhaleChat.Message]::new($false,'知道了'))
$ns.Save($natural)
$active=@([WhaleChat.PreferenceMemory]::Entries($ns.Load()))
Check ($active.Count -eq 1 -and $active[0].PreferenceId -eq $stable -and $active[0].Revision -eq 2 -and $active[0].Disliked) 'natural reversal keeps stable fact ID across source messages'
$ns.ReviseMemory('natural-edit',$stable,2,'白茶',$false,$false)
$corrected=$ns.Load();$active=@([WhaleChat.PreferenceMemory]::Entries($corrected))[0]
$answer=[WhaleChat.Message]::new($false,'现在的口味已经更新');$answer.ContextSources=@([WhaleChat.IdentityLedger]::PreferenceReference($active));$corrected.Add($answer);$ns.Save($corrected)
Check ([WhaleChat.IdentityLedger]::Usable($corrected[-1],$corrected)) 'new reply may cite corrected active fact while old source text stays blocked'
$another=[WhaleChat.ChatStore]::new((Join-Path $dir 'natural.json'))
$conflict=$false;try{$another.ReviseMemory('second-client',$stable,2,'绿茶',$false,$false)}catch{$conflict=$true}
Check ($conflict -and @([WhaleChat.PreferenceMemory]::Entries($another.Load()))[0].PreferenceValue -eq '白茶') 'second client with stale revision cannot overwrite current value'
$ns.ReviseMemory('no-op',$stable,$active.Revision,'白茶',$false,$false)
Check ($ns.Load()[-1].ResetsModelContext -ne $true) 'saving unchanged fact does not reset unrelated conversation'
$stale=$ns.Load();$fresh=$ns.Load();$fresh.Add([WhaleChat.Message]::new($true,'新消息'));$ns.Save($fresh)
$conflict=$false;try{$ns.Save($stale)}catch{$conflict=$true}
Check ($conflict -and $ns.Load()[-1].Text -eq '新消息') 'stale snapshot cannot silently remove a concurrently appended message'
Write-Host ('FIXTURE_DIR='+$dir)

# Exercise the shipped control surface, then reopen and inspect its real request payload.
$uiStore=[WhaleChat.ChatStore]::new((Join-Path $dir 'desktop.json'))
$seed=[Collections.Generic.List[WhaleChat.Message]]::new()
$t=[WhaleChat.Message]::new($true,'我喜欢喝桂花乌龙');$t.PreferenceKey='饮品';$t.PreferenceValue='桂花乌龙';$seed.Add($t)
$seed.Add([WhaleChat.Message]::new($false,'记下了'))
$seed.Add([WhaleChat.Message]::new($true,'画稿还差窗边小猫的胡须'));$seed.Add([WhaleChat.Message]::new($false,'下次补上'))
$uiStore.Save($seed)
function OpenLedgerWindow {
 $script:controller=[WhaleChat.ChatWindow]::new($uiStore,[WhaleChat.LocalDemo]::new())
 $script:w=$controller.View;$w.WindowStartupLocation='Manual';$w.Left=-15000;$w.Top=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false;$w.Show()
}
function LedgerClick($name){$w.FindName($name).RaiseEvent([Windows.RoutedEventArgs]::new([Windows.Controls.Button]::ClickEvent))}
try {
 OpenLedgerWindow;LedgerClick ConsoleOpen;LedgerClick MemoryToggle
 $picker=$w.FindName('RecordPicker');$picker.SelectedItem=@($picker.Items|Where-Object {$_.ToString().Contains('桂花乌龙')})[0]
 LedgerClick RecordForget;LedgerClick RecordForget
 Check ($w.FindName('RecordResult').Text -eq '已保存。') 'desktop console commits targeted forget'
 $w.Close();OpenLedgerWindow
 $persisted=$uiStore.Load();$body=$payload.Invoke($null,@([WhaleChat.ModelSettings]::new(),'我的画稿画到哪里了',$persisted,$false))
 Check ($body.Contains('窗边小猫的胡须') -and !$body.Contains('桂花乌龙')) 'desktop restart keeps unfinished drawing in actual payload after tea forget'
} finally {if($w){$w.Close()}}
