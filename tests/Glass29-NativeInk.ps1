# Check native label contrast on the physical pixels captured by PrintWindow.
# For each label take local background estimates from the whitespace between glyphs.
function Wait-NativeInk($view) {
    Start-Sleep -Milliseconds 320
    $view.Dispatcher.Invoke([Action]{},[Windows.Threading.DispatcherPriority]::ApplicationIdle)
    $view.UpdateLayout()
}
function Measure-NativeLabels($bitmap,$window,$rect,[string]$name,[string]$directory) {
    $night=$name.Contains('night')
    $labels=if($name.StartsWith('10') -or $name.StartsWith('11')){
        @('SkyTitle','SkyMeta','SkyDescription','SkyEvidence','SkyCount')
    }elseif($name.StartsWith('07')) {
        @('OverviewMood','OverviewThought','OverviewWish','ThinkingStatus')
    }else{
        @('ApiEnabled','ApiModel','ApiVision','KeyHint','ApiApply')
    }
    function Lum($c) {
        $v=foreach($n in $c.R,$c.G,$c.B){
            $s=$n/255.0
            if($s -le .04045){$s/12.92}else{[Math]::Pow(($s+.055)/1.055,2.4)}
        }
        .2126*$v[0]+.7152*$v[1]+.0722*$v[2]
    }
    [xml]$theme=Get-Content (Join-Path $PSScriptRoot '../src/UI/NativeGlass.xaml') -Raw -Encoding UTF8
    $brushes=@{}
    foreach($brush in $theme.ResourceDictionary.SolidColorBrush){$brushes[$brush.Key]=[string]$brush.Color}
    $samples=foreach($id in $labels){
        $condition=[Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::AutomationIdProperty,$id)
        $node=$window.FindFirst([Windows.Automation.TreeScope]::Descendants,$condition)
        if(!$node -or $node.Current.IsOffscreen){continue}
        $box=$node.Current.BoundingRectangle
        $scale=$bitmap.Width/$rect.Width
        $x=($box.X-$rect.X)*$scale
        $y=($box.Y-$rect.Y)*$scale
        $width=$box.Width*$scale
        if($id -in 'ApiEnabled','ApiVision'){$x+=52*$scale;$width-=52*$scale}
        $textWidth=[Math]::Min(100,$width-6)
        $midY=[int]($y+$box.Height*$scale*.5)
        $brush=if($id -in 'ThinkingStatus','KeyHint','SkyMeta'){'SecondaryInk'}elseif($id -eq 'OverviewThought'){'HandInk'}elseif($id -eq 'ApiApply'){'PrimaryInk'}else{'Ink'}
        if($night -and $brushes.ContainsKey('Night'+$brush)){$brush='Night'+$brush}
        $ink=$brushes[$brush]
        # Sample the same gradient in the button's vertical padding, clear of its glyph strokes.
        if($id -eq 'ApiApply'){$midY=[int]($y+5*$scale)}
        $fg=Lum ([Drawing.ColorTranslator]::FromHtml($ink))
        $ratios=foreach($fraction in .2,.5,.8){
            $midX=[int]($x+3+$textWidth*$fraction)
            $pixels=foreach($dy in -3..3){foreach($dx in -3..3){
                if($midX+$dx -ge 0 -and $midX+$dx -lt $bitmap.Width -and $midY+$dy -ge 0 -and $midY+$dy -lt $bitmap.Height){
                    Lum ($bitmap.GetPixel($midX+$dx,$midY+$dy))
                }
            }}
            if($pixels.Count){
                $ordered=@($pixels|Sort-Object)
                $quantile=if($night){.2}else{.8}
                $bg=$ordered[[int][Math]::Floor(($ordered.Count-1)*$quantile)]
                ([Math]::Max($bg,$fg)+.05)/([Math]::Min($bg,$fg)+.05)
            }
        }
        if($ratios){[ordered]@{control=$id;ink=$ink;minimum=[Math]::Round(($ratios|Measure-Object -Minimum).Minimum,2)}}
    }
    if(@($samples).Count -lt 3){throw "原生文字取样不足 $name"}
    $samples|ConvertTo-Json|Set-Content -Encoding UTF8 (Join-Path $directory ($name.Replace('.png','-native-ink.json')))
}
