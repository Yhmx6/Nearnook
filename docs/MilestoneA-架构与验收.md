# 阶段 A：接口协议、对话学习与跨周日常记忆

日期：2026-11-28。正式目录：`D:\WhaleChat`。发布标记：`0.57-milestone-a`。

## 目标与实现边界

用户的三个体验目标：换服务商后仍能发图和读取思考输出；一句话里的独立偏好或重要事件不因前面的停聊回复而漏记；日常事项过了七天仍能接续，并尊重更正后的归属。

本轮复用 .NET Framework / WPF / WebView2、现有 JSON 存档、来源账本及本地 Qwen 接口，没有引入新依赖。成长速度、默认开关、ScopePolicy 的规则未改。真人评分、场景体验和 .NET 8 迁移不在本阶段内。

## 一次输入怎样运行

1. `ChatWindow.Submit` 创建本轮 `ModelSettings.NewTurn()` 副本。协议、密钥与用户开关保留；图片、检索结果、成长指令及已发送来源不从上一轮继承。
2. 现有模块判定控制命令、照片指代、停聊、日常事项等。控制、删除、更正及指代不清继续返回确定性答复。
3. 日常事项的直接 `update/finish` 在线回复由 `EverydayReply` 接收 earlier、current、action 三项事实，再请求短回复。离线仍使用原确定性回复。模型可说自然的 1～3 句，不再套四种句式。
4. 回复非空、长度不超过 180 字、具有事实实词锚点，且不把未完成说成完成。虚构代用户购物等现实动作也会被拒绝。保留旧 JSON 采样兼容，但若它附带 before/now 引文，必须核对原文及否定前缀。失败、超时或未通过护栏均使用原本的本地事实回复。
5. `TurnPipeline.Observe` 独立于回复来源运行。现实用户输入中的安全子句继续进入关系、心愿、偏好和里程碑观察；显式记忆控制、隐私限制、停聊子句及角色演绎被排除。转述、假设不会因为切句而变为已发生事件。最终仍通过原会话提交、版本检查与来源记录落盘。

这不是通用语义判真器：锚点与极性检查是保守的本地护栏，不能证明任意模型输出绝无事实错误。慢读和心愿的所有本地回复也没有在本轮统一改成模型润色。

## 三种接口与设置

`ModelProtocol.cs` 只将已完成作用域与来源过滤的统一消息转成服务商格式，不重新挑选记忆。

| 设置 | 行为 |
| --- | --- |
| `Protocol=auto` | Anthropic 官方域名或 `/messages` 路径用 Claude 原生；Google 原生域名且路径不含 `/openai` 用 Gemini；其余用 OpenAI 兼容格式。也可手动指定。 |
| `VisionEnabled=null` | 根据模型 ID 推断图片能力；旧配置缺省沿用该规则。 |
| `VisionEnabled=true/false` | 覆盖推断，适用于自定义模型名或网关。API 界面三态开关中的横线表示自动。 |
| 思考开关 | 与图片能力解耦。服务商、模型是否实际提供可见思考输出仍取决于它自己的能力。 |

OpenAI 兼容协议使用 Bearer、`image_url`、`/chat/completions`，官方 OpenAI 根地址补 `/v1`，DeepSeek 根地址保持原路径。只有 DeepSeek 官方域名携带专有 thinking 字段；兼容网关不携带该字段。Gemini 使用 `x-goog-api-key`、`systemInstruction`、`contents`、`inlineData`；Claude 使用 `x-api-key`、`anthropic-version: 2023-06-01`、顶层 system、图片 source，并合并连续同角色消息。

普通响应和 SSE 均支持三种协议。思考增量与正文分开；流中错误、截断或缺失结束事件不提交残缺回答。JSON 格式参数被 400/422 明确拒绝时仅去掉该参数重试一次；Claude 以提示词约定 JSON，不发送不兼容的 response_format。读取响应受取消、超时与大小限制。

模型名推断不代表该模型已在真实云端逐一验收。API 设置中仍需填写用户自己的服务地址、模型和密钥；未知网关可手动指定协议和视觉能力。

## 跨周归档怎样避免记串

`EverydayArchive` 在跨日整理及账本提交准备时，用有效来源重建 `EverydayHistory`。仅当事项开始及最后一次相关更新都早于当地日期的 `now - 6` 日时首次归档。已有归档则随后续确认的进展同步。

