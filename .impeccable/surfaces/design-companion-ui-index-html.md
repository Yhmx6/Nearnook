---
version: 1
slug: "design-companion-ui-index-html"
primary_target: "design/companion-ui/index.html"
related_targets: ["design/companion-ui/style.css","design/companion-ui/app.js"]
---

# Companion UI surface brief

作用域：design/companion-ui；Operate，可点击独立原型。用户确认陪伴与聊天优先，保留功能及业务约束。本文件不通过预览服务器发布。

## Direction contract

THESIS: 当前伙伴的连续聊天是默认工作区，保留九位角色入口和八位预览状态；共同经历通过日期索引、消息内入口和可返回的来源详情连接。

OWN-WORLD: 明亮雾蓝导航、雾白正文、深蓝墨字、浅青本人气泡；统一线性图标与中文系统字体；玻璃限于外壳。独特交互是手记、依据与原话间的双向定位。

STORY: 打开即能继续聊天；从她的一段分享翻开阅读与手记；需要时核对她记住了什么、为什么改变，并能在原位更正。

FIRST VIEWPORT: 76px 导航，244px 角色列表与搜索索引，中央连续聊天；标题明确鲸鱼娘与示例模式，消息内一张照片与一项阅读入口，底部稳定输入框。按需出现390px详情，不常驻第四栏。小于1000px收起索引，小于600px用底部导航。

FORM: seed: none (pinned)。用户既有明确方向“布局参考微信，配色换成浅色，明亮的颜色”；本轮已确认“陪伴与聊天优先，阅读、日记等自然融入”。沿已固定的聊天布局与现有明亮玻璃识别重新组织功能，采用 code-led 原型，不另行随机更换风格。

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance
