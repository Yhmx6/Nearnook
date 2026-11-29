# Windows UI Automation against the installed EXE, with a fresh, isolated conversation.
param([string]$Executable = 'WhaleChat.exe')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'TestMonitor.ps1')
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$root = Split-Path $PSScriptRoot -Parent
$data = Join-Path ([IO.Path]::GetTempPath()) ('whale-glass-smoke-' + [guid]::NewGuid().ToString('N'))
$uia = [Windows.Automation.AutomationElement]
$tree = [Windows.Automation.TreeScope]::Descendants
$condition = [Windows.Automation.Condition]::TrueCondition
function Launch {
    $script:app = Start-Process -FilePath (Join-Path $root $Executable) -ArgumentList @('--data-dir', ('"' + $data + '"')) -WindowStyle Hidden -PassThru
}
function Close-App {
    if ($app -and !$app.HasExited) {
        [void]$app.CloseMainWindow()
        if (!$app.WaitForExit(8000)) { throw "测试窗口未正常关闭" }
    }
}
function Find-Visible([string]$name,[bool]$control=$false,[bool]$checkStartup=$false) {
    for ($i=0; $i -lt 70; $i++) {
        $app.Refresh()
        if ($app.HasExited) { throw '程序意外退出' }
        if ($app.MainWindowHandle -ne 0) {
            $window = $uia::FromHandle($app.MainWindowHandle)
            foreach ($e in $window.FindAll($tree,$condition)) {
                if ($checkStartup -and $e.Current.AutomationId -eq 'Draft' -and !$e.Current.IsOffscreen -and !$e.Current.BoundingRectangle.IsEmpty) {
                    throw '玻璃界面就绪前显示了原生输入框'
                }
                if (!$e.Current.IsOffscreen -and $e.Current.Name -ceq $name -and (!$control -or $e.Current.ControlType -ne [Windows.Automation.ControlType]::Text)) { return $e }
            }
        }
        Start-Sleep -Milliseconds 160
    }
    throw "未找到可见控件：$name"
}
function Press([string]$name) {
    $e = Find-Visible $name $true
    $pattern = $null
    if ($e.TryGetCurrentPattern([Windows.Automation.InvokePattern]::Pattern,[ref]$pattern)) { $pattern.Invoke(); return }
    if ($e.TryGetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern,[ref]$pattern)) { $pattern.Expand(); return }
    if ($e.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern,[ref]$pattern)) { $pattern.Select(); return }
    if ($e.TryGetCurrentPattern([Windows.Automation.TogglePattern]::Pattern,[ref]$pattern)) { $pattern.Toggle(); return }
    throw "控件没有可用的点击操作：$name · $($e.GetSupportedPatterns().ProgrammaticName)"
}
try {
    Launch
    $null = Find-Visible '搜索当前对话' $false $true
    Press '聊天背景'
    Press '透明度 100%'
    Press '磨砂强度 中'
    Press '关闭聊天背景'
    Press '最大化'
    Press '还原窗口'
    $null = Find-Visible '最大化'
    Press '最小化'
    $window = $uia::FromHandle($app.MainWindowHandle)
    $pattern = $window.GetCurrentPattern([Windows.Automation.WindowPattern]::Pattern)
    for ($i=0; $i -lt 40 -and $pattern.Current.WindowVisualState -ne 'Minimized'; $i++) { Start-Sleep -Milliseconds 50 }
    if ($pattern.Current.WindowVisualState -ne 'Minimized') { throw '窗口未最小化' }
    $pattern.SetWindowVisualState([Windows.Automation.WindowVisualState]::Normal)
    $draft = Find-Visible '和鲸鱼娘说点什么…'
    Write-Output 'PASS 集成窗口按钮最大化、还原、最小化'
    $note = '玻璃界面隔离验收'
    $text = '记进日记：' + $note
    $draft.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($text)
    Press '发送'
    $null = Find-Visible '好，我把你想留住的这件事记在今天的日记里了。'
    if (!(Get-Content -Raw -Encoding utf8 (Join-Path $data 'conversation.json')).Contains($note)) {throw '消息未落盘'}
    Write-Output 'PASS 玻璃输入栏真实收发与存档'
    Close-App
    Launch
    $null = Find-Visible '搜索当前对话' $false $true
    $null = Find-Visible $text
    Write-Output 'PASS 重启后回读同一对话'
    Press '聊天背景'
    foreach ($name in @('透明度 100%', '磨砂强度 中')) {
        $selection=(Find-Visible $name $true).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern)
        if (!$selection.Current.IsSelected) {throw "重启后未选中 $name"}
    }
    Press '关闭聊天背景'
    Write-Output 'PASS 玻璃调节与重启恢复'
    Press '查看鲸鱼娘近况'
    $null = Find-Visible '她眼中的你'
    Press '关闭近况'
    Press '手记'
    Press '日记与阅读'
    $null = Find-Visible ("你说：「" + $note + "」")
    Press '定位原话'
    $null = Find-Visible $text
    $null = Find-Visible '和鲸鱼娘说点什么…'
    Write-Output 'PASS 头像近况、真实日记与原话定位'
    Press '成长'
    Press '查看依据与修订'
    $onlyCurrent=(Find-Visible '只看当前' $true).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
    $initialState=$onlyCurrent.Current.ToggleState
    $onlyCurrent.Toggle()
    if($onlyCurrent.Current.ToggleState -eq $initialState){throw '成长历程筛选未切换'}
    $onlyCurrent.Toggle()
    Press '聊天'
    $null = Find-Visible '和鲸鱼娘说点什么…'
    Write-Output 'PASS 成长修订详情通过主导航返回'
    $pending = '切换控制台后的草稿'
    (Find-Visible '和鲸鱼娘说点什么…').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($pending)
    Press '控制台'
    $null = Find-Visible '记忆记录'
    Press '记忆星图'
    $null = Find-Visible '回放' $true
    Press '记忆本'
    $null = Find-Visible '添加一条记录' $true
    Press '互动'
    $null=Find-Visible '安静模式' $true
    $topic=$uia::FromHandle($app.MainWindowHandle).FindFirst($tree,[Windows.Automation.PropertyCondition]::new($uia::AutomationIdProperty,'AppointmentTopic'))
    $topic.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('手记里的海边照片')
    Press '保存约定'
    $null=Find-Visible '取消约定' $true
    Press '模型'
    $null = Find-Visible '测试连接' $true
    Press '角色'
    $null = Find-Visible '角色配置'
    $overview=Find-Visible '实时总览' $true
    $before=$overview.Current.BoundingRectangle
    Press '决定记录'
    $null=Find-Visible '当前决定'
    $after=(Find-Visible '实时总览' $true).Current.BoundingRectangle
    if([Math]::Abs($before.Top-$after.Top) -gt 1 -or [Math]::Abs($before.Left-$after.Left) -gt 1){throw "切换后标签移位：实时总览从 $before 跳到 $after"}
    Press '近况'
    $null=Find-Visible '翻相册' $true
    Press '人格树'
    $null=Find-Visible '查看人格枝条的成长历程' $true
    Press '查看人格枝条的成长历程'
    $timeline=(Find-Visible '成长历程' $true).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern)
    if(!$timeline.Current.IsSelected){throw '成长入口没有同步选中标签'}
    Write-Output 'PASS 跨排切换标签位置稳定，选中项和内容同步'
    Press '互动'
    if(!(Get-Content -Raw -Encoding UTF8 (Join-Path $data 'conversation.json')).Contains('手记里的海边照片')){throw '回访约定未保存'}
    Press '取消约定'
    Press '手记'
    $null=Find-Visible '日记与阅读' $true
    Press '聊天'
    $null=Find-Visible '和鲸鱼娘说点什么…'
    Press '控制台'
    $null=Find-Visible '记忆记录'
    Press '查看鲸鱼娘近况'
    $null=Find-Visible '她眼中的你'
    Press '关闭近况'
    if((Find-Visible '和鲸鱼娘说点什么…').GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value -ne $pending){throw '切换控制台后草稿丢失'}
    Write-Output 'PASS 控制台头像和返回聊天后保留草稿'
    Write-Output 'PASS 单一控制台记忆、星图、角色、互动、模型和主导航'
    Press '关闭窗口'
    if (!$app.WaitForExit(6000)) { throw '关闭按钮未退出测试窗口' }
} finally {
    Close-App
}

