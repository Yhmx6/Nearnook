function New-NearnookShowcaseSeed {
    param(
        [Parameter(Mandatory)][string]$DataDir,
        [Parameter(Mandatory)][string]$RepoRoot
    )
    $archive = [IO.Path]::GetFullPath($DataDir)
    $showcaseRoot = [IO.Path]::GetFullPath((Join-Path $RepoRoot 'build/v40/t/showcase'))
    if (!$archive.StartsWith($showcaseRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'The showcase seed requires a new archive below build/v40/t/showcase.'
    }
    if (!(Test-Path -LiteralPath $archive -PathType Container) -or @(Get-ChildItem -Force -LiteralPath $archive).Count) {
        throw 'The seed destination must be an empty, newly created directory.'
    }

    Add-Type -AssemblyName PresentationFramework
    $null = [Reflection.Assembly]::LoadFrom((Join-Path $RepoRoot 'build/WhaleChat.Fixture.dll'))
    $store = [WhaleChat.ChatStore]::new((Join-Path $archive 'conversation.json'))
    $rows = [Collections.Generic.List[WhaleChat.Message]]::new()
    # Anchor the story in the evening of the previous local day, even on a morning replay.
    $evening = [datetime]::Today.AddDays(-1).AddHours(18).ToUniversalTime()
    function New-StoryRow([bool]$Mine, [string]$Words, [int]$DaysAgo, [int]$Minutes) {
        $row = [WhaleChat.Message]::new($Mine, $Words)
        $row.When = $evening.AddDays(-$DaysAgo).AddMinutes($Minutes)
        $rows.Add($row)
        return $row
    }
    function Set-ReadingPage($Row, $Book, $Part, $Quote, $Note) {
        $Row.Reading = [WhaleChat.ReadingPage]::new()
        $Row.Reading.Book = $Book
        $Row.Reading.Part = $Part
        $Row.Reading.Quote = $Quote
        $Row.Reading.Feeling = $Note
    }
    $wallpapers = Join-Path $RepoRoot 'design/glass/wallpapers'
    $images = @{}
    $mediaHashes = [ordered]@{}
    foreach ($name in 'coast-day.jpg', 'coast-dusk.jpg') {
        $sourceFile = Join-Path $wallpapers $name
        $images[$name] = [Convert]::ToBase64String([IO.File]::ReadAllBytes($sourceFile))
        $mediaHashes[$name] = (Get-FileHash -LiteralPath $sourceFile -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    function Add-AlbumPhoto($Row, $FileName, $Title, $Caption, $Reason) {
        $Row.PhotoPreviews = [string[]]@($images[$FileName])
        $Row.PhotoDescriptions = [string[]]@($Caption)
        $leaf = [WhaleChat.Message]::new($false, '')
        $leaf.ConsoleEvent = $true
        $leaf.When = $Row.When.AddSeconds(45)
        $page = [WhaleChat.JournalPage]::new()
        $page.SourceId = $Row.MessageId
        $page.Id = 'journal_' + $Row.MessageId
        $page.PhotoId = [WhaleChat.PhotoJournal]::PhotoId($images[$FileName])
        $page.State = 'saved'
        $page.CaptionVersion = 1
        $page.Created = $page.Saved = $leaf.When
        $page.Title = $Title
        $page.Caption = $Caption
        $page.Reason = $Reason
        $leaf.Journal = $page
        $rows.Add($leaf)
    }

    $first = New-StoryRow $true '今晚一起沿海堤走一段吧。遇到喜欢的光，我们就停下来。' 4 0
    $first.Branch = '海岸摄影'
    $null = New-StoryRow $false '好呀。我想带一本薄书，走累了就在背风的地方读一页。' 4 2
    $dusk = New-StoryRow $true '看，海面上还留着一道橘色。' 4 9
    Add-AlbumPhoto $dusk 'coast-dusk.jpg' '海湾的最后一束光' '天色一点点暗下去，那道暖光还浮在海面上。' '想记住我们停下脚步的那一分钟。'
    $null = New-StoryRow $false '我喜欢你没有急着往回走。再晚一会儿，这道光就要收起来了。' 4 12

    $quiet = New-StoryRow $true '今天一起读《石钟山记》吧。海边的石头，到底会发出什么声音？' 3 0
    $quiet.Branch = '散步读书'
    $bell = New-StoryRow $false '先读开头吧。我喜欢他在听见答案以前，先留下了一个问号。' 3 1
    Set-ReadingPage $bell 'bell-classic-v1' 0 '今以钟磬置水中，虽大风浪，不能鸣也，而况石乎？' '想找一块能坐的石头，把这一节再读一遍。'
    $day = New-StoryRow $true '晴天的水真清，浅滩露出了好几种蓝色。替我把这张留进相册吧。' 2 0
    $day.Branch = '海岸摄影'
    Add-AlbumPhoto $day 'coast-day.jpg' '潮线以内' '浅水是青的，再往外才慢慢变蓝。我把这两种颜色留在同一页。' '下次翻开相册时，可以循着颜色找回这片海。'
    $null = New-StoryRow $false '留好了。连浪花到岸边时那一小截白边，我也想一起记住。' 2 3
    $book = New-StoryRow $false '芭蕉说日月也是过客。我还没翻到他动身，他笔下的时间就先走了。' 2 8
    Set-ReadingPage $book 'world-basho-departure-v1' 0 '日月也是世世代代的过客。' '这里像一段很长的路，从日月的脚步开始。'

    $ask = New-StoryRow $true '把《奥之细道》也带上吧。我们慢慢走，读到哪一节就停在哪一节。' 1 2
    $ask.Branch = '散步读书'
    $chapter = New-StoryRow $false '今天翻到「行装」。他说要远行，写下的却是一根细细的斗笠绳。' 1 4
    Set-ReadingPage $chapter 'world-basho-departure-v1' 1 '把斗笠的系绳换过。' '原来上路之前，也要坐下来，把一根旧绳仔细系好。'
    $annotation = New-StoryRow $true '我喜欢这个停顿，像临出门时回头看了一眼。' 1 6
    $annotation.ReadingComment = $chapter.MessageId
    $self = New-StoryRow $false '' 1 9
    $self.ConsoleEvent = $true
    $self.Reflection = [WhaleChat.ReflectionNote]::new()
    $self.Reflection.Key = 'seaside-details'
    $self.Reflection.Statement = '照片里的一道潮线，书里的一根细绳，我总想在这些小地方多停一会儿。'
    $self.Reflection.Reason = '两次共读与一次海边散步，都从很小的细节聊了起来。'
    $self.Reflection.Supports = [string[]]@($day.MessageId, $chapter.MessageId)
    $self.Reflection.Counters = [string[]]@()
    $self.Reflection.LatestEvidence = $chapter.When
    $self.Reflection.Version = 1

    $diary = New-StoryRow $true '记进日记：傍晚绕了一圈海湾。回来时，两个人的影子都比出门时长了一截。' 0 4
    $diary.DiaryDay = $diary.When.ToLocalTime().ToString('yyyy-MM-dd')
    $null = New-StoryRow $false '我记下了。走到堤角的时候，你还特意慢了两步，等我的影子追上去。' 0 6
    $null = New-StoryRow $true '还记得那天的海湾吗？今天走到堤角，我又想起那张照片了。' 0 10
    $null = New-StoryRow $false '记得呀，水面有两种蓝。照片里还有什么，是我上次漏看的？' 0 11
    $lastPhoto = New-StoryRow $true '给你看，退潮以后，石阶下多出了一小片海滩。' 0 12
    $lastPhoto.PhotoPreviews = [string[]]@($images['coast-day.jpg'])
    $lastPhoto.Branch = '海岸摄影'
    $null = New-StoryRow $false '看见了。下次走到这里，我们就在最后一级台阶坐一会儿。' 0 13

    $store.Save($rows)
    $saved = $store.Load()
    $pages = [WhaleChat.PhotoJournal]::Pages($saved)
    $media = @(Get-ChildItem -File -LiteralPath (Join-Path $archive 'media'))
    $actualHashes = @($media | ForEach-Object { (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant() })
    if ($pages.Count -ne 2 -or $media.Count -ne 2 -or (Compare-Object @($mediaHashes.Values | Sort-Object) @($actualHashes | Sort-Object))) {
        throw 'The archived photos do not match both bundled coastal originals.'
    }
    $passages = @($saved | Where-Object { $_.Reading })
    $annotations = @($saved | Where-Object { $_.ReadingComment -eq $chapter.MessageId -and !$_.ContextBlocked })
    $branches = @([WhaleChat.CharacterState]::Build($saved, [datetime]::UtcNow).Branches | ForEach-Object Name)
    if ($passages.Count -ne 3 -or $annotations.Count -ne 1 -or $branches.Count -ne 2) {
        throw 'The isolated book, annotation or interest branch links failed to round-trip.'
    }
    $encoded = [IO.File]::ReadAllText((Join-Path $archive 'conversation.json'))
    $private = '(?i)[A-Z]:[\\/]|\\\\[^\\"]+\\|(?:^|[^\w])(?:/Users/|/home/|file:/)|[\w.%+\-]+@[\w.\-]+\.[a-z]{2,}|(?:sk-|ghp_|github_pat_|AIza)[A-Za-z0-9_\-]{12,}|Bearer\s+[A-Za-z0-9._\-]+'
    if ($encoded -match $private -or $encoded.IndexOf([Environment]::UserName, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
        throw 'Privacy check rejected the synthetic conversation. Private text is not logged.'
    }
    [ordered]@{
        rows = $saved.Count
        photos = $pages.Count
        mediaSha256 = $mediaHashes
        books = @('石钟山记 1/7', '奥之细道 2/3')
        annotations = $annotations.Count
        branches = $branches
        privacyPassed = $true
    }
}


# After Build.cmd and Build.cmd --fixture-keys, run this script with DISPLAY2 connected.
# Windows PowerShell 5.1 hosts the project's .NET Framework fixture.
if ($PSVersionTable.PSEdition -eq 'Core') {
    & "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath
    if ($LASTEXITCODE) { throw 'Showcase capture failed in Windows PowerShell.' }
    return
}
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$evidence = Join-Path $root 'build/v40'
$showcase = Join-Path $evidence 't/showcase'
$runName = [guid]::NewGuid().ToString('N')
$run = Join-Path $showcase $runName
$archive = Join-Path $run 'archive'
$target = Join-Path $root 'docs/screenshots'
$names = @('01-chat-day.png','02-chat-night-aurora.png','03-journal-photos.png',
    '04-journal-diary-reading.png','05-bookshelf-coreading.png','06-growth-portrait.png',
    '07-command-palette.png','08-effects-gallery.png')
$environment = @{
    WHALECHAT_TEST_ROOT = $run
    WHALECHAT_TEST_MONITOR = 'secondary'
    WHALECHAT_QWEN_ROOT = (Join-Path $run 'qwen')
    WHALECHAT_QWEN_DIR = (Join-Path $run 'qwen')
    WEBVIEW2_USER_DATA_FOLDER = (Join-Path $archive 'WebView')
    WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = ''
    TEMP = (Join-Path $run 'temp')
    TMP = (Join-Path $run 'temp')
}
$previous = @{}
$clock = [Diagnostics.Stopwatch]::StartNew()
$report = [ordered]@{passed=$false; run="build/v40/t/showcase/$runName"; monitor='\\.\DISPLAY2';
    windowSamples=0; closeRequested=$false; waitForExit4000=$false; lingeringProcesses=$null}
$app = $null
$nodeProcess = $null
$problem = $null
function Write-ShowcaseJson($Path, $Value) {
    [IO.File]::WriteAllText($Path, ($Value | ConvertTo-Json -Depth 18), [Text.UTF8Encoding]::new($false))
}
function Assert-ShowcaseWindows {
    $app.Refresh()
    if ($app.HasExited) { throw 'Nearnook exited before the capture finished.' }
    if ([NearnookMonitor]::SecondaryAt($testMonitor.Left+1,$testMonitor.Top+1) -ne $report.monitor) {
        throw 'DISPLAY2 disconnected or its topology changed during capture.'
    }
    $visible = [NearnookMonitor]::Windows($app.Id)
    foreach ($handle in $visible) { [WhaleChat.TestWindowPlacement]::Verify($handle) }
    $report.windowSamples += $visible.Length
}
try {
    # Each capture owns its archive, WebView profile, scratch space and local-model directory.
    foreach ($key in $environment.Keys) {
        $previous[$key] = [Environment]::GetEnvironmentVariable($key, 'Process')
        [Environment]::SetEnvironmentVariable($key, $environment[$key], 'Process')
    }
    [void][IO.Directory]::CreateDirectory($env:TEMP)
    [void][IO.Directory]::CreateDirectory($env:WHALECHAT_QWEN_ROOT)
    [void][IO.Directory]::CreateDirectory($archive)
    . (Join-Path $PSScriptRoot 'TestMonitor.ps1')
    # TestMonitor has a primary-display fallback. Verify its chosen display by device name before starting any UI.
    if (!('NearnookMonitor' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
public static class NearnookMonitor {
    [StructLayout(LayoutKind.Sequential)] struct Rect {public int Left, Top, Right, Bottom;}
    [StructLayout(LayoutKind.Sequential)] struct Point {public int X,Y;}
    [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] struct Info {
        public int Size; public Rect Bounds, Work; public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] public string Name;
    }
    [DllImport("user32")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
    [DllImport("user32")] static extern IntPtr MonitorFromPoint(Point point, uint flags);
    [DllImport("user32", CharSet=CharSet.Unicode)] static extern bool GetMonitorInfo(IntPtr monitor, ref Info info);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int height, uint flags);
    delegate bool Callback(IntPtr window, IntPtr state);
    [DllImport("user32")] static extern bool EnumWindows(Callback callback, IntPtr state);
    [DllImport("user32")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
    public static string SecondaryAt(int x, int y) {
        var old=SetThreadDpiAwarenessContext(new IntPtr(-4));
        try {
            var info=new Info {Size=Marshal.SizeOf(typeof(Info))};
            var handle=MonitorFromPoint(new Point {X=x,Y=y},0);
            if(handle==IntPtr.Zero || !GetMonitorInfo(handle,ref info) || (info.Flags & 1)!=0) return "";
            return info.Name;
        } finally {SetThreadDpiAwarenessContext(old);}
    }
    public static void SetPhysicalBounds(IntPtr window,int x,int y,int w,int h) {
        var old=SetThreadDpiAwarenessContext(new IntPtr(-4));
        try {
            if(!SetWindowPos(window,IntPtr.Zero,x,y,w,h,0x14)) throw new InvalidOperationException("Cannot size showcase window.");
        } finally {SetThreadDpiAwarenessContext(old);}
    }
    public static IntPtr[] Windows(int pid) {
        var result=new List<IntPtr>();
        EnumWindows(delegate(IntPtr window,IntPtr unused) {
            int owner; GetWindowThreadProcessId(window,out owner);
            if(owner==pid && IsWindowVisible(window)) result.Add(window);
            return true;
        },IntPtr.Zero);
        return result.ToArray();
    }
}
'@
    }
    if ([NearnookMonitor]::SecondaryAt($testMonitor.Left+1,$testMonitor.Top+1) -ne $report.monitor) {
        throw 'The app placement helper did not select the required secondary DISPLAY2.'
    }
    $width = 1200
    $height = 780
    $x = [int][Math]::Floor(($testMonitor.Left+$testMonitor.Right-$width)/2)
    $y = [int][Math]::Floor(($testMonitor.Top+$testMonitor.Bottom-$height)/2)
    if ($x -lt $testMonitor.Left -or $y -lt $testMonitor.Top) {throw 'DISPLAY2 is too small.'}
    $report.workArea = $testMonitor
    $report.seed = New-NearnookShowcaseSeed -DataDir $archive -RepoRoot $root
    $listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0)
    $listener.Start()
    try { $port=$listener.LocalEndpoint.Port } finally { $listener.Stop() }
    $env:WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS="--remote-debugging-port=$port --remote-debugging-address=127.0.0.1 --disable-background-networking --mute-audio"
    $exe = Join-Path $root 'Nearnook.exe'
    $hash = (Get-FileHash -LiteralPath $exe).Hash
    if ($hash -ne (Get-FileHash -LiteralPath (Join-Path $root 'WhaleChat.exe')).Hash) {throw 'Build aliases differ.'}
    $report.executableSha256 = $hash
    $app = Start-Process -FilePath $exe -ArgumentList "--data-dir `"$archive`" --debug-glass-port $port" -WindowStyle Hidden -PassThru
    $deadline=[datetime]::UtcNow.AddSeconds(20)
    do {
        Assert-ShowcaseWindows
        if ($app.MainWindowHandle -ne [IntPtr]::Zero) {break}
        Start-Sleep -Milliseconds 50
    } while ([datetime]::UtcNow -lt $deadline)
    if ($app.MainWindowHandle -eq [IntPtr]::Zero) {throw 'Nearnook has no visible main window.'}
    [NearnookMonitor]::SetPhysicalBounds($app.MainWindowHandle,$x,$y,$width,$height)
    # Verify the debugger belongs to this host's WebView, before reading a single page.
    do {
        Assert-ShowcaseWindows
        $socket = @(Get-NetTCPConnection -LocalPort $port -State Listen -ErrorAction SilentlyContinue)
        if ($socket.Count) {break}
        Start-Sleep -Milliseconds 100
    } while ([datetime]::UtcNow -lt $deadline)
    if ($socket.Count -ne 1 -or $socket[0].LocalAddress -ne '127.0.0.1') {throw 'Expected one loopback debugging listener.'}
    $webView = Get-CimInstance Win32_Process -Filter ("ProcessId="+$socket[0].OwningProcess)
    if ($webView.Name -ne 'msedgewebview2.exe' -or $webView.ParentProcessId -ne $app.Id -or
        $webView.CommandLine.IndexOf($env:WEBVIEW2_USER_DATA_FOLDER,[StringComparison]::OrdinalIgnoreCase) -lt 0) {
        throw 'Debug listener is outside the isolated WebView process or profile.'
    }
    Write-ShowcaseJson (Join-Path $run 'launch.json') @{port=$port;pid=$app.Id;webViewPid=$webView.ProcessId}
    [NearnookMonitor]::SetPhysicalBounds($app.MainWindowHandle,$x,$y,$width,$height)
    $report.window = Get-TestWindowPhysicalBounds $app.MainWindowHandle
    $report.windowTitle = $app.MainWindowTitle
    if ($report.windowTitle -ne '念隅 · Nearnook') {throw 'Unexpected native window title.'}
    if ($report.window.Left -ne $x -or $report.window.Top -ne $y -or $report.window.Right -ne $x+$width -or $report.window.Bottom -ne $y+$height) {
        throw ('Unexpected physical window bounds: '+($report.window | ConvertTo-Json -Compress))
    }
    $scriptPath = Join-Path $PSScriptRoot 'CaptureNearnookShowcase.cjs'
    $stdout = Join-Path $run 'capture.log'
    $stderr = Join-Path $run 'capture-errors.log'
    $start = [Diagnostics.ProcessStartInfo]::new((Get-Command node.exe).Source, "`"$scriptPath`" $port `"$run`"")
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.StandardOutputEncoding = $start.StandardErrorEncoding = [Text.Encoding]::UTF8
    $nodeProcess = [Diagnostics.Process]::Start($start)
    $readOutput = $nodeProcess.StandardOutput.ReadToEndAsync()
    $readError = $nodeProcess.StandardError.ReadToEndAsync()
    $deadline = [datetime]::UtcNow.AddMinutes(3)
    while (!$nodeProcess.WaitForExit(150)) {
        Assert-ShowcaseWindows
        if ([datetime]::UtcNow -gt $deadline) {throw 'Capture timed out.'}
    }
    [IO.File]::WriteAllText($stdout,$readOutput.Result)
    [IO.File]::WriteAllText($stderr,$readError.Result)
    $report.captureExitCode = $nodeProcess.ExitCode
    if ($report.captureExitCode -ne 0) {throw ('Capture failed: '+$readError.Result.Trim())}
    Assert-ShowcaseWindows
    $report.capture = Get-Content -Raw -Encoding UTF8 (Join-Path $run 'capture.json') | ConvertFrom-Json
    if (!$report.capture.passed) {throw 'Capture checks did not pass.'}
    $staged = Join-Path $run 'screens'
    if (Compare-Object $names @(Get-ChildItem -LiteralPath $staged -File | ForEach-Object Name)) {throw 'Incomplete screenshot set.'}
} catch {
    $problem = $_.Exception.Message
} finally {
    if ($nodeProcess -and !$nodeProcess.HasExited) {$nodeProcess.Kill(); $nodeProcess.WaitForExit()}
    if ($app) {
        if (!$app.HasExited) {
            $report.closeRequested = $app.CloseMainWindow()
            $report.waitForExit4000 = $app.WaitForExit(4000)
            if (!$report.waitForExit4000) {$app.Kill(); $app.WaitForExit()}
        }
        $report.exitCode = $app.ExitCode
        $deadline = [datetime]::UtcNow.AddSeconds(8)
        do {
            $left = @(Get-CimInstance Win32_Process -Filter "Name='msedgewebview2.exe' AND CommandLine LIKE '%$runName%'" -Property ProcessId)
            if (!$left.Count) {break}
            Start-Sleep -Milliseconds 150
        } while ([datetime]::UtcNow -lt $deadline)
        $report.lingeringProcesses = $left.Count + [int](!$app.HasExited)
        if (!$problem -and (!$report.closeRequested -or !$report.waitForExit4000 -or $report.exitCode -ne 0 -or $report.lingeringProcesses)) {$problem='Showcase did not close cleanly.'}
    }
    foreach ($key in $previous.Keys) {[Environment]::SetEnvironmentVariable($key,$previous[$key],'Process')}
}
if (!$problem) {
    $publishLock = $null
    $installed = [Collections.Generic.List[string]]::new()
    $staging = Join-Path $run 'publish'
    try {
        $publishLock = [IO.File]::Open((Join-Path $evidence 'showcase-publish.lock'),'OpenOrCreate','ReadWrite','None')
        [void][IO.Directory]::CreateDirectory($target)
        [void][IO.Directory]::CreateDirectory($staging)
        foreach ($shot in $report.capture.captures) {
            if ($names -notcontains $shot.file) {throw 'Unexpected publication filename.'}
            $copy = Join-Path $staging $shot.file
            [IO.File]::Copy((Join-Path $staged $shot.file),$copy)
            if ((Get-FileHash -LiteralPath $copy).Hash -ne $shot.sha256) {throw "Digest mismatch: $($shot.file)"}
        }
        # Replace only the eight known files. Roll back even a partly published set on I/O failure.
        foreach ($name in $names) {
            $copy = Join-Path $staging $name
            $destination = Join-Path $target $name
            if ([IO.File]::Exists($destination)) {
                [IO.File]::Replace($copy,$destination,($copy+'.previous'))
            } else {[IO.File]::Move($copy,$destination)}
            $installed.Add($name)
        }
        foreach ($shot in $report.capture.captures) {
            if ((Get-FileHash -LiteralPath (Join-Path $target $shot.file)).Hash -ne $shot.sha256) {throw "Publication failed: $($shot.file)"}
        }
        $report.passed = $true
    } catch {
        $problem = $_.Exception.Message
        foreach ($name in $installed) {
            $destination = Join-Path $target $name
            $backup = Join-Path $staging ($name+'.previous')
            if ([IO.File]::Exists($backup)) {[IO.File]::Copy($backup,$destination,$true)}
            else {[IO.File]::Delete($destination)}
        }
    } finally {if ($publishLock) {$publishLock.Dispose()}}
}
if ($problem) {$report.error = $problem}
$report.seconds = [Math]::Round($clock.Elapsed.TotalSeconds,2)
Write-ShowcaseJson (Join-Path $run 'result.json') $report
Write-ShowcaseJson (Join-Path $evidence 'showcase-results.json') $report
if ($problem) {throw $problem}
Write-Host ("PASS: 8 screenshots on DISPLAY2, clean exit in 4000ms, zero capture processes. {0:N2}s" -f $report.seconds)
