param([ValidateSet('Baseline','Release')][string]$Stage='Release',[switch]$Unseen,[switch]$Verify)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$binaryPath=if($Stage -eq 'Baseline'){Join-Path $root 'build/real-scenes-baseline/WhaleChat.exe'}else{Join-Path $root 'build/WhaleChat.PowerShell.dll'}
. (Join-Path $PSScriptRoot 'G3Desktop.ps1') -Live -HelpersOnly -ReleaseAssembly $binaryPath
$cache=Join-Path $root 'build/real-scenes-data';$null=New-Item -Force -ItemType Directory $cache
$archive=Join-Path $cache 'coco128.zip'
if(!(Test-Path $archive)){Invoke-WebRequest -UseBasicParsing 'https://github.com/ultralytics/assets/releases/download/v0.0.0/coco128.zip' -OutFile $archive}
if((Get-FileHash $archive).Hash -ne '61E5E3028863D8FFC3B81D6A514603954889F0EDD5E4B44C4CE60B2DA99AEB8E'){throw 'Unexpected photo archive'}
$extract=Join-Path $cache 'coco128/images/train2017'
if(!(Test-Path (Join-Path $extract '000000000471.jpg'))){Expand-Archive -LiteralPath $archive -DestinationPath $cache -Force}
$folder=Join-Path $root ('build/real-scenes-capture-'+[guid]::NewGuid().ToString('N'))
$flags=[Reflection.BindingFlags]'NonPublic,Instance'
$online=[WhaleChat.ModelSettings]::Load((Join-Path $env:LOCALAPPDATA 'WhaleChat/model-settings.json'))
if(!$online.Enabled -or $online.BaseUrl.TrimEnd('/') -ne 'https://api.deepseek.com'){throw 'Configured official vision provider unavailable'}
$offline=[WhaleChat.ModelSettings]::new()
$captures=@()
foreach($flip in 0,1){
 $order=if($flip){127,74,64,641,605,394,78,471}else{471,78,394,605,641,64,74,127}
 if($Unseen){$order=if($flip){349,382,71,201}else{201,71,382,349}}
 $path=Join-Path $folder ("order-"+$flip+"/conversation.json");$store=[WhaleChat.ChatStore]::new($path);$api=[G3Api]::new();$api.Live=$true
 $chat=[WhaleChat.ChatWindow]::new($store,[WhaleChat.LocalDemo]::new(),$api,[G3Vectors]::new());$w=$chat.View
 $photos=@()
 try{
  $w.WindowStartupLocation='Manual';$w.Top=-15000;$w.Left=-15000;$w.ShowActivated=$false;$w.ShowInTaskbar=$false
  [Threading.SynchronizationContext]::SetSynchronizationContext([Windows.Threading.DispatcherSynchronizationContext]::new($w.Dispatcher));$w.Show()
  foreach($batch in 0..($order.Count/2-1)){
   $ids=@($order[2*$batch],$order[2*$batch+1]);$paths=[string[]]@($ids|ForEach-Object {Join-Path $extract (('{0:D12}' -f $_)+'.jpg')})
   $chat.GetType().GetField('settings',$flags).SetValue($chat,$online)
   $chat.GetType().GetMethod('LoadPhotos',$flags).Invoke($chat,(,$paths))
   for($attempt=0;$attempt -lt 2;$attempt++){
    $api.LiveContent=$null;Say '这两张照片给你看看，你注意到了什么？' $false
    $watch=[Diagnostics.Stopwatch]::StartNew();while($chat.GetType().GetField('request',$flags).GetValue($chat) -and $watch.Elapsed.TotalSeconds -lt 105){Start-Sleep -Milliseconds 80;Pump}
    $rows=$store.Load();$source=$rows[-2];$saved=@($rows|Where-Object PhotoPreviews).Count
    if($saved -eq $batch+1 -and $source.Mine -and $source.PhotoPreviews.Length -eq 2){break}
    $api.LiveContent|Set-Content -Encoding UTF8 (Join-Path $folder ('failed-'+$flip+'-'+$batch+'-'+$attempt+'.txt'))
    Write-Host ('Uncommitted image request '+$flip+'/'+$batch+': '+$w.FindName('Issue').Text)
    if($attempt -eq 1 -or $saved -ne $batch -or $chat.GetType().GetField('request',$flags).GetValue($chat)){throw 'Image turn did not commit cleanly'}
   }
   foreach($slot in 0,1){
    $info=[ordered]@{id=$ids[$slot];batch=$batch;slot=$slot;key=$source.MessageId+':'+$slot+':'+[WhaleChat.PhotoJournal]::SourceId($source,$slot);sha256=(Get-FileHash $paths[$slot]).Hash;description=$(if($source.PhotoDescriptions){$source.PhotoDescriptions[$slot]});cues=$(if($source.PhotoCues){@($source.PhotoCues[$slot])})}
    $photos+=$info
   }
   $chat.GetType().GetField('settings',$flags).SetValue($chat,$offline);Say '我先去接杯水。' $false
  }
  Say '今天路上还挺安静的。' $false;Say '杯子放在桌上了。' $false
  $captures+=[ordered]@{order=$flip;path=$path;photos=$photos;requests=$api.Calls}
 }finally{$w.Close()}
}
$tag=if($Unseen){$Stage+'-unseen'}else{$Stage};if($Verify){$tag+='-verify'}
[ordered]@{stage=$Stage;binary=(Get-FileHash $binaryPath).Hash;model=$online.Model;captures=$captures}|ConvertTo-Json -Depth 7|Set-Content -Encoding UTF8 (Join-Path $root ("build/RealScenes-Capture-"+$tag+".json"))
