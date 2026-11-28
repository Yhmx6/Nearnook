param([string]$AssemblyPath='build/WhaleChat.PowerShell.dll')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationFramework,PresentationCore,WindowsBase
$asm=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath).Path)
$t=$asm.GetType('WhaleChat.PhotoReference');$flags=[Reflection.BindingFlags]'Static,NonPublic'
$call=$t.GetMethod('ResolveOnView',$flags);$read=$asm.GetType('WhaleChat.MixedIntent').GetMethod('Read',$flags)
function Photo($label){$m=[WhaleChat.Message]::new($true,'已分享');$m.PhotoDescriptions=@($label);$m.PhotoPreviews=@($label);$rows.Add($m);return $m}
function Turn($words){
 $u=[WhaleChat.Message]::new($true,$words);$pending=$t.GetMethod('Pending',$flags).Invoke($null,@($rows,$u.When));$token=$null;if($pending){$token=$pending.MessageId}
 $reply=$call.Invoke($null,@($rows,$u,$read.Invoke($null,@($words)),$null,$token));$rows.Add($u);$script:lastReply=$reply;return $u.PhotoChange
}
function Check($ok,$msg){if(!$ok){throw $msg};Write-Host "PASS $msg"}
function Selects($ev,$m){return $ev.Action -eq 'pause' -and $ev.Keys.Count -eq 1 -and $ev.Keys[0].StartsWith($m.MessageId+':')}
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
$a=Photo '蓝门旁边放着水壶';$b=Photo '蓝门上挂着竹篮';$c=Photo '红门边放着水壶'
$ev=Turn '之前蓝门那张先别聊。';Check ($ev.Action -eq 'ask-pause' -and $ev.Keys.Count -eq 2) '三张中先保留两扇蓝门'
$ev=Turn '有水壶的那张。';Check (Selects $ev $a) '补充线索与前轮归属相交，红门的水壶不会抢占'
$ev=Turn '之前蓝门那张先别聊。'
$d=Photo '后来刚发的红门旁也有水壶'
$ev=Turn '记错了，是红门那张。';Check (Selects $ev $c) '显式改口能找回原问题中排除的候选，晚到新图不参与'
$ev=Turn '之前蓝门那张先别评。'
$ev=Turn '我刚才想起来，下周有个会。';Check ($null -eq $ev) '中间普通话题不冒充照片澄清'
$ev=Turn '竹篮那张。';Check (Selects $ev $b) '跨普通对话继续当前请求'
$rows.Clear()
$a=Photo '红色水壶边放着雨衣';$b=Photo '白色水壶边有红色毛巾'
$ev=Turn '之前黄色水壶那张先别点评。'
$ev=Turn '拍到雨衣那张。';Check ($ev.Action -eq 'ask-pause') '补充物件命中但前轮明确颜色矛盾时继续问'
$ev=Turn '我说错了，是红色水壶那张。';Check (Selects $ev $a) '纠正颜色后只暂停与物体绑定的颜色'
$rows.Clear()
$a=Photo '小院里有葡萄架';$b=Photo '小院里放着石凳';$c=Photo '公园中有石桌'
$ev=Turn '之前小院那张先别聊。';$c.PhotoAllowed=$false
$ev=Turn '不对，是石桌那张。';Check ($ev.Action -eq 'ask-pause' -and !@($ev.Keys|Where-Object {$_.StartsWith($c.MessageId+':')}).Count) '改口不会重新引入已撤回的照片'
$rows.Clear()
$a=Photo '市集街口';$b=Photo '市集街口'
$a.PhotoCues=[string[][]]::new(1);$a.PhotoCues[0]=@('雨棚','墙上有壁画')
$b.PhotoCues=[string[][]]::new(1);$b.PhotoCues[0]=@('雨棚','路中央有铜像')
$ev=Turn '之前市集那张先别聊。'
Check ($ev.Action -eq 'ask-pause' -and $lastReply.Contains('壁画') -and $lastReply.Contains('铜像') -and !$lastReply.Contains('雨棚')) '相同概括时，用两张已记录且能区分的细节追问'

