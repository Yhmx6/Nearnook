const fs = require("node:fs"),
  path = require("node:path"),
  net = require("node:net"),
  assert = require("node:assert/strict");
const evidence = process.env.WHALECHAT_UI_EVIDENCE || "build/milestone-b";
const [port, dir] = process.argv.slice(2),
  sleep = (ms) => new Promise((r) => setTimeout(r, ms));
async function until(fn, msg) {
  for (let i = 0; i < 100; i++) {
    let v = await fn();
    if (v) return v;
    await sleep(100);
  }
  throw Error("未满足 " + msg);
}
(async () => {
  let socket, server;
  const checks = [];
  try {
    let url = await until(async () => {
      try {
        return (
          await (await fetch("http://127.0.0.1:" + port + "/json/list")).json()
        ).find((t) => t.url.startsWith("https://ui.whalechat.test/index"))
          ?.webSocketDebuggerUrl;
      } catch {}
    }, "正式虚拟主机");
    socket = new WebSocket(url);
    await new Promise((r, j) => {
      socket.onopen = r;
      socket.onerror = j;
    });
    let id = 0;
    const waits = new Map(),
      errors = [];
    socket.onmessage = (e) => {
      let m = JSON.parse(e.data);
      if (m.id) {
        waits.get(m.id)?.(m);
        waits.delete(m.id);
      }
      if (m.method === "Runtime.exceptionThrown")
        errors.push(
          m.params.exceptionDetails.exception?.description ||
            m.params.exceptionDetails.text,
        );
    };
    function call(method, params) {
      let n = ++id;
      return new Promise((r) => {
        waits.set(n, r);
        socket.send(JSON.stringify({ id: n, method, params }));
      });
    }
    async function run(expression) {
      let m = await call("Runtime.evaluate", {
        expression,
        returnByValue: true,
        awaitPromise: true,
      });
      if (m.result?.exceptionDetails)
        throw Error(m.result.exceptionDetails.exception?.description);
      return m.result?.result?.value;
    }
    await call("Runtime.enable");
    await until(() => run('!!document.querySelector("#draft")'), "聊天界面");
    await run(
      `window.T={click:t=>{let el=[...document.querySelectorAll('button')].find(b=>b.innerText.trim()===t&&!b.disabled&&b.getClientRects().length);if(!el)return false;el.click();return true},set:(s,v)=>{let e=document.querySelector(s);if(!e)return false;e.value=v;e.dispatchEvent(new Event('input',{bubbles:true}));return true},cmd:(action,targetId,expectedRevision,payload,req)=>new Promise(resolve=>{let requestId=req||crypto.randomUUID();function cb(e){if(e.data.requestId===requestId){chrome.webview.removeEventListener('message',cb);resolve(e.data)}}chrome.webview.addEventListener('message',cb);chrome.webview.postMessage({requestId,action,targetId,expectedRevision,payload})})}`,
    );
    const click = (t) =>
        until(() => run("T.click(" + JSON.stringify(t) + ")"), t),
      set = (s, v) =>
        until(
          () =>
            run("T.set(" + JSON.stringify(s) + "," + JSON.stringify(v) + ")"),
          s,
        ),
      visible = (t) =>
        until(
          () =>
            run("document.body.innerText.includes(" + JSON.stringify(t) + ")"),
          t,
        ),
      check = (t) => {
        checks.push(t);
        console.log("PASS " + t);
      },
      cmd = (a, i = "", r = "", p = {}, req = null) =>
        run("T.cmd(" + [a, i, r, p, req].map(JSON.stringify).join(",") + ")");
    assert(
      await run(
        "document.querySelectorAll('.person').length===9 && !document.querySelector('.demo-banner') && !performance.getEntriesByType('resource').some(r=>r.name.endsWith('/app.js'))",
      ),
    );
    check("宿主九角色与真实空存档");
    const initialWindowLabel=await run("document.querySelector('[data-window=maximize]').title");
    await run("document.querySelector('[data-window=maximize]').click()");
    await until(() => run("document.querySelector('[data-window=maximize]').title!=="+JSON.stringify(initialWindowLabel)), "最大化和还原标题");
    await run("document.querySelector('[data-window=maximize]').click()");
    await until(() => run("document.querySelector('[data-window=maximize]').title==="+JSON.stringify(initialWindowLabel)), "恢复启动窗口状态");
    check("窗口控制图标随真实窗口状态切换");
    let tree = await call("DOM.getDocument", {});
    let photoInput = await call("DOM.querySelector", {
      nodeId: tree.result.root.nodeId,
      selector: "#photo-input",
    });
    await call("DOM.setFileInputFiles", {
      nodeId: photoInput.result.nodeId,
      files: ["mountain.jpg", "train.jpg"].map((n) =>
        path.resolve("design/companion-ui/assets", n),
      ),
    });
    await until(
      () => run("document.querySelectorAll('.attachments img').length===2"),
      "两张待发图片",
    );
    let pics = await run(
      "Array.from(document.querySelectorAll('.attachments img'),img=>img.src)",
    );
    await set("#draft", "草稿甲");
    await click("Claude娘\n预览中");
    await visible("尚未接入会话");
    await click("鲸鱼娘\n当前会话");
    assert.equal(await run('document.querySelector("#draft").value'), "草稿甲");
    assert.deepEqual(
      await run(
        "Array.from(document.querySelectorAll('.attachments img'),img=>img.src)",
      ),
      pics,
    );
    await click("移除第1张");
    await until(
      () => run("document.querySelectorAll('.attachments img').length===1"),
      "移除单张",
    );
    assert.equal(
      await run("document.querySelector('.attachments img').src"),
      pics[1],
    );
    await set("#draft", "这是我今天分享的列车照片。");
    await click("发送");
    await until(() => run("Array.from(document.querySelectorAll('.messages img')).some(img=>img.src.startsWith('https://media.whalechat.test/') && img.naturalWidth>0)"), "真实媒体虚拟主机渲染");
    check("外置照片发送落盘与虚拟主机解码");
    check("角色预览保留草稿与双图顺序，单张移除");
    await set("#draft", "记进日记：窗台记录紫色石子");
    await click("发送");
    await visible("好，我把");
    await click("手记");
    await visible("窗台记录紫色石子");
    await click("查看原话");
    await until(
      () =>
        run(
          "document.querySelector('.located')?.textContent.includes('紫色石子')",
        ),
      "来源定位",
    );
    check("发送落盘、手记、稳定来源定位");
    await click("记忆");
    await click("新增记录");
    await set("#detail [name=name]", "测试石子");
    await set("#detail [name=value]", "圆形");
    await click("保存记录");
    await visible("圆形");
    await click("更正");
    await set("#detail [name=value]", "扁圆");
    await click("保存更正");
    await visible("扁圆");
    await click("更正");
    let m = (await cmd("page", "memory")).statePatch.records.find(
      (x) => x.name === "测试石子",
    );
    await cmd("memoryEdit", m.id, String(m.Revision), { value: "新版本" });
    await set("#detail [name=value]", "旧表单草稿");
    await click("保存更正");
    await visible("版本冲突");
    assert.equal(
      await run('document.querySelector("#detail [name=value]").value'),
      "旧表单草稿",
    );
    await run('document.querySelector("#detail").close()');
    check("原位修订及过期版本拦截");
    await click("她");
    await click("临时角色");
    await click("进入角色");
    await click("暂停角色");
    await click("继续角色");
    await visible("暂停角色");
    await click("退出角色");
    await visible("进入角色");
    check("角色进入、暂停、继续与退出");
    await click("人格设定");
    await set("[name=Nature]", "平静且好奇");
    await click("保存人格设定");
    await until(
      async () => (await cmd("page", "her")).statePatch.Nature === "平静且好奇",
      "人格修订",
    );
    check("人格设定写入会话");
    await click("设置");
    await click("开启安静模式");
    await visible("退出安静模式");
    await set("[name=value]", "窗边的石子");
    await set("[name=minutes]", "45");
    await click("创建约定");
    await visible("修改约定");
    await click("取消约定");
    await visible("创建约定");
    check("安静模式与回访创建取消");
    await click("聊天");
    await run(
      "document.dispatchEvent(new KeyboardEvent('keydown',{key:'f',ctrlKey:true,bubbles:true}))",
    );
    await set("#query", "紫色石子");
    await click("日记");
    await until(
      () => run("!!document.querySelector('#results button')"),
      "日记搜索",
    );
    await run("document.querySelector('#results button').click()");
    await until(
      () =>
        run(
          "document.querySelector('.located')?.textContent.includes('紫色石子')",
        ),
      "精确来源",
    );
    await click("返回全局搜索");
    assert.equal(
      await run("document.querySelector('#query').value"),
      "紫色石子",
    );
    check("分类搜索与回到搜索结果");
    await click("聊天");
    const archivePath=path.join(dir,"conversation.json");
    const failedLine="记进日记：雨后把白色棋子放回盒子。";
    await set("#draft",failedLine);
    const originalMode=fs.statSync(archivePath).mode;
    try {
      fs.chmodSync(archivePath,0o444);
      await click("发送"); await visible("重试保存");
      assert(await run("(()=>{const e=document.querySelector('#issue'),r=e.getBoundingClientRect();return e.textContent && r.top>=0 && r.bottom<=innerHeight})()"));
      assert.equal(await run("document.querySelector('#draft').value"),failedLine);
      assert(!fs.readFileSync(archivePath,"utf8").includes(failedLine));
    } finally { fs.chmodSync(archivePath,originalMode); }
    await click("重试保存");await until(()=>fs.readFileSync(archivePath,"utf8").includes(failedLine),"重试落盘");
    check("写入失败保留草稿，重试保存同一轮");
    let receipt = await cmd(
      "addMemory",
      "",
      "",
      { kind: "偏好", name: "纸质", value: "磨砂" },
      "e2e-retry",
    );
    assert(receipt.ok);
    assert(
      (
        await cmd(
          "addMemory",
          "",
          "",
          { kind: "偏好", name: "纸质", value: "磨砂" },
          "e2e-retry",
        )
      ).ok,
    );
    assert(
      !(
        await cmd(
          "addMemory",
          "",
          "",
          { kind: "偏好", name: "纸质", value: "亮面" },
          "e2e-retry",
        )
      ).ok,
    );
    check("重复请求幂等与重复标识冲突");
    await click("设置");
    await click("模型与设备");
    await until(
      () => run('!!document.querySelector("[name=url]")'),
      "模型表单",
    );
    let connections = [];
    server = net.createServer((s) => {
      connections.push(s);
      s.on("error", () => {});
    });
    await new Promise((r) => server.listen(0, "127.0.0.1", r));
    let base = "https://127.0.0.1:" + server.address().port;
    await set("[name=url]", base);
    await set("[name=modelName]", "custom-vision");
    await set("[name=key]", "isolated-milestone-test");
    await set("[name=protocol]", "anthropic");
    await run('document.querySelector("[name=enabled]").checked=true');
    await click("保存模型设置");
    await until(
      async () =>
        fs.existsSync(path.join(dir, "model-settings.json")) &&
        JSON.parse(
          fs
            .readFileSync(path.join(dir, "model-settings.json"), "utf8")
            .replace(/^\\uFEFF/, ""),
        ).Protocol === "anthropic",
      "保存协议",
    );
    let cfg = await cmd("page", "settings");
    assert(
      cfg.statePatch.model.HasKey &&
        !JSON.stringify(cfg).includes("isolated-milestone-test"),
    );
    check("模型设置与密钥隔离");
    await click("聊天");
    await set("#draft", "讲一段关于海风的故事");
    await click("发送");
    await click("停止");
    await until(
      () => run("document.querySelector('#draft')?.readOnly===false"),
      "取消",
    );
    assert.equal(
      await run("document.querySelector('#draft').value"),
      "讲一段关于海风的故事",
    );
    assert(
      !fs
        .readFileSync(path.join(dir, "conversation.json"), "utf8")
        .includes("讲一段关于海风的故事"),
    );
    assert(await run("!document.querySelector('#issue').textContent && document.querySelector('#send').textContent==='发送'"));
    check("发送中断且保留草稿");
    connections.forEach((s) => s.destroy());
    await click("设置");
    await click("外观");
    await until(
      () => run('!!document.querySelector("[data-opt=tint]")'),
      "外观表单",
    );
    await run(
      "document.querySelector('[data-opt=tint]').value=82;document.querySelector('[data-opt=tint]').dispatchEvent(new Event('input'))",
    );
    assert.equal(
      await run("JSON.parse(localStorage.getItem('hostOptics')).tint"),
      82,
    );
    check("玻璃设置持久化");
    await click("聊天");
    await run(
      "document.querySelector('#draft').value='拼音还没选词';document.querySelector('#draft').dispatchEvent(new Event('input'))",
    );
    await run(
      "document.querySelector('#draft').dispatchEvent(new KeyboardEvent('keydown',{key:'Enter',isComposing:true,bubbles:true}))",
    );
    assert.equal(
      await run("document.querySelector('#send').textContent==='停止'"),
      false,
    );
    fs.mkdirSync(evidence, { recursive: true });
    for (let w of [1100, 440]) {
      await call("Emulation.setDeviceMetricsOverride", {
        width: w,
        height: 780,
        deviceScaleFactor: 1,
        mobile: false,
      });
      await sleep(150);
      assert(await run("document.querySelectorAll('.host-bar button[aria-label] svg').length===3"));
      assert(await run("getComputedStyle(document.querySelector('.chat-scroll'),'::-webkit-scrollbar').width==='6px'"));
      let shot = await call("Page.captureScreenshot", { format: "png" });
      fs.writeFileSync(
        path.join(evidence, "host-" + w + ".png"),
        Buffer.from(shot.result.data, "base64"),
      );
      assert(await run("document.documentElement.scrollWidth<=innerWidth"));
    }
    check("两种宽度与输入法回车");
    await call("Emulation.clearDeviceMetricsOverride", {});
    await click("设置");
    await click("数据与高级");
    await click("打开原生诊断工作台");
    check("诊断命令经真实桥接发送");
    assert.deepEqual(errors, []);
    check("WebView2 无脚本异常");
    fs.mkdirSync(evidence, { recursive: true });
    fs.writeFileSync(
      path.join(evidence,"Acceptance.json"),
      JSON.stringify({ dir, checks }, null, 2),
    );
  } finally {
    socket?.close();
    server?.close();
  }
})().catch((e) => {
  console.error(e);
  process.exit(1);
});