- 原聊天行保持原状；新增隐藏的派生 long 记忆行，记录起始原话、最新确认进展和发生日期。
- MemoryId 由事项根消息 ID 决定；内容、来源或日期改变时创建新修订，旧归档退出召回。重复整理保持 ID 和修订不变。
- `reassign` 先还原旧对象的有效进展，再将被移走的进展归到新对象；`correct` 使用更正后的状态。来源引用继续交给 IdentityLedger 校验，SupersededEverydayRows 仍遮蔽旧值。
- 遗忘归档会同时撤回原事项根来源；删除标记阻止再次自动归档。撤回某条进展时，不再从该进展派生旧摘要。
- 日常本地续聊能从有效归档展开必要的来源链；在线上下文能注入同一份 long 摘要。本地 Qwen 索引同时覆盖 long 与 permanent，并过滤已撤回及已被替代的来源。

七日近期窗口和既有长期记忆生命周期仍存在；本轮消除的是符合日常事项条件的第八天断层，不承诺把所有聊天永久保存。没有可靠指代时仍先追问。

## 推演与实际验收

正常场景：第 1 天提到台灯和抽屉，第 2 天报告换毛毡后指出对象其实是抽屉，第 12 天重开询问。预期为“台灯仍是擦净凹槽，抽屉才是换毛毡”；实际回放通过。门票另一组用 correct 更正收纳位置，随后跨周继续更新，MemoryId 不变、修订增加。

反例：删除天文馆门票归档后再问“之前天文馆那叠门票放哪了”。预期不能复活旧收纳位置，也不能拿植物园那叠冒充。实际回放通过。修复过程中发现的新问题与旧用例回归一起保留：复合句转述不能伪造里程碑、合唱班描述不能被过严名称匹配误拒、未完成进展不能被模型祝贺为完工。

证据目录：`build/milestone-a/`。

- 首测：`MilestoneA-Baseline.json`，旧版 0.56 的初版 18 项探针为 4/18；文件保留不覆盖。后续扩充了用例，不能把它表述成与现有 68 项同卷比较。
- 专项：`MilestoneA-Acceptance.json`，68/68。含三协议头、端点、图片体、普通响应、思考 SSE、断流、JSON 降级、旧配置、实际设置界面、复合句学习、Day 12 改归属及更正、在线归档上下文、撤回、重复整理、永久记忆向量接口和自然措辞。
- 回归：`Regression.json` 与各脚本同名 `.log`。479 项断言通过，另有 9 步调度回放。包括相似日常 132、自然措辞 42、身份与定向遗忘 27、偏好 10、混合意图 16、思考流 10，以及阅读、日记、跨窗、改口等回归。
- 构建：`Build.log`，Build.cmd 零警告、零错误。`Release.json` 记录候选及正式程序哈希。
- 所有输入、模型响应、图片请求字节和日期均为隔离夹具。没有调用真实云端账户，没有读写用户真实存档。模拟 Day 12 不等于真人连续十二天体验；向量接口桩也不等于真实 Qwen 语义质量评测。

复跑主要验收（Windows PowerShell 5.1，STA）：

```powershell
cmd /c Build.cmd build\milestone-a\WhaleChat.exe
powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File tests\MilestoneA-Acceptance.ps1
```

旧 `EverydayVoice.ps1` 更新了两类与新要求冲突的预期：证据新增 action；不可信措辞整段回退原事实回复，不再保留首句或拼接两个引文。旧负例没有删除，虚构动作、否定引文、错误引文、故障和取消仍须通过。

## 采用的公开协议依据

- [OpenAI Chat Completions](https://developers.openai.com/api/reference/resources/chat/subresources/completions/methods/create)：统一消息及 OpenAI 兼容端点。
- [Gemini generateContent](https://ai.google.dev/api/generate-content)：原生 contents、系统说明、图片及流接口。
- [Gemini 思考输出](https://ai.google.dev/gemini-api/docs/thinking)：thought 标记与思考摘要。
- [Claude Messages](https://platform.claude.com/docs/en/api/messages) 与 [流式事件](https://platform.claude.com/docs/en/build-with-claude/streaming)：原生认证、内容块和增量事件。版本头按本次任务固定为 2023-06-01。

本轮借用协议规范，自行实现小型转换层，没有复制第三方代码或增加依赖。后续应在用户选择的真实服务商上用合成输入另做连接、图片与自然度采样；真人评分仍暂缓。
