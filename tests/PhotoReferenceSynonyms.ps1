param([string]$AssemblyPath='build/WhaleChat.Fixture.dll')
$ErrorActionPreference='Stop'
$assembly=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath))
$method=$assembly.GetType('WhaleChat.PhotoReference').GetMethod('PhraseIn',[Reflection.BindingFlags]'NonPublic,Static')
function Match($caption,$term){
 $evidence=[Collections.Generic.List[string]]::new();$evidence.Add($caption)
 return $method.Invoke($null,@($evidence,$term))
}
function Check($ok,$name){if(!$ok){throw $name};Write-Host "PASS $name"}
Check (Match '猫头鹰烛台和复古座钟' '蜡烛') 'candle arrangement caption is a reference clue'
Check (Match '窗边烛光和水杯' '蜡烛') 'candlelight supports candle reference'
Check (!(Match '空烛台和复古座钟' '蜡烛')) 'explicit empty holder does not support a candle'
Check (!(Match '暖光下的复古座钟' '蜡烛')) 'warm lighting alone does not manufacture a candle'
Check (!(Match '木桌上有拉花拿铁和水杯' '蓝碟')) 'coffee alone does not manufacture a blue saucer'
$type=$assembly.GetType('WhaleChat.PhotoReference');$flags=[Reflection.BindingFlags]'NonPublic,Static'
$normal=$type.GetMethod('Normal',$flags);$describes=$type.GetMethod('Describes',$flags)
$itemType=$type.GetNestedType('Item',[Reflection.BindingFlags]'NonPublic')
function Describes($caption,$clue){
 $item=[Activator]::CreateInstance($itemType,$true)
 $itemType.GetField('Label',[Reflection.BindingFlags]'Instance,NonPublic').SetValue($item,$caption)
 $hint=$normal.Invoke($null,@($clue))
 return $describes.Invoke($null,@($item,$hint))
}
Check (Describes '木桌上有拉花拿铁和水杯' '杯子里有拉花') 'container and content clues are both grounded'
Check (!(Describes '木桌上有水杯' '杯子里有拉花')) 'missing content stays uncertain'
Check (!(Describes '墙上的拉花图案' '杯子里有拉花')) 'missing container stays uncertain'
Check (!(Describes '水杯与拉花拿铁' '杯子里没有拉花')) 'negative contents do not become positive clues'
