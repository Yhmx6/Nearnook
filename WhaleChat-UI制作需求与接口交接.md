# WhaleChat 桌面 UI 制作需求与接口交接

2026-11-24 · Windows 桌面 · 本文供接手界面优化的设计与开发 agent 使用。项目根目录为 `D:\WhaleChat`。下列相对链接均从本文件出发。

## 2026-11-25 正式桌面入口

当前桌面程序通过 WebView2 加载 [玻璃界面](design/glass/index.html)。聊天、近况、手记、成长和控制台读取当前 Windows 用户的项目存档。控制台中的「完整工作台」可进入完整原生界面，管理、更正及模型配置继续调用原有命令。鲸鱼娘接入正式会话，其余八位保留角色预览。图片接入现有照片管线，文件和音乐在正式会话中显示为不可用。独立打开同一 HTML 可查看包含样例数据的设计稿。

桌面桥接见 [DesktopGlass.cs](DesktopGlass.cs) 与 [desktop.js](design/glass/desktop.js)，端到端验收见 [GlassDesktopSmoke.ps1](tests/GlassDesktopSmoke.ps1)。下方保留此前桌面布局和接口交接记录。

## 1. 目标与交付边界

用户已选定微信式桌面布局与明亮浅色。打开应用即可与同一位鲸鱼娘继续聊天；翻手记时能认出一起看过的照片；想了解她为什么改变时，能沿来源回到对应的经历。界面要服务一段持续的关系。联系人数量、在线指示、未读数、作品和成长进度均应有真实数据才显示。

