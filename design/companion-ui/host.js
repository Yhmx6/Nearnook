(function () {
  "use strict";
  const $ = (s) => document.querySelector(s),
    web = window.chrome.webview,
    chars = [
      "鲸鱼娘",
      "Claude娘",
      "ChatGPT娘",
      "Kimi娘",
      "千问娘",
      "Gemini娘",
      "Grok娘",
      "智谱GLM娘",
      "Seed娘",
    ];
  const groups = {
      chat: ["聊天"],
      books: ["日记", "照片", "阅读"],
      her: ["近况", "成长", "画像", "人格设定", "临时角色"],
      memory: ["记住的内容", "关联星图", "上次回复的依据"],
      settings: ["相处方式", "模型与设备", "外观", "数据与高级"],
      search: ["全部", "聊天", "日记", "照片", "阅读"],
    },
    names = {
      chat: "聊天",
      her: "她",
      books: "手记",
      memory: "记忆",
      settings: "设置",
      search: "全局搜索",
    };
  const esc = (x) =>
    String(x ?? "").replace(
      /[&<>"']/g,
      (c) =>
        ({
          "&": "&amp;",
          "<": "&lt;",
          ">": "&gt;",
          '"': "&quot;",
          "'": "&#39;",
        })[c],
    );
  const handlers = new Map();
  let serial = 0;
  function releaseHandlers() {
    const live = new Set(
      Array.from(
        document.querySelectorAll("[data-click]"),
        (e) => +e.dataset.click,
      ),
    );
    for (const id of handlers.keys()) if (!live.has(id)) handlers.delete(id);
  }
  setInterval(releaseHandlers, 15000);
  function btn(label, fn, cls = "outlined") {
    let key = ++serial;
    handlers.set(key, fn);
    return `<button type="button" class="${cls}" data-click="${key}">${esc(label)}</button>`;
  }
  document.addEventListener("click", async (e) => {
    const b = e.target.closest("[data-click]");
    if (!b || b.disabled) return;
    b.disabled = true;
    try {
      await handlers.get(+b.dataset.click)?.();
    } catch (e) {
      notice(e.message);
    } finally {
      b.disabled = false;
    }
  });
  let diaryDay = "";
  let page = "chat",
    sub = "聊天",
    person = 0,
    editor = {},
    hist = { messages: [], options: [] },
    data = {},
    draft = "",
    query = "",
    found = [],
    back = null,
    epoch = 0,
    filter = "全部",
    direction = false,
    sending = false,
    olderBusy = false;
  const pending = new Map();
  function cmd(
    action,
    targetId = "",
    expectedRevision = "",
    payload = {},
    files = null,
  ) {
    let requestId = crypto.randomUUID();
    return new Promise((resolve, reject) => {
      pending.set(requestId, { resolve, reject });
      let message = {
        requestId,
        action,
        targetId,
        expectedRevision: String(expectedRevision ?? ""),
        payload: Object.fromEntries(
          Object.entries(payload).map(([k, v]) => [k, String(v ?? "")]),
        ),
      };
      if (files) web.postMessageWithAdditionalObjects(message, files);
      else web.postMessage(message);
    });
  }
  function notice(s) {
    $("#toast").textContent = s;
    $("#toast").hidden = !s;
    clearTimeout(notice.timer);
    notice.timer = setTimeout(() => ($("#toast").hidden = true), 4000);
  }
  function dialog(title, body) {
    $("#detail-title").textContent = title;
    $("#detail-body").innerHTML = body;
    if (!$("#detail").open) $("#detail").showModal();
  }
  $("#close-detail").innerHTML = icon("close");
  $("#close-detail").onclick = () => $("#detail").close();
  const field = (n, label, val = "", type = "text") =>
    `<label class="field"><span>${esc(label)}</span><input name="${esc(n)}" type="${type}" value="${esc(val)}"></label>`;
  const check = (n, label, on) =>
    `<label class="field-inline"><input name="${esc(n)}" type="checkbox" ${on ? "checked" : ""}>${esc(label)}</label>`;
  const select = (n, label, options, val) =>
    `<label class="field"><span>${esc(label)}</span><select name="${n}">${options.map(([v, l]) => `<option value="${v}" ${String(val) === v ? "selected" : ""}>${esc(l)}</option>`).join("")}</select></label>`;
  function form() {
    const values = {};
    document
      .querySelectorAll("#main [name],#detail[open] [name]")
      .forEach(
        (i) => (values[i.name] = i.type === "checkbox" ? i.checked : i.value),
      );
    return values;
  }
  const section = (title, body) =>
    `<section class="section"><h3>${esc(title)}</h3>${body || '<p class="muted">这里还没有记录。</p>'}</section>`;
  const lines = (arr) =>
    arr
      .filter(Boolean)
      .map((s) => `<p>${esc(s)}</p>`)
      .join("");
  const image = (src, label) =>
    src
      ? `<button class="photo-inline" data-image="${esc(src)}"><img src="${esc(src)}" alt="${esc(label)}"></button>`
      : "";
  document.addEventListener("click", (e) => {
    let el = e.target.closest("[data-image]");
    if (el) {
      dialog(
        "查看照片",
        `<div class="image-viewport"><img class="detail-photo" src="${esc(el.dataset.image)}"></div>` +
          btn("放大 / 还原", () =>
            $(".detail-photo").classList.toggle("zoomed"),
          ),
      );
    }
  });
  let opts = {
    tint: 70,
    bend: 20,
    frost: 1,
    read: false,
    wall: "assets/mountain.jpg",
    ...JSON.parse(localStorage.getItem("hostOptics") || "{}"),
  };
  function optics() {
    document.body.classList.toggle("high-readability", opts.read);
    document.body.style.setProperty("--host-frost", opts.frost * 3 + "px");
    document.documentElement.style.setProperty(
      "--host-wall",
      `url("${opts.wall}")`,
    );
    window.dispatchEvent(new CustomEvent("whale-optics", { detail: opts }));
    cmd("material", "", "", {
      tint: opts.tint,
      frost: opts.frost,
      bend: opts.bend,
    }).catch((e) => notice(e.message));
  }
  function windowIcons(maximized) {
    const controls = {
      minimize: ["最小化", "M3 9h10"],
      maximize: maximized ? ["还原窗口", "M5 5V2h9v9h-3 M2 5h9v9H2z"] : ["最大化", "M3 3h10v10H3z"],
      close: ["关闭", "M3 3l10 10 M13 3L3 13"]
    };
    for (const button of document.querySelectorAll("[data-window]")) {
      const [label, d] = controls[button.dataset.window];
      button.title = label;
      button.setAttribute("aria-label", label);
      button.innerHTML = '<svg aria-hidden="true" viewBox="0 0 16 16"><path d="' + d + '"/></svg>';
    }
  }
  function chrome() {
    const banner = $(".demo-banner");
    banner.className = "host-bar";
    banner.innerHTML = '<strong>念隅 · Nearnook</strong><span></span>';
    for (const action of ["minimize", "maximize", "close"]) {
      const button = document.createElement("button");
      button.dataset.window = action;
      button.onclick = () => cmd("window", action).catch(e => notice(e.message));
      banner.append(button);
    }
    windowIcons(false);
    $("#glass-settings")?.remove();
    $(".brand").onclick = (e) => {
      e.preventDefault();
      nav("chat");
    };
  }
  function shell() {
    $("#primary-nav").innerHTML = ["chat", "books", "her"]
      .map((k) => btn(names[k], () => nav(k), page === k ? "active" : ""))
      .join("");
    $("#secondary-nav").innerHTML = ["memory", "settings"]
      .map((k) => btn(names[k], () => nav(k), page === k ? "active" : ""))
      .join("");
    document
      .querySelectorAll("#primary-nav button,#secondary-nav button")
      .forEach((b, i) =>
        b.insertAdjacentHTML(
          "afterbegin",
          icon(["chat", "book", "her", "memory", "settings"][i]),
        ),
      );
    let list = `<div class="index-head"><h2>${esc(names[page])}</h2></div>`;
    if (page === "chat") {
      list += btn("搜索聊天与手记", () => nav("search"), "search-trigger");
      chars.forEach((name, i) => {
        const k = ++serial;
        handlers.set(k, () => {
          person = i;
          nav("chat");
        });
        list += `<button class="person ${person === i ? "active" : ""}" data-click="${k}"><span class="avatar"><img src="assets/avatar-${i}.png" alt=""></span><span><strong>${name}</strong><small>${i ? "预览中" : "当前会话"}</small></span></button>`;
      });
    } else
      list += groups[page]
        .map((t) =>
          btn(
            t,
            () => nav(page, t),
            "index-row text-only " + (sub === t ? "active" : ""),
          ),
        )
        .join("");
    if (page === "books" && sub === "日记" && data.diary)
      list +=
        btn(
          "全部日期",
          () => {
            diaryDay = "";
            renderPage();
          },
          "index-row",
        ) +
        [...new Set(data.diary.map((x) => x.Day))]
          .map((day) =>
            btn(
              day,
              () => {
                diaryDay = day;
                renderPage();
              },
              "index-row",
            ),
          )
          .join("");
    $("#index").innerHTML = list;
    document.body.classList.remove("show-index");
  }
  function header(title, subtitle = "") {
    return `<header class="page-header">${btn("目录", () => document.body.classList.toggle("show-index"), "mobile-index")}<div class="header-title"><h2>${esc(title)}</h2><small>${esc(subtitle)}</small></div></header>`;
  }
  async function nav(p, t) {
    const seq = ++epoch;
    page = p;
    if (editor.mode)
      cmd(
        "surface",
        p === "chat" && person === 0 ? "chat" : p === "chat" ? "preview" : p,
      );
    sub = t || groups[p][0];
    shell();
    if (p === "chat") {
      renderChat();
      return;
    }
    if (p === "search") {
      renderSearch();
      return;
    }
    $("#main").innerHTML =
      header(sub) + '<div class="page-scroll">正在读取…</div>';
    const snapshot = await cmd("page", p);
    if (seq !== epoch) return;
    data = snapshot;
    shell();
    renderPage();
  }
  async function act(a, id, rev, p) {
    const origin = epoch;
    await cmd(a, id, rev, p);
    if (origin !== epoch) return;
    if ($("#detail").open) $("#detail").close();
    notice("已保存");
    await nav(page, sub);
  }
  async function locate(id) {
    if (!id) return notice("没有关联的聊天原话");
    let h = await cmd("locate", id);
    back = [page, sub];
    person = 0;
    hist = h;
    await nav("chat");
    requestAnimationFrame(() => {
      let row = document.getElementById("msg-" + id);
      row?.scrollIntoView({ block: "center" });
      row?.classList.add("located");
    });
  }
  const source = (id) => (id ? btn("查看原话", () => locate(id)) : "");
  async function openLeaf(tab, id) {
    await nav("books", tab);
    let leaf = document.getElementById("leaf-" + id);
    if (leaf) {
      leaf.scrollIntoView({ block: "center" });
      leaf.classList.add("located");
    } else notice("这页手记已不可用。");
  }
  function renderChat() {
    if (person) {
      $("#main").innerHTML =
        header(chars[person]) +
        `<div class="empty preview-hero"><img width="88" src="assets/avatar-${person}.png" alt=""><h2>${chars[person]}</h2><p>预览中 · 尚未接入会话</p></div>`;
      return;
    }
    $("#main").innerHTML =
      header("鲸鱼娘") +
      '<div id="scope"></div>' +
      (back
        ? btn(
            "返回" + names[back[0]],
            () => {
              let dest = back;
              back = null;
              return nav(...dest);
            },
            "return-bar",
          )
        : "") +
      '<div class="chat-scroll"><div class="messages"></div></div><button id="unread" hidden>有新消息 ↓</button><div class="composer-wrap"><div id="issue" role="status"></div><div class="composer"><div class="attachments"></div><textarea id="draft" aria-label="聊天输入框" placeholder="和鲸鱼娘说说今天…"></textarea><div class="composer-tools">' +
      btn("添加照片", () =>
        web.postMessageWithAdditionalObjects
          ? $("#photo-input").click()
          : cmd("photo"),
      ) +
      '<button id="send" class="primary send">发送</button></div></div></div>';
    $("#draft").oncompositionstart = () =>
      cmd("composition", "", "", { active: true });
    $("#draft").oncompositionend = () =>
      cmd("composition", "", "", { active: false });
    $("#draft").value = draft;
    $("#draft").oninput = (e) => {
      draft = e.target.value;
      cmd("handoff", "", "", { text: draft });
    };
    $("#draft").onkeydown = (e) => {
      if (
        e.key === "Enter" &&
        !e.shiftKey &&
        !e.isComposing &&
        e.keyCode !== 229
      ) {
        e.preventDefault();
        send();
      }
    };
    $("#send").onclick = () => send();
    $("#unread").onclick = () => {
      let s = $(".chat-scroll");
      s.scrollTop = s.scrollHeight;
      $("#unread").hidden = true;
    };
    updateEditor();
    showHistory(true);
  }
  async function send(key, revision) {
    if (editor.busy) return cmd("cancel");
    if (sending || (!key && !draft.trim() && !editor.photos?.length)) return;
    sending = true;
    let text = draft;
    try {
      await cmd(key ? "pick" : "send", key || "", revision || "", {
        text,
        roleToken: editor.role?.token || "none",
        outside: $("#outside")?.checked || false,
      });
      draft = "";
      if ($("#draft")) $("#draft").value = "";
    } catch (e) {
      if (!editor.notice || editor.cancelled || e.message !== editor.notice) notice(e.message || "发送未完成");
    } finally {
      sending = false;
      updateEditor();
    }
  }
  function updateEditor() {
    if (!$("#draft")) return;
    $("#send").textContent = editor.busy
      ? "停止"
      : editor.savePending
        ? "重试保存"
        : editor.notice && !editor.cancelled
          ? "重试发送"
          : "发送";
    $("#draft").readOnly = !!editor.busy || sending;
    $("#issue").textContent = editor.cancelled ? "" : editor.notice || "";
    $(".header-title small").textContent = [
      editor.mode,
      editor.quiet ? "安静模式" : editor.activity,
    ]
      .filter(Boolean)
      .join(" · ");
    let r = editor.role,
      old = $("#outside")?.checked;
    $("#scope").innerHTML =
      r && r.status !== "ended"
        ? `<div class="scope-bar">${esc(r.name)} · ${r.status === "active" ? "扮演中" : "已暂停"} <label><input id="outside" type="checkbox" ${old ? "checked" : ""}>戏外交流</label>` +
          btn(r.status === "active" ? "暂停" : "继续", () =>
            cmd("role", r.status === "active" ? "pause" : "resume", r.token),
          ) +
          btn("退出", () => cmd("role", "end", r.token)) +
          "</div>"
        : "";
    $(".attachments").innerHTML = (editor.photos || [])
      .map(
        (p, i) =>
          image(p, "待发照片") +
          btn("移除第" + (i + 1) + "张", () => cmd("removePhoto", String(i))),
      )
      .join("");
  }
  async function earlier() {
    if (olderBusy || !hist.older) return;
    olderBusy = true;
    try {
      hist = await cmd("older");
      showHistory(false);
    } finally {
      olderBusy = false;
    }
  }
  function showHistory(initial) {
    const scroll = $(".chat-scroll");
    if (!scroll) return;
    const old = Array.from(scroll.querySelectorAll(".message")).find(
        (e) =>
          e.getBoundingClientRect().bottom > scroll.getBoundingClientRect().top,
      ),
      top = old?.getBoundingClientRect().top;
    const bottom =
        scroll.scrollHeight - scroll.scrollTop - scroll.clientHeight < 75,
      tail = scroll.querySelector(".message:last-child")?.id;
    $(".messages").innerHTML =
      (hist.older ? btn("加载更早的消息", earlier) : "") +
      hist.messages
        .map(
          (m) =>
            `<article id="msg-${esc(m.id)}" class="message ${m.Mine ? "mine" : ""}"><div class="message-content"><small>${esc(m.date)} · ${m.Mine ? "你" : m.Proactive ? "鲸鱼娘 · 主动分享" : "鲸鱼娘"}${m.scope === "roleplay" ? " · 剧情" : ""}</small><div class="bubble">${esc(m.Text)}${m.photos.map((p) => image(p, "聊天照片")).join("")}</div>${m.ReadingLink ? btn("阅读短笺", () => openLeaf("阅读", m.ReadingLink)) : ""}${m.JournalLink ? btn("打开相册", () => openLeaf("照片", m.JournalLink)) : ""}</div></article>`,
        )
        .join("") +
      (hist.options || [])
        .map(
          (o) =>
            btn(o.Label || "选择这张照片", () => send(o.Key, hist.question)) +
            image(o.src, "候选照片"),
        )
        .join("");
    if (initial || (bottom && !olderBusy))
      scroll.scrollTop = scroll.scrollHeight;
    else if (old) {
      let item = document.getElementById(old.id);
      if (item) scroll.scrollTop += item.getBoundingClientRect().top - top;
      if (
        !olderBusy &&
        tail !== scroll.querySelector(".message:last-child")?.id
      )
        $("#unread").hidden = false;
    }
    scroll.onscroll = () => {
      if (
        scroll.scrollTop < 1 &&
        hist.older &&
        scroll.scrollHeight > scroll.clientHeight
      )
        earlier();
    };
  }
  function renderSearch() {
    $("#main").innerHTML =
      header("搜索聊天与手记") +
      `<div class="page-scroll"><label class="field">关键词<input id="query" value="${esc(query)}"></label><div id="results"></div></div>`;
    $("#query").oninput = (e) => {
      query = e.target.value;
      search();
    };
    $("#query").focus();
    search();
  }
  async function search() {
    const q = query,
      k = sub;
    found = q ? await cmd("search", "", "", { q, kind: k }) : [];
    if (page !== "search" || q !== query || sub !== k) return;
    $("#results").innerHTML =
      found
        .map((r) => btn(r.type + " · " + r.text, () => locate(r.id), "result"))
        .join("") || (q ? "没有找到对应记录。" : "输入关键词查找原话。");
  }
  function books(d) {
    if (sub === "日记")
      return d.diary
        .filter((x) => !diaryDay || x.Day === diaryDay)
        .map((x) =>
          section(
            x.Day + " · " + x.Heading,
            lines([x.Body]) +
              source(x.chatId) +
              btn("移除日记段落", () =>
                dialog(
                  "移除这段日记？",
                  lines(["聊天原话仍然保留。"]) +
                    btn("确认移除", () =>
                      act("diaryRemove", x.SourceId, x.revision),
                    ),
                ),
              ),
          ),
        )
        .join("");
    if (sub === "照片")
      return d.album
        .map(
          (x) =>
            '<div id="leaf-' +
            esc(x.id) +
            '">' +
            section(
              x.Title,
              image(x.src, x.Title) +
                lines([
                  x.date,
                  x.Caption,
                  x.held ? "已暂停主动谈起" : "允许主动谈起",
                ]) +
                source(x.source) +
                btn(x.held ? "恢复主动谈起" : "暂停主动谈起", () =>
                  act("photoPolicy", x.key, "", {
                    source: x.source,
                    value: !x.held,
                  }),
                ),
            ) +
            "</div>",
        )
        .join("");
    return (
      section(
        "阅读分享",
        lines([
          d.discovery,
          d.muted ? "已暂停分享" : d.daily ? "每天分享" : "偶尔分享",
        ]) +
          ["daily", "occasionally", d.muted ? "open" : "pause"]
            .map((v, i) =>
              btn(["每天", "偶尔", d.muted ? "恢复分享" : "暂停分享"][i], () =>
                act("reading", "", "", { value: v }),
              ),
            )
            .join(""),
      ) +
      d.reading
        .map(
          (x) =>
            '<div id="leaf-' +
            esc(x.id) +
            '">' +
            section(
              x.title,
              lines([x.date, x.Quote, x.Feeling]) + source(x.chatId),
            ) +
            "</div>",
        )
        .join("")
    );
  }
  function her(d) {
    if (sub === "近况")
      return (
        section(
          "近况",
          lines([
            d.Thought,
            "心情 " + d.Mood + "/10",
            d.quiet ? "安静模式" : "可主动分享",
            d.ThinkingEnabled ? "思考输出开启" : "思考输出关闭",
            d.due?.topic,
          ]),
        ) +
        section(
          "心愿",
          lines(
            d.wishes.map((w) =>
              [w.WishTopic, w.WishQuote, w.WishState]
                .filter(Boolean)
                .join(" · "),
            ),
          ),
        ) +
        "<details><summary>活动轨迹</summary>" +
        lines(d.trace.map((t) => t.Reason + " " + (t.Outcome || ""))) +
        "</details>"
      );
    if (sub === "画像")
      return (
        section("她怎样看自己", lines([d.Self])) +
        section(
          "她眼中的你",
          lines([d.Impression, d.Relationship]) +
            d.reflections
              .map((n) =>
                section(
                  n.statement,
                  lines([n.reason]) +
                    n.sources
                      .map((s) => lines([s.Text]) + source(s.id))
                      .join(""),
                ),
              )
              .join("") +
            d.profileSources
              .map((s) => lines([s.Text]) + source(s.id))
              .join("") +
            btn("核对记忆与来源", () => nav("memory")),
        )
      );
    if (sub === "人格设定")
      return (
        ["Name", "Identity", "Nature", "Voice", "Self", "Interests", "Values"]
          .map((k, i) =>
            field(
              k,
              [
                "名字",
                "身份",
                "性格",
                "表达习惯",
                "自我画像",
                "兴趣",
                "价值取向",
              ][i],
              d[k],
            ),
          )
          .join("") +
        check("Enabled", "允许缓慢成长", d.Enabled) +
        d.dimensions
          .map((k, i) =>
            check(
              k,
              "锁定" + ["主动性", "直接表达", "探索", "分享"][i],
              d.LockedDimensions.includes(k),
            ),
          )
          .join("") +
        btn(
          "保存人格设定",
          () => act("profile", "", d.ProfileRevisionId, form()),
          "primary",
        ) +
        btn("应用 DeepSeek娘预设", () => act("preset", "", d.ProfileRevisionId))
      );
    if (sub === "临时角色") {
      let r = d.role;
      return section(
        r.status === "ended" ? "进入临时角色" : r.name,
        r.status === "ended"
          ? field("name", "名称", d.preset.Name) +
              field("identity", "身份", d.preset.Identity) +
              field("tone", "语气", d.preset.Tone) +
              field("rules", "规则", d.preset.Rules) +
              btn(
                "进入角色",
                () => act("role", "start", r.token, form()),
                "primary",
              )
          : btn(r.status === "active" ? "暂停角色" : "继续角色", () =>
              act("role", r.status === "active" ? "pause" : "resume", r.token),
            ) + btn("退出角色", () => act("role", "end", r.token)),
      );
    }
    let g = [...d.growth];
    if (direction) g.sort((a, b) => a.field.localeCompare(b.field));
    const op = (mode, id) => () =>
      act("growth", id, d.ProfileRevisionId, { op: mode });
    return (
      btn(direction ? "按时间查看" : "按方向查看", () => {
        direction = !direction;
        renderPage();
      }) +
      section("待观察", lines(d.pending)) +
      g
        .map(
          (x) =>
            `<details><summary>${esc((direction ? x.field + " · " : "") + x.Day + " " + x.field)}</summary>` +
            lines([
              x.Reason,
              x.Before + " → " + x.After,
              (x.Contexts || []).join("、"),
              x.CounterContext,
              x.effect?.Text,
            ]) +
            x.supports
              .map(
                (s) =>
                  lines([s.Text]) +
                  source(s.id) +
                  btn("排除依据", op("exclude", s.id)),
              )
              .join("") +
            (x.active
              ? btn("恢复到变化前", op("undo", x.Series)) +
                btn("否决", op("reject", x.Series)) +
                (x.effect && x.Stage === "trial"
                  ? btn("保留", op("approve", x.effect.id))
                  : "")
              : "") +
            "</details>",
        )
        .join("") +
      d.practice
        .map((x) =>
          section(
            "自我练习",
            lines([x.Note, x.Feedback]) +
              ["keep", "revise", "stop"]
                .map((v, i) =>
                  btn(["保留", "修订", "停止"][i], () =>
                    act("practice", x.id, x.Revision, { feedback: v }),
                  ),
                )
                .join(""),
          ),
        )
        .join("")
    );
  }
  function memory(d) {
    if (sub === "上次回复的依据")
      return d.basis
        .map((b) => section("引用", lines([b.text]) + source(b.id)))
        .join("");
    if (sub === "关联星图") {
      const xy = (x) => 50 + 42 * x;
      let pts = new Map(d.records.map((r) => [r.source, r]));
      return (
        `<svg class="sky" viewBox="0 0 100 100" aria-label="记忆关联星图">${d.edges
          .map(([a, b]) => {
            let p = pts.get(a),
              q = pts.get(b);
            return p && q
              ? `<line x1="${xy(p.x)}" y1="${xy(p.y)}" x2="${xy(q.x)}" y2="${xy(q.y)}"/>`
              : "";
          })
          .join(
            "",
          )}${d.records.map((r) => `<circle cx="${xy(r.x)}" cy="${xy(r.y)}" r="1.8"><title>${esc(r.name)}</title></circle>`).join("")}</svg>` +
        lines(d.records.map((r) => r.kind + " · " + r.name))
      );
    }
    let tabs = ["全部", "偏好", "长期", "永久", "近期", "已失效"]
      .map((v) =>
        btn(
          v,
          () => {
            filter = v;
            renderPage();
          },
          filter === v ? "primary" : "outlined",
        ),
      )
      .join("");
    return (
      tabs +
      btn("新增记录", () =>
        dialog(
          "新增记录",
          select(
            "kind",
            "类别",
            [
              ["永久", "永久"],
              ["偏好", "偏好"],
            ],
            "永久",
          ) +
            field("name", "名称") +
            field("value", "内容") +
            btn("保存记录", () => act("addMemory", "", "", form())),
        ),
      ) +
      (filter === "已失效"
        ? lines(d.expired.map((x) => x.date + " · 已失效"))
        : d.records
            .filter((x) => filter === "全部" || x.kind === filter)
            .map((x) =>
              section(
                x.name,
                lines([x.kind + " · " + x.date, x.value, x.quote]) +
                  (x.locatable ? source(x.source) : "") +
                  btn("更正", () =>
                    dialog(
                      "更正记忆",
                      field("value", "新内容", x.value) +
                        (x.kind === "偏好"
                          ? check("dislike", "不喜欢", x.Disliked)
                          : "") +
                        btn("保存更正", () =>
                          act("memoryEdit", x.id, x.Revision, form()),
                        ),
                    ),
                  ) +
                  btn("遗忘", () =>
                    dialog(
                      "确认遗忘",
                      lines([
                        x.name,
                        "引用这条消息的记录有 " +
                          x.impact +
                          " 条。依赖该事实的依据将失效。",
                      ]) +
                        btn("确认遗忘", () => act("forget", x.id, x.Revision)),
                    ),
                  ),
              ),
            )
            .join(""))
    );
  }
  function settingsPage(d) {
    let m = d.model;
    if (sub === "模型与设备") {
      const payload = () => ({ ...form(), model: form().modelName });
      return (
        check("enabled", "启用在线模型", m.Enabled) +
        select(
          "protocol",
          "接口协议",
          [
            ["auto", "自动识别"],
            ["openai", "OpenAI 兼容"],
            ["gemini", "Gemini 原生"],
            ["anthropic", "Claude 原生"],
          ],
          m.Protocol,
        ) +
        field("url", "API 地址", m.BaseUrl) +
        field("modelName", "模型名称", m.Model) +
        select(
          "vision",
          "图片识图",
          [
            ["auto", "自动"],
            ["true", "开启"],
            ["false", "关闭"],
          ],
          m.VisionEnabled ?? "auto",
        ) +
        field(
          "key",
          m.HasKey ? "密钥已保存，留空沿用" : "API 密钥",
          "",
          "password",
        ) +
        btn(
          "保存模型设置",
          () => act("model", "", m.revision, payload()),
          "primary",
        ) +
        btn("测试连接", async () =>
          notice(await cmd("testModel", "", "", payload())),
        ) +
        section(
          "本地 Qwen",
          lines([m.qwen]) + btn("打开安装程序", () => cmd("install")),
        )
      );
    }
    if (sub === "相处方式")
      return (
        section(
          "主动与思考",
          btn(d.quiet ? "退出安静模式" : "开启安静模式", () =>
            act("quiet", "", "", { value: !d.quiet }),
          ) +
            btn(m.ThinkingEnabled ? "关闭思考输出" : "开启思考输出", () =>
              act("thinking", "", "", { value: !m.ThinkingEnabled }),
            ),
        ) +
        section(
          "回访约定",
          lines([d.due?.time]) +
            field("value", "话题", d.due?.topic) +
            field("minutes", "距离现在的分钟数", "60", "number") +
            btn(d.due ? "修改约定" : "创建约定", () =>
              act("schedule", "", d.due?.id || "none", form()),
            ) +
            (d.due
              ? btn("取消约定", () => act("cancelDue", "", d.due.id))
              : ""),
        )
      );
    if (sub === "外观")
      return (
        ["tint", "bend", "frost"]
          .map(
            (k, i) =>
              `<label class="field">${["玻璃雾度", "边缘折射", "磨砂等级"][i]}<input data-opt="${k}" type="range" min="${i === 0 ? 64 : 0}" max="${[90, 30, 3][i]}" value="${opts[k]}"></label>`,
          )
          .join("") +
        check("read", "增强可读性", opts.read) +
        `<label class="field">壁纸<input type="file" id="wall" accept="image/png,image/jpeg,image/webp"></label>` +
        btn("恢复默认壁纸", () => saveOpt("wall", "assets/mountain.jpg"))
      );
    return (
      btn("导出最近五轮聊天", () => cmd("export")) +
      btn("打开原生诊断工作台", () => cmd("diagnostics"))
    );
  }
  function saveOpt(k, val) {
    let prev = opts[k];
    opts[k] = val;
    try {
      localStorage.setItem("hostOptics", JSON.stringify(opts));
      optics();
    } catch (e) {
      opts[k] = prev;
      notice("外观未保存，壁纸可能过大。");
    }
  }
  function renderPage() {
    let html =
      page === "books"
        ? books(data)
        : page === "her"
          ? her(data)
          : page === "memory"
            ? memory(data)
            : settingsPage(data);
    $("#main").innerHTML =
      header(sub) +
      `<div class="page-scroll"><div class="content">${html || '<p class="empty">这里还没有记录。</p>'}</div></div>`;
    if (page === "settings" && sub === "外观") {
      document
        .querySelectorAll("[data-opt]")
        .forEach((i) => (i.oninput = () => saveOpt(i.dataset.opt, +i.value)));
      $("[name=read]").onchange = (e) => saveOpt("read", e.target.checked);
      $("#wall").onchange = (e) => {
        let f = e.target.files[0];
        if (!f || !["image/png", "image/jpeg", "image/webp"].includes(f.type))
          return;
        let reader = new FileReader();
        reader.onload = () => saveOpt("wall", reader.result);
        reader.readAsDataURL(f);
      };
    }
  }
  web.addEventListener("message", ({ data: m }) => {
    if (m.kind === "result") {
      let task = pending.get(m.requestId);
      pending.delete(m.requestId);
      if (task)
        m.ok ? task.resolve(m.statePatch) : task.reject(Error(m.message));
      return;
    }
    if (m.kind === "history") {
      let next = m.history;
      if (next.delta) {
        let map = new Map(
          [...hist.messages, ...next.messages].map((r) => [r.id, r]),
        );
        next.messages = next.order.map((k) => map.get(k)).filter(Boolean);
      }
      hist = next;
      showHistory(false);
    }
    if (m.kind === "editor") {
      editor = m.editor;
      updateEditor();
    }
    if (m.kind === "windowState") windowIcons(m.maximized);
    if (m.kind === "notice") notice(m.text);
    if (m.kind === "navigate")
      nav({ desk: "memory", growth: "her" }[m.page] || m.page || "chat");
  });
  document.addEventListener("keydown", (e) => {
    if (e.ctrlKey && e.key.toLowerCase() === "f") {
      e.preventDefault();
      nav("search");
    }
  });
  $("#photo-input").onchange = async (e) => {
    let files = Array.from(e.target.files);
    e.target.value = "";
    if (!files.length) return;
    try {
      await cmd("attachFiles", "", "", {}, files);
    } catch (e) {
      notice(e.message);
    }
  };
  document.body.classList.add("hosted");
  chrome();
  nav("chat");
  cmd("ready").then(optics);
})();
