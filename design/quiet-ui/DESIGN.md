---
name: WhaleChat 极简交互样稿
description: 明亮、克制的本地聊天体验，以浅薄荷层次承载可追溯的共同经历。
colors:
  ink: "#26332f"
  muted: "#5b685f"
  accent: "#277353"
  accent-hover: "#1e6044"
  line: "#e4e9e5"
  canvas: "#f6f8f6"
  surface: "#fff"
  mint: "#e7f1e7"
  bubble: "#dfefd9"
  rail: "#edf3ec"
  danger: "#a43d34"
typography:
  headline:
    fontFamily: '"Microsoft YaHei UI","Microsoft YaHei",-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif'
    fontSize: "27px"
    fontWeight: 600
    lineHeight: 1.3
    letterSpacing: "-0.025em"
  title:
    fontFamily: '"Microsoft YaHei UI","Microsoft YaHei",-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif'
    fontSize: "16px"
    fontWeight: 600
    lineHeight: 1.6
    letterSpacing: "0.02em"
  body:
    fontFamily: '"Microsoft YaHei UI","Microsoft YaHei",-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif'
    fontSize: "14px"
    fontWeight: 400
    lineHeight: 1.6
  message:
    fontFamily: '"Microsoft YaHei UI","Microsoft YaHei",-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif'
    fontSize: "14px"
    fontWeight: 400
    lineHeight: 1.85
  label:
    fontFamily: '"Microsoft YaHei UI","Microsoft YaHei",-apple-system,BlinkMacSystemFont,"Segoe UI",sans-serif'
    fontSize: "11px"
    fontWeight: 400
    lineHeight: 1.6
rounded:
  button: "8px"
  icon: "9px"
  record: "11px"
  nav: "12px"
  card: "13px"
  composer: "15px"
  dialog: "17px"
  app: "18px"
spacing:
  tight: "3px"
  small: "8px"
  control-gap: "12px"
  inset: "16px"
  section: "20px"
  message-gap: "24px"
  page-inset: "28px"
components:
  button-primary:
    backgroundColor: "{colors.accent}"
    textColor: "{colors.surface}"
    rounded: "{rounded.button}"
    padding: "7px 12px"
  button-primary-hover:
    backgroundColor: "{colors.accent-hover}"
  button-secondary:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.button}"
    padding: "7px 12px"
  field:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    rounded: "{rounded.button}"
    padding: "10px 12px"
  nav-item:
    rounded: "{rounded.nav}"
    width: "100%"
  composer:
    backgroundColor: "{colors.surface}"
    rounded: "{rounded.composer}"
    padding: "13px 14px 9px"
  message-incoming:
    backgroundColor: "{colors.surface}"
    textColor: "{colors.ink}"
    typography: "{typography.message}"
    padding: "12px 16px"
  message-outgoing:
    backgroundColor: "{colors.bubble}"
    textColor: "{colors.ink}"
    typography: "{typography.message}"
    padding: "12px 16px"
---

# Design System: WhaleChat 极简交互样稿

## Overview

**Creative North Star: "安静的层次"**

明亮、科技感、精致、极简，可参考苹果，是用户选定的样稿方向。这里用雾白正文、浅薄荷导航、深绿操作与细分隔线组织信息；科技感来自清楚的反馈和可追溯的状态，不依赖大面积装饰。此名称是对当前实现的归纳，不代表用户另行确认过设计命名或最终审美。

