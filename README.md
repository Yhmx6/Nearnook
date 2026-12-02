# 念隅 · Nearnook

> 一座停靠在 Windows 桌面上的私有海色玻璃陪伴空间——和 **DeepSeek娘** 长期对话、共读书籍、写手写日记、收藏风景照片，并沉淀属于彼此的本地长期记忆。

![念隅 · Nearnook 主对话 · 晴海昼景](docs/screenshots/01-chat-day.png)

---

## 核心特性

- **本机优先与隐私可控**：所有对话、记忆、照片手记、日记、书架进度与模型配置均保存在本地目录（默认 `%LOCALAPPDATA%\WhaleChat`，升级更名后完整兼容旧存档），支持接入 DeepSeek 等 OpenAI 兼容接口或本地模型。
- **海岸四时玻璃界面与光学动效**：
  - 晨雾、晴海、暮色、星潮四时海岸实景与深浅自适应毛玻璃层。
  - **WebGL2 液珠引力融合**：发送消息时在输入框顶边呈现「靠近微拉扯 → 细腰水桥 → 拱形半融 → 平滑潮纹平复」四步真实 `2D SDF` 液态折射融合。
  - **全界面雨滴毛细波纹**：点击按钮或切换界面时，通过 SVG `<feDisplacementMap>` 在全窗口顶层扩散 6 圈细腻的雨滴折射波纹，支持系统「减少动态效果」一键静默。
  - **1.36× 液态凸透镜分段条**：支持点击、拖拽与悬停滚轮丝滑切换。
- **潮汐手记（照片 · 日记与阅读 · 她的书架）**：
  - 自动/手动入册照片手记，支持原图灯箱查看与「定位原话」。
  - 娟秀中英手写体呈现日记短笺、共读摘录与你的批注。
  - 内置书架与共读进度追踪，随时在对话中延续书页话题。
- **成长历程与记忆星图**：记录跨日成长、兴趣枝条、自省手记与「她的设定」，并提供 3D 记忆星图与每条记录的原话溯源。
- **流光速览（`Ctrl+K`）与动效展板**：全局命令面板一键跳转任意对话、书目、照片、日记或时段声景；内置可交互《灵动光学与物理动效展板》（也可通过 `Open-EffectsGallery.cmd` 独立打开）。
- **轻量单实例与局域网双端接续**：关闭主窗口即彻底退出无后台残留，重复打开自动还原置顶；可选开启本机/局域网配对页面在手机端继续对话。

---

## 功能一览（全部采用模拟对话与内置风景素材）

### 日夜海岸玻璃对话
| 晴海昼景 | 星潮夜色与极光玻璃 |
| :---: | :---: |
| ![晴海昼景](docs/screenshots/01-chat-day.png) | ![星潮夜色](docs/screenshots/02-chat-night-aurora.png) |

### 潮汐手记：照片 · 日记与阅读 · 她的书架
| 照片手记 | 日记与共读批注 |
| :---: | :---: |
| ![照片手记](docs/screenshots/03-journal-photos.png) | ![日记与阅读](docs/screenshots/04-journal-diary-reading.png) |

| 她的书架与共读进度 | 成长历程与人格卡 |
| :---: | :---: |
| ![她的书架](docs/screenshots/05-bookshelf-coreading.png) | ![成长历程](docs/screenshots/06-growth-portrait.png) |

### 流光速览（`Ctrl+K`）与灵动动效展板
| 流光速览全局命令面板 | 灵动光学与物理动效展板 |
| :---: | :---: |
| ![流光速览](docs/screenshots/07-command-palette.png) | ![灵动动效展板](docs/screenshots/08-effects-gallery.png) |

---

## 环境要求与构建运行

- **系统**：Windows 10 / 11（需已安装 Microsoft Edge WebView2 Runtime）
- **工具链**：.NET 8 SDK

```powershell
# 在仓库根目录编译（自动生成 Nearnook.exe 与兼容入口 WhaleChat.exe）
.\Build.cmd

# 启动桌面端
.\Nearnook.exe

# 使用独立隔离存档目录启动（不影响默认存档）
.\Nearnook.exe --data-dir .\my-sandbox-archive

# 独立打开灵动光学与物理动效展板
.\Open-EffectsGallery.cmd
```

---

## 项目结构

```text
├── src/                # C# / WPF 主程序、WebView2 桥接、记忆与陪伴核心引擎
├── design/glass/       # 桌面玻璃前端、WebGL2 液珠融合、全界面折射涟漪与动效展板
├── docs/screenshots/   # 模拟数据生成的各功能展示截图
├── tests/              # 自动化回归测试、冻结完整性校验与展示图重拍脚本
├── Build.cmd           # 一键构建脚本
└── Open-EffectsGallery.cmd
```