| 用途 | 权威入口 | 如何使用 |
|---|---|---|
| 日常运行和功能验收 | [正式桌面程序](WhaleChat.exe)、[启动快捷方式](00-启动鲸鱼娘.lnk) | 实际收发、存档和动作回执在这里验证。[正式端宽窗](build/WhaleChat-UI-Desktop.png) · [正式端窄窗](build/WhaleChat-UI-Compact.png) |
| 比较视觉和交互节奏 | [明亮浅色交互样稿](鲸鱼娘·潮汐手记.html)、[桌面图](build/TideUi-Desktop.png)、[窄窗图](build/TideUi-Narrow.png) | 离线打开即可体验。刷新会重置演示内容；样稿回复、假日期及预置雪景均属于示例 |
| 追溯选择 | [竞品调研](聊天软件UI调研.html)、[产品 PRD](WhaleChat-PRD.html#roadmap/desktop/ui-redesign-concepts) | 微信作为结构参照；此前 A/B/C 三套是探索记录。当前选型以本文件与最新样稿为准 |

**本次正式端已接入**　左侧主导航、中栏真实会话与作品索引、右侧聊天、白色与嫩绿色气泡、窄窗记录入口、原话定位、按日打开真实阅读/日记记录，以及成长历程快捷入口。控制台仍承载完整管理功能。近况经名字打开，宽窗还可主动展开近况栏。

**后续视觉优化范围**　统一按钮和头像细节、列表选中态、来源高亮、照片动效、跨页焦点回程以及各子窗口的细部样式。HTML 中的平滑放大、底部详情面板、直接编辑一句成长判断是体验参照。正式端目前用 WPF 窗口或内嵌控制台显示详情，成长纠正应映射到已有命令与版本校验。调整界面时保留既有成长速度、默认开关、身份边界与本地数据协议。真人评分和场景体验继续暂缓。

## 2. 布局、视觉与尺寸

| 区域 | 制作要求 | 正式端规则 |
|---|---|---|
| 左侧导航 | 窄薄荷栏、线性图标配短中文标签、选中项有色块；当前聊天、手记、成长和控制台均可直达 | `NavRail/NavLinks`。手记打开现有本子窗口，成长打开角色区的“成长历程”。管理入口保留 |
| 中间列表 | 上方搜索，下方是真实会话、照片手记、日记与阅读短笺。标题与摘要区分字号。缩略图不改变照片顺序 | 客户区 ≥820 DIP 时在聊天页常驻，宽度取客户区的 22%，上限 245 DIP。进入控制台让出横向空间 |
| 对话区域 | 白色顶栏，姓名和身份可辨。用户气泡靠右，鲸鱼娘靠左。按日期分隔，发言人及时间可读；来源、回访和剧情有文字标记 | 正式窗默认 1050×720 DIP，最小 440×440。对话按每页 80 条逐步载入。宽度 ≥980 DIP 可打开近况栏 |
| 紧凑布局 | 一次聚焦列表或正文。返回时还看得到已写草稿，所选照片顺序一致 | <820 DIP 使用“记录／返回聊天”；<640 DIP 主导航移到顶部。HTML 的 740 CSS px 与原生 DIP 断点独立 |
| 输入与反馈 | 草稿留最大可用宽度；附件可移除。发送、等待、取消、失败重试以文字标明。输入框、按钮和列表有键盘焦点 | 复用现有输入和保存控件。Enter 发送、Shift+Enter 换行，中文输入法候选确认、长按重复键走原事件守卫 |

**视觉基准**　对话底 `#F5F8F3`，导航底 `#E3F3DF`，面板与她的气泡 `#FFFFFF`，用户气泡 `#B4ED91`，正文目标 `#20332C`，次级文字 `#566A5E`，边线 `#DCE6DC`，操作强调 `#167240`。原生已有文字资源与这些目标色有细微差异，下一轮可集中为 WPF 资源。中文使用 Microsoft YaHei UI；图标应提供可访问名称。建议正文 14–16 DIP、辅助文字至少 11 DIP。正文与气泡建议对比度 ≥4.5:1，检查选中、禁用、焦点和高缩放状态。照片作品展示完整画面，检索缩略图可以裁切。记忆星图是专用绘图区，其节点、边和选中态需要单独核对可读性。

**动效目标**　样稿中的附件托盘 170 ms、新消息 180 ms、详情展开 210 ms、缩略图放大 230 ms。发送只动新消息；打开作品从点中的那张图开始；定位来源后短时突出原话。跟随减少动态效果偏好，保留静态选中和文字状态。WPF 移植时先验证 `SystemParameters.ClientAreaAnimation` 及键盘操作；动画不得触发第二次发送、写入或学习。

## 3. 页面与交互合同

| 操作与输入 | 预期输出 | 边界与恢复 |
|---|---|---|
| 搜“远山”或一段原话，选择结果 | 中栏按关键词查标题、摘要或原话；聊天结果按消息 ID 定位，即使超出当前 80 条也能到达 | 无命中给空态。重复文案仍按各自 ID。中栏展示伴侣范围的可用原话，排除管理事件、封锁和移除记录。原有 Ctrl+F 是聊天正文筛选，入口和语义有区别 |
| 带两张照片、半句草稿切换控制台再返回 | 保留文字、两张预览、识图顺序和阅读位置 | 附件限制一至两张 JPEG/PNG。无法读取时保留当前可用输入。正在请求时使用“取消请求”，重试遵循现有保存回执 |
| 点击已入册照片或某日阅读短笺 | 照片按作品 ID 打开题注、原图来源和理由；短笺按本地日期打开日记 | 展示可用来源，撤回、暂停和省略沿用业务投影过滤。区分撤回照片的使用与仅从日记移除一段。点击跳转时复核记录是否仍有效 |
| 点鲸鱼娘名字、进入成长 | 名字打开只读近况；“成长”进入人格卡与成长管理中的历程页，可看证据和允许的纠正操作 | 明确区分“她自己”“她眼中的你”“双方关系”，区分深层伴侣身份与临时扮演。写操作走命令及修订检查；版本冲突保留输入并提示刷新 |
| 设置模型、回访或记忆 | 控制台分区呈现真实配置、当前约定、记忆详情、来源与操作结果 | API Key 用 PasswordBox，切离设置清空界面输入。连接测试、取消、离线本地与真实在线分别显示；无回执时不能显示操作已完成 |
| 正在打字、检索、浏览紧凑列表 | 页面切换仅改变展示；调度收到输入占用或查找状态 | 重复打开页面、缩放、刷新列表不产生新经历、回复、成长证据或主动回访 |

## 4. 源码与功能接口

桌面采用 C#、.NET Framework、WPF。XAML 是编入程序集的资源，启动时由 `XamlReader.Load` 载入。界面通过 `FindName` 和事件连接，没有面向原型的 HTTP 服务。新增 partial 文件需加入 [Build.cmd](Build.cmd) 的编译文件列表。除非同步修改所有调用与回归脚本，保留既有命名控件与控件类型。

| 区域与入口 | 实际接口与输入 | 数据、结果与约束 |
|---|---|---|
| [主窗口](Window.xaml)、[聊天控制器](ChatWindow.cs) | `ChatNav`、`Draft`、`Send`、`CancelRequest`、`AttachPhotos`；`Submit(string pickedPhoto=null, string pendingPhotoRequest=null)`、`UpdateEditor()` | 提交当前草稿与有序图片；澄清选择附带目标图片键及原请求 ID。请求在途、写盘待重试、取消和可读性由控制器管理 |
| [桌面索引](DesktopIndex.cs) | `IndexQuery.TextChanged`、`RefreshDesktopIndex(bool)`、`LocateIndexMessage(string id)`、`UpdateIndexLayout()` | 从会话及本子投影读数据，只改变视图。最近照片最多 12 项、日记日期最多 12 项、原话命中最多 40 项。完整档案通过本子和原有记录查找进入 |
| [会话](CompanionSession.cs)、[持久化](Chat.cs) | `Snapshot()`、`ReadProfile()`、`CommitExchange(...)`、`Tick(DateTime, AttentionSnapshot)`、`Interrupt(string,DateTime)` | 业务层拥有消息、修订、模型回执和定时调度。稳定标识包括 `MessageId`、`Revision`、`ContextSources`。UI 只调用既有行为，从成功提交后的状态渲染 |
| [照片处理](PhotoAttachments.cs)、[指代](PhotoReference.cs) | `Read(string[] paths)` 返回预览，`ForVision(string[] paths)` 生成当次请求图，`Show(...)` 渲染预览 | 两组数组同序。不能用文件名、列表位置或对话中“第一张”的自然语言替代稳定引用。区分图片展示、识图、用户允许点评三种状态 |
| [本子投影](PersonalBooks.cs)、[本子窗口](BooksView.cs)、[作品](JournalView.cs) | `session.OpenBooks()`、`BooksChangedAt`；`BooksView.Open(owner,session,diary,selectedDay=null)`；`JournalView.Open(owner,session,id)`、`ReadJournal(id)` | 入册对象用 `AlbumLeaf.Key`；照片源用 `Journal.SourceId + PhotoIndex`；日记定位用 `DiaryPassage.Day`。本子窗口复用已有实例。读书、照片、用户托记共用既有来源投影，不另建 UI 存储 |
| [角色与近况](NearWindow.cs)、[成长](GrowthView.cs)、[历程](GrowthTimeline.cs) | `CharacterName → OpenNear()/ShowOverview()`；`GrowthNav → ShowRoleDesk() → TimelineTab`；`CorrectGrowth(command,target,expectedProfile)` | 近况只读；可修改的项目在角色区。来源目标和预期人格卡修订由业务层验证；纠正产生可追溯事件。演示页的文本编辑框不能作为正式存储接口 |
| [控制台](ControlDesk.cs)、[星图](MemorySky.cs) | `SwitchDesk(page)`，`MemoryPanel/RolePage/BehaviorPage/SkyPage/ApiPanel`；`EditRecord(bool forget)`、`LocateRecord()` | 记忆详情的“查看上下文”在控制台展示片段；中栏的“定位原话”回到聊天，两者用途不同。忘记走确认，安静模式与约定沿用现有写入流程 |
| [模型](ModelApi.cs)、[本机检索](LocalQwen.cs) | `OpenApiSettings()`、`ApplyApi()`、`TestApi()`、`IChatApi` | UI 呈现真实配置／连接及本轮输出。样稿发送使用固定演示回复，只可用于交互评审 |

## 5. 优化顺序与验收

1. **先截图对照。** 用隔离数据分别打开 440 和 1060 DIP 宽窗，记录主聊、检索无结果、带草稿与照片、成长详情、控制台。与 HTML 对照时标出视觉与行为差异。真实用户存档、密钥和对话不用作设计素材。
2. **先改呈现，再接事件。** 先统一画刷、头像、间距、列表及键盘焦点，再处理照片展开和面板过渡。优先复用命名控件、同一会话和现有命令。历史草稿、输入法状态、照片序列和滚动位置须经过原入口回放。
3. **用反例做验收。** 两条原话相同但 ID 不同；跨批两张相似照片，仅一张暂停；来源撤回时详情仍打开；输入中从宽窗改为窄窗；双击发送、取消后晚到回复、保存失败再试；资料为空或旧档缺日期。逐项核对显示、写入次数、重开结果和对另一条记录的影响。
4. **交付证据。** 提交变更文件清单，宽／窄截图，构建产物和测试结果。对于只在样稿验证、只在 fixture 验证及正式端已验证的项目分别标注。在 [PRD](WhaleChat-PRD.html) 延用节点 `ui-redesign-concepts` 记录进度与下一步。

### 可重复运行的检查

在 `D:\WhaleChat` 下执行。源文件会嵌入二进制，编辑 XAML 后要重新构建。隔离启动示例使用新目录，便于检查新用户空态。

```powershell
.\Build.cmd
.\Build.cmd --fixture-keys
$uiTrialDir = Join-Path $env:TEMP ('WhaleChat-UI-' + [guid]::NewGuid())
.\WhaleChat.exe --data-dir $uiTrialDir
```

| 检查 | 运行方式与依据 |
|---|---|
| 正式窗口与桌面导航 | 用 Windows PowerShell 5.1 的 `-STA`、`-NoProfile`、`-ExecutionPolicy Bypass -File` 分别运行 [WindowSmoke.ps1](tests/WindowSmoke.ps1) 和 [DesktopNavigationLayout.ps1](tests/DesktopNavigationLayout.ps1)。后者传 `-Tag WeChatUI`；覆盖宽窄、缩放、索引、草稿和来源。最近一次结果见 [导航报告](build/DesktopNavigation-WeChatUI.json) |
| 控制台、相册日记、照片指代 | 同法运行 [ControlDesk.ps1](tests/ControlDesk.ps1)、[PersonalBooks.ps1](tests/PersonalBooks.ps1)（可传 `-Report UI-PersonalBooks.json`）、[PhotoReferenceDesktop.ps1](tests/PhotoReferenceDesktop.ps1)（可传 `-Report UI-PhotoReference.json`）。后两者使用现有实景样本或固定回放数据 |
| 成长与纠正 | 构建 fixture 后运行 [G6Desktop.ps1](tests/G6Desktop.ps1)。包含纠正、来源、旧修订和失败恢复；fixture 证据与正式二进制验收单列 |
| HTML 样稿 | `node build/TideUiCheck.cjs`，检查离线页、宽窄、照片定位、搜索、焦点、减少动效。结果在 [原型报告](build/TideUiChecks.json) |

**本次验证口径**　正式导航 49 项，正式窗口冒烟 79 项，控制台 22 项，相册日记 26 项，照片指代桌面回放 102 项，成长 fixture 34 项，HTML 样稿 36 项。数字是各脚本自己的检查点；其中存在覆盖重叠。真人评分、跨设备同步和在线模型质量不在本次 UI 验收范围。
