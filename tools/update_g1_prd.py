"""Update G1 progress without replacing other stages or historical records."""
import json
import re
import sys
from pathlib import Path

root = Path(__file__).resolve().parent.parent
path = root / 'WhaleChat-PRD.html'
html = path.read_text(encoding='utf-8-sig')
match = re.search(r'(<script id="project-data" type="application/json">)(.*?)(</script>)', html, re.S)
data = json.loads(match[2])
done = '--done' in sys.argv
status = 'done' if done else 'doing'
evidence = ('G1 已验收：身份设定、字段锁、配置版本、并发冲突与原子失败回退通过；旧档只读及独立副本预演通过，源文件未改动。证据见 docs/G1-Profile-Acceptance.md、build/G1-Acceptance.json。' if done else 'G1 实现与验收中：旧档只读预演完成；身份字段、配置版本和并发保存专项已通过，正在验收独立副本迁移、桌面界面及原有功能回归。')
phase = next(p for p in data['phases'] if p[0] == 'growth')
phase[1] = '学习与成长 · 实施中'
phase[2] = ('G1 身份底座已验收，G2–G7 待开发。下一步建立浅层角色与记忆隔离；自动成长尚未开启。' if done else 'G1 身份底座开发验收中，G2–G7 待开发；自动成长尚未开启。')
node = next(n for n in phase[3] if n[0] == 'growth-foundation')
node[2] = status
node[3] = '稳定 AI 身份事实与深层伴侣设定，增加名字、固定角色年龄、外貌描述、字段锁和设定修订。当前按男性用户设计。'
node[5] = '2026-11-24：' + evidence + ' 下一步：G2 全链路作用域隔离，再开放临时扮演。'
node[6] = '先为摘要、检索、偏好、反思、目标和提醒安装作用域隔离，再开放临时角色进入、暂停、退出。G1 设定可用，自动成长仍关闭。'
data['version'] = '0.25-g1' if done else '0.25-g1-dev'
data['date'] = '2026-11-24'
data['growthPlan']['status'] = 'g1-accepted' if done else 'g1-in-progress'
data['growthPlan']['runtimeBaseline'] = data['version']
detail = data['growthPlan']['details']['growth-foundation']
detail['effort'] = 'G1 · 已验收' if done else 'G1 · 验收中'
for note in detail['notes']:
    if note[0] == '实施触点':
        note[1] = 'CompanionProfile.cs、LearningPolicy.cs、Character.cs、Chat.cs、CompanionSession.cs、IdentityLedger.cs、Near.xaml、NearWindow.cs、ChatWindow.cs、ModelApi.cs。'
detail['notes'] = [n for n in detail['notes'] if n[0] != '本轮实施证据'] + [['本轮实施证据', evidence]]
for step in data['nextSteps']:
    if step[1] == 'growth-foundation':
        step[5] = '已验收' if done else '验收中'
        step[6] = evidence
entry = ['2026-11-24', 'G1 身份底座' + ('验收完成' if done else '开始实施'), evidence, 'growth-foundation']
if not any(row[1] == entry[1] for row in data['log']):
    data['log'].append(entry)
html = html[:match.start(2)] + '\n' + json.dumps(data, ensure_ascii=False, indent=2) + '\n' + html[match.end(2):]
html = html.replace('G1–G7 全部待开发；0.24 已验收能力继续保留', 'G1 身份底座正在实施；原已验收能力继续保留')
html = html.replace('学习与成长 · 新规划 ›', '学习与成长 · 实施中 ›')
if done:
    html = html.replace('G1 身份底座正在实施；原已验收能力继续保留', 'G1 身份底座已验收，G2–G7 待开发；原已验收能力继续保留')
path.write_text(html, encoding='utf-8')
print('G1 status:', status)
