---
name: WhaleChat Companion UI 原型
description: 陪伴聊天优先、微信式浅色明亮的独立交互提案；仅适用于 design/companion-ui。
colors:
  bg: "#f7fafc"
  surface: "#fff"
  rail: "#e8f0f4"
  index: "#f0f5f7"
  ink: "#253c49"
  muted: "#4d6572"
  line: "#d9e3e8"
  accent: "#276775"
  selected: "#dcebef"
  bubble: "#dfeef0"
  danger: "#a83b3b"
  warn: "#76551e"
  primary-hover: "#1c5360"
  button-active: "#cce0e6"
  secondary-bg: "#e7f0f3"
  secondary-ink: "#245465"
  nav-active-bg: "#cfe2e9"
  nav-active-ink: "#174e5d"
  state-bg: "#e1edf0"
  state-ink: "#2b5966"
  warning-bg: "#f6eedf"
  field-border: "#c2d2db"
  composer-border: "#bdcfd8"
  reading-bg: "#eef4f5"
typography:
  body:
    fontFamily: '"Segoe UI Variable Text","Segoe UI","Microsoft YaHei UI","Microsoft YaHei",sans-serif'
    fontSize: "14px"
    fontWeight: 400
    lineHeight: 1.6
  title:
    fontSize: "20px"
    fontWeight: 600
    lineHeight: 1.4
  headline:
    fontSize: "21px"
    fontWeight: 600
    lineHeight: 1.4
  section:
    fontSize: "16px"
    fontWeight: 600
    lineHeight: 1.6
  chat:
    fontSize: "16px"
    lineHeight: 1.75
  journal-title:
    fontSize: "27px"
    fontWeight: 600
    lineHeight: 1.4
  journal-body:
    fontSize: "17px"
    lineHeight: 1.95
  meta:
    fontSize: "13px"
    lineHeight: 1.6
  label:
    fontSize: "12px"
    lineHeight: 1.6
rounded:
  state: "5px"
  control: "8px"
  list: "10px"
  photo: "12px"
  composer: "14px"
  bubble-incoming: "3px 14px 14px 14px"
  bubble-outgoing: "14px 3px 14px 14px"
spacing:
  xs: "4px"
  sm: "8px"
  md: "12px"
  lg: "16px"
  xl: "24px"
  section: "32px"
components:
  button-primary:
    backgroundColor: "{colors.accent}"
    textColor: "{colors.surface}"
    rounded: "{rounded.control}"
    padding: "9px 12px"
  button-primary-hover:
    backgroundColor: "{colors.primary-hover}"
  button-secondary:
    backgroundColor: "{colors.secondary-bg}"
    textColor: "{colors.secondary-ink}"
    rounded: "{rounded.control}"
    padding: "9px 12px"
  button-outlined:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.control}"
    padding: "9px 12px"
  search-input:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.control}"
    padding: "11px 12px"
  rail-active:
    backgroundColor: "{colors.nav-active-bg}"
    textColor: "{colors.nav-active-ink}"
    rounded: "{rounded.control}"
    padding: "9px 4px"
    width: "58px"
  state:
    backgroundColor: "{colors.state-bg}"
    textColor: "{colors.state-ink}"
    rounded: "{rounded.state}"
    padding: "3px 7px"
    typography: "{typography.label}"
  reading-card:
    backgroundColor: "{colors.reading-bg}"
    textColor: "{colors.ink}"
    rounded: "{rounded.control}"
    padding: "14px"
  chat-incoming:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.bubble-incoming}"
    padding: "13px 17px"
    typography: "{typography.chat}"
  chat-outgoing:
    backgroundColor: "{colors.bubble}"
    textColor: "{colors.ink}"
    rounded: "{rounded.bubble-outgoing}"
    padding: "13px 17px"
    typography: "{typography.chat}"
---

# Design System: WhaleChat Companion UI 原型

## Overview

