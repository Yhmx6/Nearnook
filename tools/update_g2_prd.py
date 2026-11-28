import json,re,sys
from pathlib import Path
root=Path(__file__).resolve().parent.parent;p=root/'WhaleChat-PRD.html';html=p.read_text(encoding='utf-8-sig')
m=re.search(r'(<script id="project-data" type="application/json">)(.*?)(</script>)',html,re.S);d=json.loads(m[2]);done='--done' in sys.argv
phase=next(p for p in d['phases'] if p[0]=='growth');node=next(n for n in phase[3] if n[0]=='growth-roleplay')
evidence='G2 已验收：角色进入、暂停、继续、退出与重启暂停；剧情上下文、记忆、偏好、关系、照片活动与提醒隔离；迟到回包和失败重试检查通过。见 docs/G2-Roleplay-Acceptance.md、build/G2-Acceptance.json。' if done else 'G2 实现与验收中：已接入角色事件、读写门禁、独立请求上下文和桌面入口；正在核验污染、失败、迟到响应与旧功能回归，尚未标记验收。'
node[2]='done' if done else 'doing';node[5]='2026-11-24：'+evidence;node[6]='G3：结构化语义候选与来源校验；自动成长继续关闭。' if done else '完成角色隔离专项、桌面失败与打断验收，再验证原有功能。'
phase[2]='G1、G2 已验收，G3–G7 待开发。角色隔离完成；自动成长仍未开启。' if done else 'G1 已验收，G2 角色隔离验收中，G3–G7 待开发。'
d['version']='0.26-g2' if done else '0.26-g2-dev';d['date']='2026-11-24';d['growthPlan']['status']='g2-accepted' if done else 'g2-in-progress';d['growthPlan']['runtimeBaseline']=d['version']
detail=d['growthPlan']['details']['growth-roleplay'];detail['effort']='G2 · 已验收' if done else 'G2 · 验收中';detail['notes']=[n for n in detail['notes'] if n[0]!='本轮实施证据']+[['本轮实施证据',evidence]]
for step in d['nextSteps']:
 if step[1]=='growth-roleplay':step[5]='已验收' if done else '验收中';step[6]=evidence
entry=['2026-11-24','G2 角色隔离'+('验收完成' if done else '开始实施'),evidence,'growth-roleplay']
if not any(l[1]==entry[1] for l in d['log']):d['log'].append(entry)
html=html[:m.start(2)]+'\n'+json.dumps(d,ensure_ascii=False,indent=2)+'\n'+html[m.end(2):]
html=html.replace('G1 身份底座已验收，G2–G7 待开发','G1 已验收，G2 角色隔离实施中，G3–G7 待开发')
if done:html=html.replace('G1 已验收，G2 角色隔离实施中，G3–G7 待开发','G1、G2 已验收，G3–G7 待开发')
p.write_text(html,encoding='utf-8');print('G2:',node[2])