保留 WhaleChat 的鲸形标志、单一伴侣和导航—索引—聊天结构。设计借鉴入口为 [Apple Materials](https://developer.apple.com/design/human-interface-guidelines/materials) 与 [Apple Layout](https://developer.apple.com/design/human-interface-guidelines/layout)，不将网页样稿称作原生 Apple UI。此文记录 `index.html`、`style.css`、`app.js` 的已实现状态；功能范围见 `PRODUCT.md`，来源见 `assets/provenance.json`。

**Key Characteristics:**

- 明亮的中性色底面与小面积深绿操作。
- 桌面分栏、窄窗切换、手机底部导航。
- 从照片、手记、成长依据返回聊天原话。
- 轻量反馈与可关闭的详情，不打断主对话。

## Colors

### Primary

`accent` 是深绿操作色，用于主按钮、链接、开关选中和键盘焦点；`accent-hover` 用于相同操作的悬停反馈。颜色值以本文件前置 token 为准，CSS 对应同名自定义属性。

### Neutral

`ink` 承载正文，`muted` 承载辅助文字与时间。`surface` 用于白色卡片、输入区及弹窗，`canvas` 用于主要内容底色，`rail` 用于导航底面，`line` 用于栏目和设置行分隔。`bubble` 区分本人发出的消息。`mint` 在根样式中已声明，但当前没有引用，不应据此新增用途。

`danger` 仅用于“从样稿中遗忘”等危险语义文本。选中导航、索引记录、分段控件使用各自源码中的浅绿背景；不要把这些局部状态误称为第二品牌色。

**The Focus Rule.** 可操作控件保留清晰的键盘焦点，不能仅靠悬停或颜色变化提示可操作性。

## Typography

全局使用系统字体栈，以 Windows 中文的 Microsoft YaHei UI / Microsoft YaHei 优先，随后为 Apple 系统字体、Segoe UI 和通用无衬线。没有下载字体，也没有专用展示字体或等宽字体。

- 页面标题采用 `headline`；窄于或等于 639px 时降至 24px。
- 聊天对象标题采用 `title`；手机视图为 15px。
- 普通正文采用 `body`，消息采用更宽松的 `message` 行高；手机消息为 13px。
- 元信息与时间采用 `label`；表单标签和常规按钮为 12px，表单内容为 13px。
- 通用二级标题为 20px / 1.5，三级标题为 15px / 600；详情和卡片按空间使用 13–21px 的局部层级。
- 时间数字使用 `tabular-nums`；长消息允许任意位置换行并保留输入换行；日记文字最大行长为 60ch。

## Layout

根字号为 14px。间距来自当前实现的实值，并不是一个强行统一的倍数系统；前置 token 摘录重复使用的节奏，不表示源码已有同名间距变量。

桌面窗口最大宽度 1440px，外边距 28px，高度为 `100dvh - 56px`，最小高度 410px。默认工作区是 78px 导航、264px 索引和可伸缩正文。控制台索引为 228px。标题栏高 43px，正文页头高 84px；聊天区最大宽度 840px，内边距为 22px 32px 20px；内容页最大宽度 1000px，内边距为 36px 38px 40px。输入框固定在正文列底部，正文和索引独立滚动。

| 条件 | 当前实现 |
| --- | --- |
| ≥1100px 且打开详情 | 导航/索引为 72px / 235px，302px 详情并排放置；聊天横向内边距 24px。 |
| ≤1100px | 外边距 16px，普通工作区为 68px / 224px / 正文；详情改为右侧覆盖。1100px 同时满足两组媒体查询，后置的覆盖定位规则生效。 |
| ≤819px | 窗口铺满视口并去除外圆角；66px 导航与正文并排。索引默认隐藏，通过列表入口替换正文；详情宽度为 `min(340px,100%)`。 |
| ≤639px | 导航移至底部并适配 safe-area；详情成为最高 79dvh 的底部面板；相册改为单列；输入框和标题压缩。 |
| ≤359px | 隐藏照片数量提示，继续收紧页头、聊天和照片题注间距。 |

819px 与 639px 是结构切换边界；820/819、640/639 的行为应分别验证。切换页面及窄窗列表时保留当前草稿和照片顺序。详情关闭后恢复焦点，失效入口按当前视图回退。

## Elevation & Depth

深度主要由底色、细线和留白形成，少量阴影说明层级。全局窗口使用 `0 20px 70px #263c2b13,0 3px 12px #263c2b07`；输入区使用 `0 4px 14px #263c2b03`；附件菜单使用 `0 10px 42px #21362526`；弹窗使用 `0 30px 100px #152c3340`。气泡与照片卡片只有极轻阴影。

弹窗遮罩为 `#1e302a66` 并模糊 5px；手机详情标题使用半透明白色背景并模糊 14px。这里的材质仅属于局部覆盖层，不应把整页扩展为玻璃效果。

## Shapes

按钮与输入框使用紧凑圆角，记录行、导航、照片卡片逐级柔和。主窗口和手机详情上缘使用较大的外框圆角。消息气泡为方向性圆角：收到消息 `3px 15px 15px 15px`，发出消息 `15px 3px 15px 15px`，不添加尖角尾巴。

图标是内联 SVG，默认 21px、1.65px 描边、圆端点；鲸形标志使用实心轮廓。照片展示与大图采用 `object-fit:contain`，列表缩略图和附件缩略图使用 `cover`，避免把缩略图裁切误认为原图内容丢失。

## Components

### Buttons

主按钮、次按钮与文本按钮都以紧凑文字为主，最小高度 35px。主按钮悬停加深，次按钮悬停变浅绿，文本按钮悬停出现下划线。全局按下位移 1px；禁用控件透明度为 0.45。键盘焦点为 2px 操作色描边、外偏移 3px。

发送按钮默认 31px，手机 29px；没有文字和照片、或请求等待中时禁用。其禁用态使用专用浅灰绿色背景而非整体降低透明度。

### Inputs / Fields

搜索框为浅灰绿填充，焦点落在内部输入时绘制外框。常规输入框为白底、1px 边线，支持可见标签。输入区获得焦点时边线变为 `#83a48a`。空白更正会显示文字反馈并把焦点留在输入框；没有独立红色错误输入样式。

模型地址、模型名及密钥字段均为演示。密钥输入在测试、暂存反馈或切离页面后清空，不应填真实密钥。当前实现不发起模型连接请求。

### Navigation

导航通过 `aria-current=page` 表达当前页面，索引记录通过浅绿底标出选中项。分段控件使用 `role=tab`、`aria-selected`、活动项白底与轻阴影，并支持左右方向键；不能把选中状态只放在文字文案里。

### Cards / Containers

照片手记卡把照片、题注、来源入口连在一起；相册卡保留完整图片比例。成长依据展示“观察中 · 单次选择”、版本和原话，可更正后查看演示历程。本人气泡与伴侣气泡的颜色、方向和元信息共同表达作者。

### Dialogs / Details

详情用于近况、手记、依据、聊天搜索与更正；桌面并排，窄窗覆盖，手机为底部面板。照片查看和遗忘确认使用原生 `dialog`。支持 Escape、关闭按钮和弹窗遮罩外点击关闭，并恢复此前焦点。

### Feedback / Motion

发送后有等待、取消、失败与重试反馈，回复等待约 1800ms，仅用于演示。照片一次最多两张，保持选择顺序；超限或无法读取会显示反馈，不清除其他输入。安静模式关闭主动回访开关的可操作性，但不会实际发送或阻止任何正式应用消息。

按钮过渡为 150ms；附件菜单进入 170ms；新消息进入 180ms；详情进入 210ms；照片进入及轻微缩放为 230ms。进入动画和开关位移采用 `cubic-bezier(.16,1,.3,1)`，按钮未指定同一 easing。定位原话时短暂高亮约 1800ms，toast 约 3000ms。减少动效偏好下关闭动画、过渡、平滑滚动与图片悬停缩放。

## Do's and Don'ts

### Do:

- **Do** 保留清晰的导航、索引和正文职责，并验证 819px 与 639px 两侧的布局。
- **Do** 让照片、手记和成长依据可以返回原话，保留稳定消息 ID。
- **Do** 为控件保留可见键盘焦点、可访问名称和文字状态反馈。
- **Do** 在后续源码变化后同步更新本文件和 sidecar，以 `review/checks.json` 记录实际检查结果。

### Don't:

- **Don't** 将演示回复、演示记忆、演示连接结果描述为真实模型或正式存档状态。
- **Don't** 把当前实现记录当作用户最终审美确认、生产验收或 WPF 已实现证明。
- **Don't** 因为参考 Apple 文档而宣称使用原生 Apple UI、系统材质或原生控件实现。
- **Don't** 将 sidecar 中供预览的合成色阶直接当作已在产品使用的颜色 token。