**Creative North Star: "陪伴与聊天优先，微信式浅色明亮"**

这条方向直接沿用用户已固定的要求，不另造创意命名。雾蓝导航、雾白正文和深蓝墨字组成安静清楚的日常聊天界面；阅读、照片与手记通过消息入口自然接入。当前伙伴的对话拥有主要空间，详情按需展开。

本文件是从 `style.css` 与 `app.js` 提取的已实现原型规范，受 `../../PRODUCT.md` 与 `../../docs/WhaleChat-UI方向合同-20261125.md` 约束。作用域仅为 `design/companion-ui`，不替换项目根设计系统，也不声明正式 WPF/WebView2 已采用此方案。原型中的内容、实体 ID、操作与回执均为示例；数据在内存中变化，刷新复原。

**Key Characteristics:**
- 连续聊天为默认工作区，九位角色入口保留，八位明确标记为预览。
- 浅色面板以色阶和细边界分区，重点色用于选中、主要动作与来源入口。
- 中文系统字体和统一线性图标，不依赖额外字体服务。
- 手记、来源依据与原话可以往返定位，详情不常驻第四栏。

## Colors

颜色以 CSS 实际变量和复用组件值为准；YAML 是本文件的规范数值层，不为原型补造新配色。

### Primary
- `accent`：沉静的蓝青色，承担主要按钮、链接、焦点轮廓和开关开启态。
- `selected`、`nav-active-bg` 与 `nav-active-ink`：列表和主导航的选中反馈。
- `bubble`：本人消息的浅青底色，和伙伴的白色气泡形成稳定区分。

### Neutral
- `bg`、`surface`、`rail`、`index`：正文、白色内容、导航与索引的四层浅色背景。
- `ink`：主要文字；`muted`：说明、日期、元信息与占位文字，保留可读性。
- `line`、`field-border`、`composer-border`：区域分隔与输入边界，避免用阴影替代所有分区。

### Semantic States
- `danger`：遗忘、取消等需要注意后果的动作文字。
- `warn` 与 `warning-bg`：临时角色、版本冲突等提醒状态。
- `state-bg` 与 `state-ink`：普通状态标签。颜色始终伴随文字，不单独承担状态含义。

## Typography

全部内容继承 `body` 的 Windows 中文兼容字体栈。没有独立展示字体或等宽字体系；视觉层级来自字号、字重和行距。

- `title` 对应页面标题；移动端减至 (18px)。
- `headline` 用于内容标题，`section` 用于局部标题。
- `chat` 采用较宽行距；移动端消息字号为 (15px)。
- `journal-title` 与 `journal-body` 给长文更舒展的节奏；移动端分别为 (23px) 和 (16px)。
- `meta`、`label` 承担说明、日期和导航标签。导航与消息元信息在移动端部分缩为 (11px)，不是整页正文的默认字号。

## Layout

顶部示例说明条高 (34px)。桌面主框架为 (76px) 导航、(244px) 索引和自适应正文；聊天及输入框最大宽度 (760px)，普通内容最大宽度 (820px)，日记正文最大宽度 (640px)。输入框保留在聊天滚动区下方。

详情是覆盖式对话框，当前实现宽 (390px)，不是常驻第四栏。

在视口宽度不超过 (999px) 时，主框架改为 (72px) 导航加正文，索引默认收起，打开后以 (264px) 浮层出现。不超过 (599px) 时导航变成底部 (64px) 栏；索引宽为 `min(300px,88vw)`，详情扩至全宽。宽度达到 (1450px) 时增加聊天顶部留白与消息间距。

间距不是严格单一倍数网格：YAML 收录重复使用的基础间距，具体消息、页面和输入布局仍遵循 CSS 的局部尺寸。正文页面以分隔线组织列表，避免把每个条目都包成独立卡片。

## Elevation & Depth

