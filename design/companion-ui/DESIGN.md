---
name: WhaleChat · 玻璃与鹅卵石
description: 陪伴聊天优先的独立玻璃交互原型；仅适用于 design/companion-ui。
colors:
  surface: "rgba(255,255,255,.58)"
  rail: "rgba(239,246,250,.66)"
  index: "rgba(245,250,253,.62)"
  ink: "#1d3548"
  muted: "#364e60"
  accent: "#245e83"
  line: "rgba(64,91,113,.15)"
  selected: "rgba(239,250,255,.63)"
  bubble: "rgba(216,237,250,.66)"
  primary: "#28688f"
  primary-hover: "#205978"
  white: "#fff"
  secondary-bg: "rgba(255,255,255,.55)"
  secondary-ink: "#274d68"
  nav-active-bg: "rgba(255,255,255,.62)"
  nav-active-ink: "#214c6b"
  state-bg: "rgba(197,219,234,.51)"
  state-ink: "#34546d"
  warning-bg: "#f4e6cd"
  field-bg: "rgba(255,255,255,.63)"
  field-border: "rgba(90,121,143,.28)"
  reading-bg: "rgba(242,250,255,.43)"
  incoming-fallback: "rgba(255,255,255,.64)"
  outgoing-fallback: "rgba(213,236,251,.76)"
  danger: "#8a3033"
  warn: "#76551e"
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
  index-title:
    fontSize: "19px"
    fontWeight: 600
    lineHeight: 1.4
  chat:
    fontSize: "16px"
    lineHeight: 1.75
  journal-title:
    fontSize: "25px"
    fontWeight: 600
    lineHeight: 1.5
  journal-body:
    fontSize: "16px"
    lineHeight: 1.95
  label:
    fontSize: "12px"
    lineHeight: 1.6
rounded:
  state: "12px"
  field: "16px"
  reading: "17px"
  control: "18px"
  secondary: "21px"
  nav: "22px"
  person: "23px"
  primary: "24px"
  bubble-incoming: "26px"
  bubble-outgoing: "27px"
  content: "29px"
  detail: "30px"
  composer: "32px"
spacing:
  xs: "4px"
  sm: "8px"
  md: "12px"
  lg: "16px"
  xl: "24px"
  section: "32px"
components:
  button-primary:
    backgroundColor: "{colors.primary}"
    textColor: "{colors.white}"
    rounded: "{rounded.primary}"
    padding: "9px 12px"
  button-primary-hover:
    backgroundColor: "{colors.primary-hover}"
  button-secondary:
    backgroundColor: "{colors.secondary-bg}"
    textColor: "{colors.secondary-ink}"
    rounded: "{rounded.secondary}"
    padding: "9px 12px"
  button-outlined:
    backgroundColor: "{colors.secondary-bg}"
    textColor: "{colors.secondary-ink}"
    rounded: "{rounded.secondary}"
    padding: "9px 12px"
  search-input:
    backgroundColor: "{colors.field-bg}"
    textColor: "{colors.ink}"
    rounded: "{rounded.field}"
    padding: "12px 15px"
  rail-active:
    backgroundColor: "{colors.nav-active-bg}"
    textColor: "{colors.nav-active-ink}"
    rounded: "{rounded.nav}"
    padding: "9px 4px"
    width: "56px"
  state:
    backgroundColor: "{colors.state-bg}"
    textColor: "{colors.state-ink}"
    rounded: "{rounded.state}"
    padding: "4px 10px"
    typography: "{typography.label}"
  reading-card:
    backgroundColor: "{colors.reading-bg}"
    textColor: "{colors.ink}"
    rounded: "{rounded.reading}"
    padding: "13px 14px"
  chat-incoming:
    backgroundColor: "{colors.incoming-fallback}"
    textColor: "{colors.ink}"
    rounded: "{rounded.bubble-incoming}"
    padding: "15px 20px"
    typography: "{typography.chat}"
  chat-outgoing:
    backgroundColor: "{colors.outgoing-fallback}"
    textColor: "{colors.ink}"
    rounded: "{rounded.bubble-outgoing}"
    padding: "15px 20px"
    typography: "{typography.chat}"
---

# Design System: WhaleChat · 玻璃与鹅卵石

## Overview

**Creative North Star: "玻璃与鹅卵石，让山色透进来，让每一句话读得清楚"**

采用用户明确选择的玻璃、鹅卵石与接近 Apple 产品的材质语言。乳白冰蓝透明层、柔和高光和圆润控件铺在项目已有山景之上；连续聊天仍是主要空间，阅读、照片与手记自然接入。此方向取代旧版“正文实底、玻璃仅外壳”的限制。

规范从 `index.html`、`style.css`、后加载的 `glass.css` 与 `glass-ui.js` 提取，以最终级联为准。作用域仅为 `design/companion-ui` 独立原型，不替换项目根规范，不表示正式 WPF/WebView2 已迁移。内容、实体与回执为示例；外观调整刷新复原。壁纸沿用 `assets/mountain.jpg`，角色与照片继续使用现有项目资产。

