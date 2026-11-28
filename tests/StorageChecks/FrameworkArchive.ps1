param([Parameter(Mandatory=$true)][string]$Archive,[switch]$Verify)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Security,System.Runtime.Serialization
$keyFile=Join-Path $Archive 'model-settings.json'
$url='https://api.openai.com'
$entropy=[Text.Encoding]::UTF8.GetBytes($url)
if($Verify){
 $saved=Get-Content $keyFile -Raw -Encoding UTF8 | ConvertFrom-Json
 $key=[Security.Cryptography.ProtectedData]::Unprotect([Convert]::FromBase64String($saved.protectedKey),$entropy,'CurrentUser')
 if([Text.Encoding]::UTF8.GetString($key) -ne 'synthetic-key-from-net8'){throw '密钥回读失败'}
 $root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
 $null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.PowerShell.dll'))
 $store=[WhaleChat.ChatStore]::new((Join-Path $Archive 'conversation.json'))
 if($store.Load()[0].When.ToUniversalTime() -ne [DateTime]::Parse('2023-11-14T22:13:20Z').ToUniversalTime()){throw '日期回读失败'}
 $card=Get-Content (Join-Path $Archive 'persona.json') -Raw -Encoding UTF8|ConvertFrom-Json
 if($card.Identity -ne '旧版鲸鱼娘'){throw '人格设置回读失败'}
 Write-Host 'PASS .NET 8 → Framework 密钥、日期与人格'
 return
}
$key=[Security.Cryptography.ProtectedData]::Protect([Text.Encoding]::UTF8.GetBytes('synthetic-key-from-framework'),$entropy,'CurrentUser')
@{BaseUrl=$url;Model='gpt-4o';Enabled=$true;protectedKey=[Convert]::ToBase64String($key)} |ConvertTo-Json|Set-Content $keyFile -Encoding UTF8
$root=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
Add-Type -AssemblyName PresentationCore
$null=[Reflection.Assembly]::LoadFrom((Join-Path $root 'build/WhaleChat.PowerShell.dll'))
$read=[WhaleChat.Message].Assembly.GetType('WhaleChat.PhotoAttachments').GetMethod('Read',[Reflection.BindingFlags]'Static,NonPublic')
$pic=$read.Invoke($null,(,[string[]]@((Join-Path $root 'design/companion-ui/assets/train.jpg'))))
$row=[WhaleChat.Message]::new($true,'旧版照片')
$row.PhotoPreviews=$pic
$row.When=[DateTimeOffset]::FromUnixTimeSeconds(1700000000).UtcDateTime
$list=[Collections.Generic.List[WhaleChat.Message]]::new()
$list.Add($row)
$serializer=[Runtime.Serialization.Json.DataContractJsonSerializer]::new($list.GetType())
$file=[IO.File]::Create((Join-Path $Archive 'conversation.json'))
try{$serializer.WriteObject($file,$list)}finally{$file.Dispose()}
@{Identity='旧版鲸鱼娘';Nature='慢慢来';Voice='嗯';Self='鲸鱼';Interests='雨'}|ConvertTo-Json|Set-Content (Join-Path $Archive 'persona.json') -Encoding UTF8