基础页面采用浅色背景叠层与一像素细线，没有全局玻璃模糊。方向合同允许玻璃识别限于外壳，但该独立 HTML 原型本身未实现 `backdrop-filter`，不得将此规范描述为已连接桌面玻璃。

阴影只在右侧详情、窄屏索引浮层和临时提示中承担遮盖关系。标签栏的内阴影实际用于选中下划线。准确阴影值、焦点规则及动效存于 sidecar；当前动画只包括详情从右侧 (18px) 进入与开关位移，时长 (180ms)，遵从减少动态效果偏好。

## Shapes

按钮和表单使用温和小圆角，角色行、照片与输入区域略大。气泡通过一侧较紧的顶角区分入站和本人消息；头像是圆角方形，不改为所有内容统一的大圆角胶囊。状态标签更紧凑，配合短文字阅读。圆角的准确值见 YAML。

图标为 (24 × 24) viewBox 的线性 SVG，常用显示尺寸 (22px)，描边 (1.7px)，圆端点与圆连接。较小控件缩为 (16–20px)；图标按钮带可访问名称。

## Components

### Buttons

主要按钮以重点色填充，次要按钮使用浅色填充或描边。默认最小高度 (36px)；工具按钮和标签导航按场景有更紧凑的尺寸，移动聊天工具为 (40px) 最小高度。普通悬停采用选中色，主要按钮悬停加深；禁用态透明度为 (.55)。所有可交互元素保留 (2px) 重点色键盘焦点轮廓和 (3px) 外偏移。

### Inputs / Fields

搜索和表单是白底、细描边、小圆角。输入区使用主题色光标，辅助色占位文字不再额外降低透明度。聊天输入框通过外容器 `focus-within` 改变边框；表单提交失败应保留输入，原型仅演示状态，不表示正式保存。

### Navigation

主导航由聊天、手记、她、记忆、设置构成，图标与标签并列传意。桌面纵向、移动端底部横向；当前项既有背景变化，也有 `aria-current`。九位角色按固定身份保留，当前伙伴与八位未来预览入口分别说明，不因预览未接入而删除入口。

### Chips

状态标签为小圆角浅底，警告标签使用暖色。筛选器以按钮呈现，选中项同时改变底色和文字。标签不得把示例回执包装为真实模型、真实保存或真实来源校验成功。

### Cards / Containers

阅读入口是气泡内的轻量浅底卡片，包含图标、标题、说明和方向提示。照片保留可点击预览入口。内容页主要使用留白与横线，记忆和成长依据在详情中展开；避免把阅读入口风格扩展为所有页面的重复卡片网格。

### Conversation / Source Detail

伙伴消息左侧带头像与标签，本人消息靠右并使用浅青气泡。照片、阅读短笺与原话索引属于对应示例实体，不能通过相同外观替代正确关联。来源定位后突出目标消息并保留返回入口。右侧详情展示来源、适用范围与更正动作；实体 ID 和 `data-action` 是原型关联，不代表业务桥接已经完成。

## Do's and Don'ts

### Do:
- **Do** 让连续聊天维持首要空间，并把阅读、照片和手记自然连回对话。
- **Do** 保留九位角色入口，明确八位预览状态。
- **Do** 用文字、焦点轮廓和选中状态共同表达交互，不只依赖颜色。
- **Do** 保留原型示例说明，把视觉状态、示例回执和正式业务结果区分清楚。
- **Do** 在后续接入时沿用真实权限、来源撤回与版本校验，不通过 UI 改变成长速度或默认开关。

### Don't:
- **Don't** 将本目录规范提升为正式端或项目根设计系统已完成迁移的证据。
- **Don't** 把预览角色、文件或音乐附件显示为已接入的正式能力。
- **Don't** 把原型实体 ID、内存变化或动作说明冒充持久化与模型集成。
- **Don't** 为本轮提案另换风格、扩展全屏玻璃效果或用装饰挤占聊天空间。