**Key Characteristics:**

- 陪伴聊天优先，九位角色入口保留，其中八位明确标记为预览。
- 乳白冰蓝玻璃气泡与对话框、大圆角鹅卵石控件、深蓝文字。
- 气泡等使用壁纸副本折射；输入框直接采样实时后景。文字、图标和输入控件保持清晰。
- 中文系统字体与线性 SVG 图标，保留增强可读性和减少动效处理。

## Colors

YAML 保留实际 CSS 颜色写法，不把半透明值转换为另一套不透明色。

### Primary

- `accent` 用于链接、焦点与部分状态；主要动作使用独立的 `primary`，悬停使用 `primary-hover`。
- 选中导航使用 `nav-active-bg` 与 `nav-active-ink`；运行时增强组件的背景由独立玻璃层接管。
- `bubble` 是基础变量；实际气泡 CSS 回退使用 `incoming-fallback`、`outgoing-fallback`，增强后使用乳白与冰蓝覆膜。

### Neutral

- `surface`、`rail`、`index` 为半透明面板，导航和索引透明度分别为 (.66)、(.62)。
- `ink` 用于正文，`muted` 用于说明和占位文字；保持深色前景，不靠极淡文字制造层级。
- `line` 与 `field-border` 划分区域；状态标签使用冰蓝，警告标签用暖色，危险动作采用 `danger`。状态同时带文字。

Sidecar 八阶 OKLCH 色带是从现有颜色合成的设计面板辅助，不是已实现 CSS 色阶。

## Typography

全部内容继承 YAML 中的 Windows 中文兼容系统字体栈。未加载独立字体文件，不宣称已加载 San Francisco；接近 Apple 的方向体现在材质、形状和层级。

页面标题桌面 (20px)、窄屏 (18px)，目录与详情标题 (19px)。聊天正文桌面 (16px)、窄屏 (15px)，行距 (1.75)。日记标题桌面 (25px)、窄屏 (22px)，正文桌面 (16px)、窄屏 (15px)，行距 (1.95)。导航、消息标签与辅助文字主要为 (12px)。输入区桌面 (15px/1.65)，窄屏 (14px)。

## Layout

顶部示例条高 (34px)。桌面外框左右留 (16px)、上 (12px)、下 (18px)，高度 `calc(100dvh - 64px)`，最小高度 (500px)。主框架为 (76px) 导航、(244px) 索引、自适应聊天。聊天和输入最大宽度 (780px)，内容容器 (860px)，日记正文 (680px)。输入悬浮在聊天滚动区上方；滚动区底部按输入区实测高度加24px留白。

详情为覆盖式原生对话框，宽 (404px)，顶部 (49px)、右 (16px)、底 (18px)，高度 `calc(100dvh - 67px)`，不常驻第四栏。

- 不超过 (999px)：改为 (72px) 导航加正文，目录默认隐藏；展开宽 (264px)，左 (84px)、顶 (45px)、底 (15px)。
- 不超过 (599px)，即小于 (600px)：顶部条高 (32px)；底部悬浮 dock 高 (66px)，左右及底部各留 (12px)。主框架高度 `calc(100dvh - 122px)`；目录宽 `min(290px,90vw)`；详情左右各留 (8px)、顶部 (40px)、底部 (10px)。
- 达到 (1450px)：聊天顶部内边距 (28px)、内容页顶部 (36px)、消息下间距 (24px)。

没有 (820px) 响应式断点；旧基础样式的内容最大宽度已被覆盖为 (860px)。间距按实际局部组件尺寸保留，不补造统一倍数网格。

## Elevation & Depth

2026-11-25 输入框透明修正：输入框采用实时 backdrop 玻璃（Pattern D），不再放置壁纸副本。透明背景配合约24–34%白色覆膜，前景文字不滤镜；输入区悬浮覆盖聊天滚动区，按实测高度加24px留白。Chromium使用SVG backdrop折射，其他引擎降级为8px磨砂，不宣称跨引擎折射一致。

山景、半透明面板、独立背景副本与雾面覆膜构成深度。导航、索引、页头、内容与详情使用 CSS 背景模糊；导航为 `blur(20px) saturate(1.12)`，详情为 `blur(26px) saturate(1.14)`。详情仍保留玻璃，但没有给所有表面施加 SVG 折射。

`WhaleGlass.createGlass` 增强聊天气泡、输入容器、当前角色、当前主导航、当前目录行、搜索入口和选中分段按钮。每个增强组件分为背景副本、覆膜与前景。背景按视口 cover 壁纸位置对齐，滚动、缩放和尺寸变化时更新。除输入框使用实时 backdrop 外，其余背景副本有折射滤镜；背景不接收指针，文字、图标、原生输入与命中区域不加滤镜。增强容器撤去自身背景模糊；未增强时使用 CSS 磨砂回退。

