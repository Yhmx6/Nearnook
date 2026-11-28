# WhaleChat 极简交互样稿

这是用于评审明亮、科技感、精致、极简方向的可点击 HTML 样稿。保留导航—索引—聊天结构，提供手记、阅读、成长依据、来源定位、照片查看及控制台演示。设计参考 Apple 的材质与布局文档，不是原生 Apple UI。

## 打开与预览

- 完整离线单文件：`D:/WhaleChat/WhaleChat-极简UI样稿.html`。双击即可打开，样式、脚本和两张示例照片均打包在内。
- 源入口：`D:/WhaleChat/design/quiet-ui/index.html`。与同目录 `style.css`、`app.js`、`assets/` 一起使用，可直接打开。
- `http://localhost:4185` 只是本机预览地址，不是线上部署；服务绑定本机 `127.0.0.1:4185`。

在本目录运行：

```powershell
node serve.cjs
```

保持服务进程运行即可预览；按 Ctrl+C 停止。

## 检查与打包

```powershell
node verify.cjs
node package.cjs
```

`verify.cjs` 使用 Node.js 内置 `fetch` / `WebSocket` 和本机 Chrome，默认 Chrome 路径为 `C:/Program Files/Google/Chrome/Application/chrome.exe`。它检查当前源入口，输出检查结果和截图到 `review/`。检查项及最新结果以 `review/checks.json` 为准，不固定承诺检查数量。自动检查覆盖部分交互、响应式与键盘行为，不等同完整无障碍认证、生产验收或用户视觉确认。

`package.cjs` 将源样稿的 CSS、JavaScript 和示例照片内嵌，生成或覆盖上述离线单文件。修改源码后需要重新运行打包。也可以检查指定交付文件：

```powershell
node verify.cjs "D:/WhaleChat/WhaleChat-极简UI样稿.html"
```

## 可体验的状态

聊天支持 Enter 发送、Shift+Enter 换行、最多两张照片、等待/取消/模拟失败/重试。页面切换保留草稿与照片顺序。`/` 聚焦记录搜索，Ctrl+F / Command+F 查找聊天原话，Escape 关闭当前弹层或返回正文；分段导航支持左右方向键。详情与弹窗关闭时恢复焦点，并响应系统减少动效偏好。

819px 及以下采用窄窗记录入口，639px 及以下改为底部导航与底部详情。桌面、窄窗、手机截图及对应检查放在 `review/`。

## 真实性与边界

聊天、照片手记、阅读短笺、日记、成长及设置均为演示；所有状态只存在于当前页面内存，刷新后恢复。选取的本机照片只用于当前页面展示。未连接模型或 API、未读写正式存档、未保存配置或密钥、未触发回访。请勿在演示输入框填写真实 API Key。

本目录及单文件交付没有修改正式 WPF 应用，也不代表正式程序的命令校验、权限、成长机制或默认配置已经改变。界面完成与自动检查结果不表示用户审美已确认。

## 设计与来源

- `PRODUCT.md`：本次样稿的目标、功能范围与产品约束。
- `DESIGN.md`：从实际源码提取的颜色、字体、间距、响应式规则与控件状态。
- `.impeccable/design.json`：设计文档扩展，包含阴影、动效、断点、组件预览及仅用于色板展示的合成色阶。
- `assets/provenance.json`：两张照片的提取来源。照片复用 `D:/WhaleChat/鲸鱼娘·潮汐手记.html` 中的 `pics.snow`、`pics.train`；原样稿标注为 COCO 382、71。本次记录不额外声称已核验上游版权或许可，也未读取个人照片存档。
- 鲸形标志沿用原样稿的视觉身份，当前图标由 `app.js` 内联 SVG 提供。
- 设计参考入口：[Apple Materials](https://developer.apple.com/design/human-interface-guidelines/materials)、[Apple Layout](https://developer.apple.com/design/human-interface-guidelines/layout)。
