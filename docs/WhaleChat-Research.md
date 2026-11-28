# 鲸鱼娘情感陪伴项目选型

2026-11-22 · WhaleChat 0.3 · Windows 独立聊天端

**做记忆优先看 MerZlin，做“她何时有话想说”优先看 B 站鲸鱼。** MerZlin 的中文召回器能脱离桌宠独立运行，本次已原样引入，作为后续 Qwen 语义检索的对照。B 站鲸鱼把经历、心情、想分享的话和实际发出的消息分别记录，适合指导角色主动性的下一步设计。

## 检索范围与排名

从 GitHub 仓库名、描述、README 检索“大肥鱼”“鲸鱼娘”“DeepSeek娘”“DeepSeek 娘”“dafeiyu”“DeepSeek Chan”“Whale Girl”等词，并从社区目录反查未把别名写进标题的项目。五组宽查询返回的名称去重后有 2,719 个候选，包含大量同名词。另用角色词与“聊天、陪伴、记忆”组合检索，并用 Star 门槛复查头部。随包索引收录 632 个取得 GitHub 仓库元数据的条目，按 API 的 stargazers_count 降序排列。宽查询与精筛及目录补查有重叠。这两个数字均不能当作陪伴成品数量。[候选索引](Project-Catalog.csv) · [社区目录](https://github.com/wytyKen/awesome-whale-girl)

主榜收录以这位角色进行对话、持续陪伴，或明确提供这个可互动角色的项目。比较单位是公开仓库；Coopanion 的数字涵盖其全部角色，移植版得票单列。皮肤、余额、编程进度动画、消息传输和通用模型支持另列。Star 是采集快照，公开搜索受平台收录和结果上限影响；Gitee、GitCode 等镜像的 Star 未并入。除下文标注的模块外，评估依据为公开源码和文档，本次没有安装五套上游产品进行长期实测。

| 排名 | 仓库 | Star | 关键能力 | 本次决定 |
|---:|---|---:|---|---|
| 1 | [PC2005-cloud/dsh-pet](https://github.com/PC2005-cloud/dsh-pet) | 6,614 | 助手和用户共享一份近期原话，显示端可以取有限轮数 | 兼容文本消息和成功响应字段，实际用于五轮上下文及导出 |
| 2 | [Pal-AI-Lab/Coopanion](https://github.com/Pal-AI-Lab/Coopanion) | 3,714 | 桌面交互、人格、记忆和模型分层，可选 DeepSeek Chan | 保持界面、角色与模型之间有独立接口 |
| 3 | [MerZlin/dsh-pet-indesktop](https://github.com/MerZlin/dsh-pet-indesktop) | 3,343 | 角色独立存档，手工记忆、后台提炼、中文关键词召回 | 直接引入 MIT 召回模块；桌面版先实现显式保存 |
| 4 | [Alterssss/dsh-bili-whale](https://github.com/Alterssss/dsh-bili-whale) | 1,107 | 从发生过的经历归纳记忆，积累分享欲，按条件主动开口 | 把有出处的“待说念头”纳入下一阶段验收 |
| 5 | [whyever77/dafeiyu-astrbot](https://github.com/whyever77/dafeiyu-astrbot) | 918 | 主动交流、未完成事项、分级回忆与遗忘 | 采用可追溯偏好；长期淡忘策略先留作对照 |

### 1 · PC2005-cloud/dsh-pet

最值得拿来用的是公开的近期对话契约。宿主对同一角色保存历史，前端打开窗口时只取最近若干轮。消息带说话者、正文和毫秒时间戳，这一层未来也适用于手机。WhaleChat 采用 `getChatMemory` 的文本成功响应形状，桌面可导出相同字段的 JSON；当前未运行上游 HTTP 服务。默认五轮约束的是消息条数，单条特别长时还需要模型接入阶段的 token 预算。仓库代码为 MIT，形象另有 CC BY-NC-SA 4.0 声明。本次沿用 WhaleChat 自有图标。[接口快照](https://github.com/PC2005-cloud/dsh-pet/blob/fb38ce620576f5ed3735a99536d2b1a4a9eb313f/openapi.yaml) · [代码与形象说明](https://github.com/PC2005-cloud/dsh-pet#license)

### 2 · Pal-AI-Lab/Coopanion

DeepSeek Chan 是可选角色，同一产品也能使用 Coo。Cortico 负责框架，桌面角色和外部能力作为 World 加入，面向用户的设置又区分 Persona、Memory 和 Model connections。便携实例各有独立的记忆与设置。借鉴到本项目，设备只上报发生了什么，角色决定是否回应，聊天窗口负责呈现；手机端接入时应延续同一个角色身份。现阶段引入完整 Electron 应用会同时引入另一套生命周期和存储。当前主工程 AGPL-3.0-or-later，Steamworks 有附加许可；Cortico 核心为 MIT，鲸鱼娘贴图另有声明。[框架与授权](https://github.com/Pal-AI-Lab/Coopanion#license) · [固定提交的子模块声明](https://github.com/Pal-AI-Lab/Coopanion/blob/0728785f0720fdbd9987f13be25bd9336923e4e4/.gitmodules)

### 3 · MerZlin/dsh-pet-indesktop

它从第一名移植发展而来，Chat 版加入了单独的提炼、检索与提示构建。用户可以手工固定事实，后台提炼把最近对话转换为增改忘候选。召回器区分用户资料、事实、经验和话题，用中文关键词、稀有度、条目新旧等因素排序。源码默认最多选三条，并单独限制文本长度，适合作为评估向量召回前的基线。风险是纯词面匹配会漏掉同义改述。WhaleChat 已将固定提交的纯 Python 模块与其 MIT LICENSE 原样收进源码包；只读适配器能直接检索 WhaleChat 的有效偏好并返回原话。桌面端日常使用无需 Python。[召回源码](https://github.com/MerZlin/dsh-pet-indesktop/blob/34d810b1eadd98d00e7cb9b3b51428a45b5bf03e/pet/chat/memory_recall.py) · [后台提炼](https://github.com/MerZlin/dsh-pet-indesktop/blob/34d810b1eadd98d00e7cb9b3b51428a45b5bf03e/pet/chat/memory_extract.py) · [上游许可](https://github.com/MerZlin/dsh-pet-indesktop/blob/34d810b1eadd98d00e7cb9b3b51428a45b5bf03e/LICENSE)

### 4 · Alterssss/dsh-bili-whale

这个项目最接近“她也有想聊的事”。角色有实际经历才形成记忆，心情与分享意愿决定是否形成草稿，发送与回执分别结算。公开日记和私有日记区分可见范围，检索只挑本场景可用的材料。对于 WhaleChat，第一种念头可以是“你上次说周五面试，想问问你考得怎么样”：前提是确有该条对话、约定时间已到、用户允许主动联系；窗口关闭或用户要求安静时可延后。此处是设计样例，当前版本不会自行发送这条消息。MIT 仓库的状态契约可直接供设计和验收使用；B 站账号、浏览和发布不是桌面私聊的运行前提。[长期状态契约](https://github.com/Alterssss/dsh-bili-whale/blob/f1847ff9e1eca4fc27edadd41847fb3d9e6ec668/LIFE-STATE-CONTRACT.md) · [角色行为](https://github.com/Alterssss/dsh-bili-whale)

### 5 · whyever77/dafeiyu-astrbot

这套组合将语音、视觉、心境、生活节律和长期记忆接到 AstrBot。对我们最有价值的是区分普通经历、用户明确表达的偏好、尚未完成的约定。其本地策略把普通经历在第七天转成概要，第六十天淡出默认回忆，仍能按来源找回。上游明确注明该策略默认关闭，真实长期召回效果待验证。这两个日期适合作为试验参数。WhaleChat 本次让用户指定的偏好有原话、有时间、可覆盖，也能从有效偏好中移除。主仓库 MIT；LivingMemory 等外部模块需要分别查看各自许可证。[记忆策略快照](https://github.com/whyever77/dafeiyu-astrbot/blob/64274354c4331591620a925b3df498725df4564f/deploy/bili_activity/MEMORY_POLICY_V01.md) · [依赖与运行状态](https://github.com/whyever77/dafeiyu-astrbot)

## 其他值得打开的仓库

| 项目 | Star | 用途 |
|---|---:|---|
| [Banan1cee/whale_girl](https://github.com/Banan1cee/whale_girl) | 897 | 微信陪聊，AGPL-3.0。人物卡写入时核对会话来源，可参考防止把不同用户的事实混用。[人物卡源码](https://github.com/Banan1cee/whale_girl/blob/d0d51a2d63dd43745ca5ee9b2678ac1de3104bf9/src/memory/personCard.js) |
| [aureth-labs/dsh-aurabot-qq](https://github.com/aureth-labs/dsh-aurabot-qq) | 716 | 观察同一角色如何在聊天、语音和记事之间延续表达。 |
| [Yuuyuko-uu/dsh-fish-memory](https://github.com/Yuuyuko-uu/dsh-fish-memory) | 544 | 单独研究会衰减的记忆与时间标记；代码授权需读项目条款。 |
| [Bai-Cute/big-blue-fish-desktop-pet](https://github.com/Bai-Cute/big-blue-fish-desktop-pet) | 383 | 内置本地小模型陪伴，可参考离线运行体验。 |
| [zbsdsb/dafeiyu-ai-vtuber](https://github.com/zbsdsb/dafeiyu-ai-vtuber) | 260 | 基于 Luna AI / AI-Vtuber 的主播定制版，主要可借鉴实时表演。 |
| [Elio896/dsh-familiar-memory](https://github.com/Elio896/dsh-familiar-memory) | 108 | 本地记忆层候选，可加入同一批中文跨天问题的对照。 |
| [Yihua666666/dafeiyu-phone](https://github.com/Yihua666666/dafeiyu-phone) | 83 | 在闲置 Android 手机上运行自主鲸鱼娘，与未来移动端目标直接相关。 |
| [Ornn8/chat-memory-benchmark](https://github.com/Ornn8/chat-memory-benchmark) | 49 | 含多个角色的聊天记忆评测，可借鉴对跨角色串记的检验。 |
| [duliangkuan/raise-an-ai](https://github.com/duliangkuan/raise-an-ai) | 44 | 自备模型、探索、日记和飞书交互，可与 B 站鲸鱼对照。 |
| [minedalang/dsh-dafeiyu-life](https://github.com/minedalang/dsh-dafeiyu-life) | 44 | 关注角色长期生活与关系演化，区分已交付能力和路线图。 |

**几个容易混入主榜的项目。** Codex-Dream-Skin 的 15,452 Star 主要来自换肤，7,422 Star 的余额挂件主要显示账户状态。3,681 Star 的 qq-bridge 提供消息传输和可定制角色，项目已归档。语音 AI 女友虽然与任务接近，但其自带角色是小雅。它们在候选表中有独立标注。[换肤](https://github.com/Fei-Away/Codex-Dream-Skin) · [余额挂件](https://github.com/MeteorNOX/DeepSeek-Balance-Whale-Widget) · [消息桥](https://github.com/Derpyu520/qq-bridge) · [语音 AI 女友](https://github.com/beiyege-01/dsh-voice-ai-girlfriend)

## 本次新增与使用方法

- 打开 WhaleChat，发“以后叫我小姜”，再发“你好”。问候会用新的称呼，重新打开窗口后仍有效。
- 发“记住：饮品=无糖乌龙”，后续用同一名称写入新值。发“回想：饮品”查看当前值、时间和原话；点窗口上方“偏好本”浏览条目。发“忘记：饮品”移除有效偏好。历史对话里的原消息继续保留。
- “偏好本”中的“导出最近 5 轮对话…”输出 `ok / rounds / messages`，每条消息是 `role / content / ts`。导出只在用户选定的位置生成文本快照。程序仍是离线模拟聊天，手机连接、后台主动发送和真实模型尚待开发。
- 开发者可在项目根目录使用 Python 3.10+ 运行以下只读检索，输出最多三项及原话。模块只读取当前生效的偏好。运行桌面程序不需要 Python。

```powershell
py -3 tools/recall.py "$env:LOCALAPPDATA\WhaleChat\conversation.json" "喜欢喝什么饮品"
```

## 后续架构与验收

| 次序 | 模块 | 如何落地和验收 |
|---:|---|---|
| 1 | 对话上下文 | 桌面近期五轮和可追溯偏好已可用。接模型时再加 token 上限、摘要和单条长消息处理，统计上下文长度与响应延迟。 |
| 2 | 学习、遗忘与画像 | 新事实先作为带来源的候选。按用户、角色自己、双方关系列三种归属。更正与删除须同步作用到摘要和索引；角色说“我爱喝茶”不能变成用户偏好。 |
| 3 | Qwen 检索评估 | 用同一批跨天原话、同义改述、无关问题和更正冲突对比本次词法基线与 Qwen Embedding，再试混合排序。看前 3 条命中率、误召回、过期值复现、输入 token 与延迟。Qwen 向量用于找证据，事实版本和遗忘由记忆存储管理。 |
| 4 | 主动念头 | 从真实共同经历产生一个候选话题，记录出处、最早可说时间、过期时间和是否得到回应。验证静默、重启、过期和重复投递。 |
| 5 | 手机与外设 | 角色服务持有会话和记忆；桌面、手机、外设消费同一份消息。复用现有文本字段，另补身份、事件 ID、配对和回执。 |

同期验证结果见 [可视化 PRD](../WhaleChat-PRD.html)。
