$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'G4Cases.ps1') -HelpersOnly
$static=[Reflection.BindingFlags]'NonPublic,Static'
$ref=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.PhotoReference')
$mix=[WhaleChat.ChatStore].Assembly.GetType('WhaleChat.MixedIntent')
$resolve=$ref.GetMethod('Resolve',$static);$read=$mix.GetMethod('Read',$static);$held=$ref.GetMethod('Held',$static)
$rows=[Collections.Generic.List[WhaleChat.Message]]::new()
$source=[WhaleChat.Message]::new($true,'两张图');$source.PhotoPreviews=@('first','second');$source.PhotoDescriptions=@('红色雨伞旁的自行车','雾里的石桥');$rows.Add($source)
function Turn($txt){$u=[WhaleChat.Message]::new($true,$txt);$bound=$read.Invoke($null,@($txt));$reply=$resolve.Invoke($null,@($rows,$u,$bound,$null,$null));$rows.Add($u);[pscustomobject]@{m=$u;r=$reply}}
function Mask{$now=[datetime]::UtcNow;-join @(0,1|ForEach-Object {[int]$held.Invoke($null,@($rows,$source,[int]$_,$now))})}
$l=[WhaleChat.Message]::new($true,'今天先别点评这组照片');$l.PhotoHoldSource=$source.MessageId;$rows.Add($l)
Check ((Mask) -eq '11') 'previous whole-share hold remains effective on both images'
$x=Turn '我改主意了，单车那张现在可以聊了。'
Check ($x.m.PhotoChange.Action -eq 'resume' -and (Mask) -eq '01') 'modern single-photo release overrides just its slot in an old hold'
$x=Turn '单车那张图现在可以聊了。';Check (!$x.m.PhotoChange -and $x.r -like '*已经可以聊*' -and (Mask) -eq '01') 'repeated release of an already-open described image leaves its sibling alone'
$x=Turn '有雾的那张拍得怎么样？'
Check ($x.r -like '*先不点评*' -and !$x.m.PhotoChange -and (Mask) -eq '01') 'an ordinary request for a review does not silently restore the held photo'
foreach($txt in '朋友说雾那张可以聊了。','雾那张现在可以聊了吗？','“雾那张可以聊了”。','我不允许你说雾那张可以聊了。'){
 $x=Turn $txt;Check (!$x.m.PhotoChange -and (Mask) -eq '01') 'reported speech, questions, and negated permission do not release a photo'
}
$x=Turn '那张先别评价。';Check ($x.m.PhotoChange.Action -eq 'ask-pause' -and (Mask) -eq '11') 'unclear referent defers the pair until clarification'
$x=Turn '算了，取消这次确认。';Check ($x.m.PhotoChange.Action -eq 'cancel' -and (Mask) -eq '01') 'canceling an unresolved request restores only the temporary guard'
$x=Turn '红伞旁边的单车那张，今天先别评。';Check ($x.m.PhotoChange.Action -eq 'pause' -and (Mask) -eq '11') 'a colloquial compound description is grounded in the image label'
$x=Turn '刚才那张现在可以聊了。';Check ($x.m.PhotoChange.Action -eq 'ask-resume' -and (Mask) -eq '11') 'ambiguous release never reopens either held image'
$x=Turn '雾里的那张，另一张照常说。';Check ($x.m.PhotoChange.Action -eq 'resume' -and (Mask) -eq '10') 'spoken clarification of a release changes the designated target'
$x=Turn '雾那张，以后先别评价。';$tomorrow=[datetime]::UtcNow.AddDays(1)
Check ($held.Invoke($null,@($rows,$source,1,$tomorrow)) -and !$held.Invoke($null,@($rows,$source,0,$tomorrow))) 'an until-changed pause survives midnight while a today-only sibling expires'
$source.PhotoAllowed=$false
$x=Turn '红伞那张可以聊了。';Check (!$x.m.PhotoChange) 'withdrawn source cannot be rebound by description'
