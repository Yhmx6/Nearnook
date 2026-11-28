"""Publish the agreed learning plan into the existing PRD; no runtime changes."""
import json
import re
from pathlib import Path

root = Path(__file__).resolve().parent.parent
prd = root / "WhaleChat-PRD.html"
html = prd.read_text(encoding="utf-8-sig")
match = re.search(r'(<script id="project-data" type="application/json">)(.*?)(</script>)', html, re.S)
data = json.loads(match[2])
stages = [
    ("growth-foundation", "G1 身份分层与旧档预演", "稳定 AI 身份事实与深层伴侣设定，增加年龄、外貌描述、字段锁和成长版本。当前按男性用户设计。",
     "旧五字段原样可读；只读迁移前后原档哈希一致；重复迁移不重复；身份受保护字段零自动修改；保存失败和版本冲突保持旧状态。",
     "现有 PersonaCard 只有五项文本字段，尚无本规划的数据层。先做独立副本迁移、字段权限与原子版本写入，不开启自动学习。",
     "现有稳定 ID 与存储", "Character.cs、Chat.cs、CompanionSession.cs、IdentityLedger.cs；拟新增 CompanionProfile 与 LearningPolicy。",
     "AI 身份事实不可被角色卡覆盖；深层由用户基线和有限成长增量构成。年龄固定、外貌为描述或引用；家庭背景职业不进入本体基础。"),
    ("growth-roleplay", "G2 浅层角色与记忆隔离", "角色有自己的临时身份、语气、规则和独立会话；退出后恢复伴侣本体，明确知道正在扮演。",
     "剧情争吵不损害深层关系；剧情偏好不进入自身画像；剧情约定不生成现实提醒；退出后的旧响应不能提交；重开先暂停；戏外身份查询准确。",
     "先在全部记忆、摘要、检索、反思、目标和提醒入口安装作用域门禁，再开放最小进入／暂停／退出入口。",
     "依赖 G1", "ChatWindow、ModelApi、ConversationMemory、SemanticRecall、OwnTaste、ReflectionEngine、FollowUps、CompanionWishes、PhotoJournal、Agency；拟新增 ScopePolicy 与 RoleplaySession。",
     "首版仅一个活动角色，不嵌套。伴侣、扮演、戏外、未知四类归属；混合文本用片段级来源，拿不准时不学习。场景引擎仍暂缓。"),
    ("growth-semantics", "G3 语义判断与成长候选", "理解同义表达、否定、引用和情境；区分自己的偏爱、陪伴选择、任务需要与暂时拿不准。",
     "独立未见样本验证同义一致、情境变化和混合文本归属；无来源、格式错误、超时、越权或旧版本提议不改变深层；真实模型与模拟结果分开。",
     "模型只返回结构化提议；程序验证来源、范围和字段。摄影阅读开发，音乐旧保留题继续冻结。后台额外付费整理默认关闭。",
     "依赖 G1、G2", "现有模型请求、OwnTaste、ReflectionEngine；拟新增 LearningProposal 和候选校验器。",
     "戏外明确反馈才有机会进入深层候选。用户画像与自身画像分开；不把角色台词、模型自述和同一经历复述当成新证据。"),
    ("growth-revisions", "G4 缓慢成长与可追溯修订", "从独立、跨日且有情境的经历形成小幅成长，保存改变前后、支持反例和实际行为影响。",
     "同日刷屏不增长；无新事件不变化；累计幅度不越界；用户基线变更使旧候选重检；去重、失败、迟到响应、撤回和回滚均保持一致。",
     "实现 observing / eligible / trial / adopted 及暂缓、拒绝、撤回；基于现有活动进行小范围试行。先有版本和证据，再做最终可视化。",
     "依赖 G3", "会话调度、IdentityLedger、角色上下文与决策；拟新增 GrowthEngine、GrowthRevision。",
     "初始工程参数：至少 3 条独立经历、3 个自然日、2 种情境；每日最多一次整理与 2 个候选，同维度每 7 日最多生效一次。单次／七日／基线偏移上限分别 0.02／0.05／±0.15；不是人格测量分数。"),
    ("growth-practice", "G5 发展方向与自我练习", "从有依据的成长假设提出一个实际可做的小练习，执行后决定保留、修改或放弃。",
     "无需逐步指挥可完成一个已注册能力的小练习；没有执行器不报完成；成功不等于作品质量；打断不受惩罚；改变有效经历会合理改变下一步。",
     "复用 PersonalGoal 与 ActionExperience，限定一个主要方向和一个候选方向。先练习表达依据、澄清与择机分享，不自行修改代码或权限。",
     "依赖 G4", "Agency、DecisionLoop、CompanionSession、PhotoJournal；拟新增 DevelopmentDirection。",
     "完成、用户反馈、作品质量和能力成长分开记录。保留反例，允许继续原判断或放弃方向；未完成的实际目标可以跨重启续接。"),
    ("growth-visuals", "G6 成长历程与纠正界面", "提供伴侣设定、当前扮演、成长时间线和发展方向，与现有人格树连通。",
     "440／1060 宽度可用；键盘、空态、失败和长列表通过；每个节点可追到来源；手动设定与自主成长明确分开；撤回后界面与实际行为同步。",
     "沿用当前桌面视觉系统。可查看前后变化、条件、支持反例与行为影响，支持暂停成长、锁字段、排除经历和恢复版本。",
     "依赖 G1–G5 数据合同", "Near.xaml、NearWindow.cs、JournalView.cs；拟新增 GrowthView。",
     "呈现具体发展方向，不用无依据的成熟度百分比。恢复版本形成新修订并重算依赖，不删除真实事件，也不把回滚描述为过去没发生。"),
    ("growth-acceptance", "G7 综合回放与发布验收", "核验深浅层隔离、语义候选、慢成长、真实行动与桌面展示的完整链路，更新同一 PRD。",
     "原功能相关回归通过；受保护身份零越权、剧情零直接污染深层；遗忘不复活、重试不重复、变化有行为效果、失败不报喜；成本与未见样本如实记录。",
     "交付迁移、隔离集、未见语义集、受控日期回放、桌面截图和最终证据清单。真人评分继续暂缓，模拟七天不算真实七日体验。",
     "依赖 G1–G6", "tests 新专项与既有回归、docs 验收记录、WhaleChat-PRD.html；只有实际通过后把对应节点改为已验收。",
     "分三次交付：G1+G2 稳定本体和临时角色；G3+G4 有限慢成长；G5+G6+G7 自我练习和完整可视化。NPC、天气剧情、性别切换、声音外设仍后续。"),
]
nodes = [[sid, title, "todo", goal, gate, "2026-11-24：已规划，未开发。" + work, files] for sid, title, goal, gate, work, dep, files, note in stages]
phase = ["growth", "学习与成长 · 新规划", "当前优先路径：AI 身份事实 → 深层伴侣本体 → 浅层角色隔离 → 缓慢成长与自我练习。七阶段均待开发。", nodes]
if any(p[0] == "growth" for p in data["phases"]):
    data["phases"] = [phase if p[0] == "growth" else p for p in data["phases"]]
