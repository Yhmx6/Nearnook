# WhaleChat

## 正式桌面入口

双击根目录的 `WhaleChat.exe` 或原快捷方式，进入 2026-11-25 第 25 版整窗切割玻璃界面。正式资源位于 `design/glass/`，以 .NET 8 WPF 与 WebView2 承载。网页通过 `src/UI/DesktopGlass.cs` 连接真实会话和工作台。

## 用户与核心任务

人与同一位鲸鱼娘长期相处。日常打开即继续聊天，在手记中找回照片、日记与阅读片段，在成长页查看变化依据。在线模型、本地模型和模拟对话分别显示真实状态。临时角色在独立的剧情作用域中交流。

## 第 25 版交互约定

保留整窗直线切割、透明悬浮输入栏、海岸列车和雾蓝流纹动态壁纸，以及更纱黑体与霞鹜文楷。右上角画框打开背景与光学调节。左下角控制台与原生 WPF 工作区共用玻璃底材，宽窗侧排、窄窗上排。控制台的「模型」分区管理接口协议、密钥和三态识图设置。

## 可选界面

- `WhaleChat.exe --companion-ui` 打开阶段 B 的五页鹅卵石界面，使用 `design/companion-ui/` 和 `src/UI/CompanionUiBridge.cs`。八位附加伙伴保留预览入口。该目录的 HTML 单独在浏览器打开时可查看示例。
- `WhaleChat.exe --classic` 打开原生工作台。`--api-settings` 直接打开原生模型设置。
- 三个桌面入口使用同一会话、证据账本和图片存储。成长速度、默认权限与来源撤回由 C# 业务层决定。

## 构建与存档

运行 `Build.cmd` 后可从根目录的 `WhaleChat.exe` 或原快捷方式启动。正式程序使用 .NET 8 Windows Desktop。项目以本地 SDK 和仓库内的 WebView2 组件构建。Windows PowerShell 5.1 的进程内回放使用同源编译的 `build/WhaleChat.PowerShell.dll`，合成密钥测试使用 `Build.cmd --fixture-keys` 生成的独立程序集。

会话存档由 `conversation.json` 和同目录的 `media/` 共同组成。备份、搬家或恢复时请复制整个存档目录。旧版内联照片可以直接查看，首次成功保存后写为内容哈希引用。照片手记、暂停许可和澄清仍通过原照片身份关联。