### Shadow Vocabulary

- 玻璃消息：`0 9px 24px -15px rgba(24,41,56,.45)`，对应 `--glass-shadow`。
- 鹅卵石控件：`0 5px 12px -6px rgba(28,45,60,.36)`，对应 `--pebble-shadow`。
- 主外框：`0 24px 70px -28px rgba(20,43,63,.38),inset 0 1px rgba(255,255,255,.8)`。
- 输入和详情使用更宽的结构阴影；上下边缘内高光区分表面曲率。

默认雾度 (70%)、折射 (20)，可调范围分别为 (64–90%)、(0–30)。外观面板保留折射开关、增强文字可读性和恢复默认。增强可读性提高覆膜和内容底色的不透明度；系统减少透明度或增强对比度时关闭折射并提高背景稳定性。设置仅用于原型，刷新复原。

普通按钮过渡 (180ms)，按下缩放 (.98)。增强按钮弹簧刚度 (560)、阻尼 (36)，目标横向放大 (2.5%)、纵向压缩 (5.5%)。详情沿用 (180ms)、右侧 (18px) 的进入动效。减少动态效果时关闭动画、过渡、平滑滚动与按压变形。

## Shapes

桌面伙伴气泡 (26px)、本人气泡 (27px)、输入和外框 (32px)、详情 (30px)，不保留尖顶角气泡。主要按钮 (24px)、次要按钮 (21px)，图标按钮为圆形，头像保留圆角方形。

窄屏气泡统一 (23px)，输入和详情 (27px)，外框 (25px)，底部 dock (27px)。线性 SVG 图标采用 (24 × 24) viewBox，常用显示尺寸 (22px)，描边 (1.7px)，圆端点和圆连接。

## Components

### Buttons

主要按钮为深蓝白字；次要与原“描边”变体现采用相同乳白鹅卵石材质、无边框和柔影。默认最小高度 (36px)，发送按钮桌面 (40px)、窄屏 (38px)。禁用透明度 (.55)。键盘焦点保留 (2px) 重点色轮廓与 (3px) 外偏移。

### Inputs / Fields

搜索和表单采用乳白半透明底、细边界和 (16px) 圆角。聊天输入保持独立玻璃容器，聚焦增加 (2px) 蓝色外圈。文本区桌面高 (58px)、窄屏 (47px)，不允许拖动改变高度；光标、占位文字和原生输入保持正常。

### Navigation

聊天、手记、她、记忆、设置均保留，图标与中文标签共同表达，当前项带 `aria-current`。桌面纵向，窄屏为悬浮 dock。九位角色完整保留，鲸鱼娘和八位预览说明清楚区分。

### Chips

状态标签为 (12px) 圆角冰蓝浅底，警告使用暖色。筛选器采用圆润按钮；分段栏为 (25px) 圆角浅凹槽，选中项为 (20px) 圆角玻璃按钮，已替换旧下划线样式。

### Cards / Containers

内容容器为 (29px) 圆角磨砂表面，内部条目继续用细线与留白。阅读入口位于气泡内，采用 (17px) 圆角、轻透底色、图标和两级文字。照片保留点击预览，素材沿用项目已有资产。

### Conversation / Source Detail

伙伴消息居左、本人居右，分别使用乳白与冰蓝覆膜。内容最大占行宽桌面 (83%)、窄屏 (86%)。照片、阅读短笺、来源、原话定位与更正动作保留实体关联；定位保留高亮和返回入口。详情保持原生 dialog 行为，外观不会代替权限、来源撤回或版本规则。

Sidecar 片段展示实际 CSS 回退材质；动态壁纸对齐和 SVG 折射仍由原型运行时实现，不能将静态组件预览宣称为完整动态效果。

## Do's and Don'ts

### Do:

- **Do** 保持聊天主体与九位角色入口，明确八位预览状态。
- **Do** 保留气泡和详情的玻璃质感，以乳白冰蓝雾面稳定文字底层。
- **Do** 气泡只折射背景副本，输入框使用实时后景；保留文字、图标、原生控件和命中区域。
- **Do** 保留键盘焦点、增强可读性和系统减少动态效果处理。
- **Do** 保留示例说明，正式接入沿用权限、撤回、版本校验、成长速度与默认开关。

### Don't:

- **Don't** 恢复已被用户替换的尖角气泡、小圆角实底主视觉或“玻璃仅外壳”限制。
- **Don't** 用滤镜扭曲前景文字，或用装饰挤占聊天空间。
- **Don't** 把预览角色、文件或音乐附件描述为已接入正式能力。
- **Don't** 将独立原型的外观和示例回执当作正式端迁移、持久化或模型集成的证据。
- **Don't** 宣称已加载 San Francisco 字体。