else:
    index = next(i for i, p in enumerate(data["phases"]) if p[0] == "life")
    data["phases"].insert(index, phase)
data["version"] = "0.25-planning"
data["date"] = "2026-11-24"
data["growthPlan"] = {
    "status": "planned-not-implemented", "runtimeBaseline": "0.24", "date": "2026-11-24",
    "document": "docs/Growth-Learning-Implementation-Plan.md",
    "decisions": ["始终明确自己是 AI", "深层是稳定伴侣本体，浅层是明确的角色扮演", "家庭背景与职业不作为深层基础", "受保护身份由用户设定，允许部分性格表现缓慢微调", "当前按男性用户设计，性别切换后续", "场景引擎与真人评分继续暂缓"],
    "details": {sid: {"effort": "新规划 " + title.split()[0] + " · 待开发", "depends": dep, "notes": [["实施边界", note], ["实施触点", files], ["执行细则", "字段、事务、作用域、成长节奏、成本和失败规则见 docs/Growth-Learning-Implementation-Plan.md；按阶段门槛验收，不以规划完成代替功能完成。"]]} for sid, title, goal, gate, work, dep, files, note in stages}
}
new_steps = [["growth", sid, title, gate, "P0" if i < 4 else "P1", "已规划 · 待开发", work, dep] for i, (sid, title, goal, gate, work, dep, files, note) in enumerate(stages)]
data["nextSteps"] = new_steps + [row for row in data["nextSteps"] if row[0] != "growth"]
for row in data["nextSteps"]:
    if row[1] == "scene-experience":
        row[7] = "先完成深浅层隔离与学习成长 G1–G7；场景引擎后续另行推进"
