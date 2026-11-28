"""Update the existing PRD data without replacing node identities or historical logs."""
import json
import re
import sys
from pathlib import Path

root = Path(__file__).resolve().parent.parent
path = root / "WhaleChat-PRD.html"
text = path.read_text(encoding="utf-8-sig")
pattern = r'(<script id="project-data" type="application/json">)(.*?)(</script>)'
match = re.search(pattern, text, re.S)
data = json.loads(match[2])
accepted = "--accept" in sys.argv
report = json.loads((root / "build/Agency-Acceptance.json").read_text(encoding="utf-8-sig")) if accepted else None
data["version"] = "0.24" if accepted else "0.24-dev"
data["date"] = "2026-11-23"
entries = [
    ["life", "agency-loop", "在乎、判断、行动与经历的闭环", "有来源的目标在行动前形成判断；实际结果改变情绪与下一次选择；打断不算失败，撤回依据后相关影响退出。", "P0", "开发中 · 等待验收", "优先完善现有照片手记的目标、评价、执行结果与后续学习；场景体验先收录，暂不开发。", "复用 01–05 的身份、选择、调度、作品及反思基础"],
    ["life", "scene-experience", "共同场景体验", "世界结果一致，双方拥有选择权；NPC 不全知；场景经历与现实事实分开，重玩不重复学习。", "P2", "已收录 · 暂不开发", "保留时间、地点、天气、主支线、NPC、条件随机事件、自由对话与协商方案。首个候选是《雨港的最后一本画册》，本轮不实现。", "待角色内核闭环验收后另行推进"],
]
for row in entries:
    if row[1] == "agency-loop" and accepted:
        row[5] = "最小闭环已验收 · " + str(int(report["passed"])) + " 项检查通过"
        row[6] = "照片手记已接入目标、评价、真实结果与后续学习；支持失败暂缓、用户打断、跨重启与来源撤回。开放语义、非模板创作及真实多日质量仍未验收。场景体验保持待开发。"
    if not any(item[1] == row[1] for item in data["nextSteps"]):
        data["nextSteps"].append(row)
    else:
        data["nextSteps"] = [row if item[1] == row[1] else item for item in data["nextSteps"]]
phase = next(p for p in data["phases"] if p[0] == "life")
for row in entries:
    node = [row[1], row[2], "done" if accepted and row[1] == "agency-loop" else "doing" if row[1] == "agency-loop" else "todo", row[3], row[3], row[5], row[6]]
    if not any(n[0] == node[0] for n in phase[3]):
        phase[3].append(node)
    else:
        phase[3] = [node if n[0] == node[0] else n for n in phase[3]]
details = data["lifePlan"]["details"]
details["agency-loop"] = {"effort": "本轮优先实现", "depends": "复用 01–05", "notes": [
    ["范围", "PersonalGoal 保存动机、目标、来源、判断与下一步；ActionExperience 只接收真实执行结果，影响有范围和期限的执行把握及功能性情绪。先以照片手记跑通，不宣称开放式自主思想或主观体验。"],
    ["行为验收", "只改变过去行动结果，比较相同候选的下一次选择；连续失败延长等待；中断不降低把握；作品、目标完成与成功经历原子提交；撤回来源同步撤回目标、经验及依赖回复。"],
    ["状态", "代码已接入，正在专项与桌面回归；以最终实际验收结果更新。"]]}
details["scene-experience"] = {"effort": "后续候选，当前不开发", "depends": "先完成 agency-loop", "notes": [
    ["用户决定", "2026-11-23：先做在乎→判断与感受→选择→结果→影响以后的闭环，场景体验先收录、之后再做。"],
    ["场景组成", "预设时间、地点、天气；主线与可放弃支线；有独立知识和目标的 NPC；满足条件、控制频率的随机事件。双方通过按钮与自由对话协商，用户掌握自己的行动，鲸鱼娘保有自己的意见。"],
    ["世界与记忆", "世界规则验证结果，角色和 NPC 只读各自可见信息；场景经历标记来源和分支，重玩不加权，不混入现实身份或现实经历。共同承诺与资源需双方协商。"],
    ["首个候选", "《雨港的最后一本画册》：约 30–45 分钟，车站／旧书店／沿河步道／咖啡馆，3 名 NPC，纪念品主线与画册来历、旧照片两条支线。可暂停跨天，允许没有获得纪念品。完整收录：docs/Scene-Experience-Backlog.md。"]]}
log = ["2026-11-23", "0.24 内核闭环开发，场景体验暂存", "按用户选定的闭环推进现有手记的目标、情绪评价、行动回执与后续学习。场景时间地点天气、主支线、NPC、随机事件与双方协商方案已收录为待开发；真人评分仍暂缓。", "agency-loop"]
if not any(item[1] == log[1] for item in data["log"]):
    data["log"].append(log)
if accepted:
    summary = "核心与桌面共 " + str(int(report["passed"])) + " 项检查通过，包括只改变历史结果便改变下一次选择、真实失败与恢复、连续失败暂缓、打断中性、撤回依赖、存档恢复与实际桌面展开及聊天。旧用户存档只读未改动。详见 docs/Agency-Loop-Acceptance.md。功能性情绪不是主观体验证明；本轮未升级语义理解、选图感知或模板题注。"
    details["agency-loop"]["notes"][-1] = ["2026-11-23 实现与验收", summary]
    final_log = ["2026-11-23", "0.24 角色目标与经历闭环验收", summary + " 场景体验方案已收录，暂不开发；真人评分继续暂缓。", "agency-loop"]
    if not any(item[1] == final_log[1] for item in data["log"]):
        data["log"].append(final_log)
    else:
        data["log"] = [final_log if item[1] == final_log[1] else item for item in data["log"]]
    for index, suffix in [(1, " 0.24 增加有来源的目标、判断、行动经历；实际结果改变执行把握和后续选择。"), (5, " 照片页和反思页可以展开个人目标及经历影响，聊天可以询问当前目标。")]:
        if suffix not in data["lifePlan"]["baseline"][index][1]:
            data["lifePlan"]["baseline"][index][1] += suffix
path.write_text(text[:match.start(2)] + "\n" + json.dumps(data, ensure_ascii=False, indent=2) + "\n" + text[match.end(2):], encoding="utf-8")
print("PRD updated: agency-loop " + ("accepted" if accepted else "in progress") + "; scene-experience deferred")