scene = data["lifePlan"]["details"]["scene-experience"]
scene["depends"] = "先完成学习成长 G1–G7，特别是角色作用域与深层记忆隔离"
if not any(n[0] == "2026-11-24 顺序调整" for n in scene["notes"]):
    scene["notes"].append(["2026-11-24 顺序调整", "先做稳定伴侣本体、浅层角色隔离、语义判断和慢成长。G2 临时角色会话不等于完整场景引擎；原天气、NPC、主支线与随机事件仍仅收录。"])
entry = ["2026-11-24", "0.25 规划：深层伴侣与浅层角色的学习成长", "依据用户确认重新规划七阶段：身份与旧档预演、角色隔离、语义候选、慢成长、自我练习、成长可视化、综合验收。移除家庭背景职业作为深层基础，保留 AI 身份事实与用户设定的伴侣年龄外貌性格；暂按男性用户设计。七阶段全部待开发，程序仍为 0.24 功能基线；场景引擎、性别切换及真人评分继续暂缓。完整手册见 docs/Growth-Learning-Implementation-Plan.md。", "growth-foundation"]
if not any(row[1] == entry[1] for row in data["log"]):
    data["log"].append(entry)
html = html[:match.start(2)] + "\n" + json.dumps(data, ensure_ascii=False, indent=2) + "\n" + html[match.end(2):]
html = html.replace("if(r && p[0]==='life'){\n   const detail=db.lifePlan.details[r[0]];", "if(r && (p[0]==='life' || p[0]==='growth')){\n   const detail=(p[0]==='growth'?db.growthPlan:db.lifePlan).details[r[0]];")
html = html.replace('阅读自主角色内核规划 ›</a></div><div class="stats">', '阅读自主角色内核规划 ›</a>　<a href="#roadmap/growth">学习与成长 · 新规划 ›</a></div><div class="stats">')
html = html.replace('稳定身份、自身喜恶、可中断活动和本地反思已有验收。当前优先完善角色目标与经历闭环，场景体验已收录待后续开发；真人评分继续暂缓，语音与设备尚未开始。', '当前优先规划学习与成长：先建立深层伴侣本体与浅层角色的隔离，再接语义判断、缓慢成长、自我练习和可视化。G1–G7 全部待开发；0.24 已验收能力继续保留，场景引擎、真人评分及性别切换暂缓。')
html = html.replace('照片手记与本地反思已有最小实现。当前已补上目标、判断与感受、选择、真实结果和后续学习的闭环；场景体验先收录、暂不开发。下面保留原八阶段及本轮新增节点，按实际验收边界继续推进。', '照片手记、反思与目标经历闭环已有最小实现。当前优先路径已调整为“学习与成长 · 新规划”的 G1–G7；下方保留原阶段与验收历史。场景体验先收录、暂不开发。')
prd.write_text(html, encoding="utf-8")
print("Updated PRD 0.25-planning: seven pending growth stages; runtime unchanged")
