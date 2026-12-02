'use strict';

// Run through CaptureNearnookShowcase.ps1, which verifies HWND placement and CDP port ownership.
const assert = require('node:assert/strict');
const crypto = require('node:crypto');
const fs = require('node:fs');
const path = require('node:path');
const { setTimeout: delay } = require('node:timers/promises');

const port = Number(process.argv[2]);
const run = path.resolve(process.argv[3] || '.');
const showcase = path.resolve(__dirname, '../build/v40/t/showcase');
const brand = '念隅 · Nearnook';
const lastReply = '看见了。下次走到这里，我们就在最后一级台阶坐一会儿。';
const dayPhoto = '给你看，退潮以后，石阶下多出了一小片海滩。';
const captures = [];
let verifiedRun = false;

function readJson(file) {
  return JSON.parse(fs.readFileSync(file, 'utf8').replace(/^\uFEFF/, ''));
}

function validateRun() {
  assert.equal(path.dirname(run), showcase, 'Expected one isolated showcase run');
  for (const dir of [showcase, run, path.join(run, 'archive')]) {
    assert.equal(fs.realpathSync.native(dir).toLowerCase(), dir.toLowerCase(), 'Unexpected redirected directory');
  }
  const launch = readJson(path.join(run, 'launch.json'));
  assert.ok(Number.isInteger(port) && port > 0 && port < 65536 && launch.port === port);
  assert.ok(launch.pid > 0 && launch.webViewPid > 0, 'Missing launcher process verification');
  const messages = readJson(path.join(run, 'archive/conversation.json'));
  for (const text of [dayPhoto, lastReply]) assert.ok(messages.some(row => row.Text === text), 'Missing synthetic conversation');
  fs.mkdirSync(path.join(run, 'screens')); // Never reuse captures left by an earlier run.
  verifiedRun = true;
}

async function until(test, label, timeout = 12000) {
  const end = Date.now() + timeout;
  do {
    const value = await test();
    if (value) return value;
    await delay(80);
  } while (Date.now() < end);
  throw Error('Timed out waiting for ' + label);
}

async function connect() {
  const target = await until(async () => {
    let targets;
    try {
      const response = await fetch('http://127.0.0.1:' + port + '/json/list', { signal: AbortSignal.timeout(1000) });
      targets = await response.json();
    } catch { return false; }
    return targets.find(item => item.type === 'page' && item.url === 'https://ui.whalechat.test/index.html');
  }, 'the isolated desktop WebView', 24000);
  const address = new URL(target.webSocketDebuggerUrl);
  assert.equal(address.protocol, 'ws:');
  assert.equal(address.hostname, '127.0.0.1');
  assert.equal(Number(address.port), port);
  const socket = new WebSocket(address);
  await new Promise((resolve, reject) => {
    socket.addEventListener('open', resolve, { once: true });
    socket.addEventListener('error', () => reject(Error('WebView connection failed')), { once: true });
  });
  const pending = new Map();
  let sequence = 0;
  socket.onmessage = ({ data }) => {
    const reply = JSON.parse(data);
    const job = pending.get(reply.id);
    if (!job) return;
    clearTimeout(job.timer);
    pending.delete(reply.id);
    if (reply.error) job.reject(Error(reply.error.message));
    else job.resolve(reply.result);
  };
  socket.onclose = () => {
    for (const job of pending.values()) {
      clearTimeout(job.timer);
      job.reject(Error('WebView connection closed'));
    }
    pending.clear();
  };
  function call(method, params = {}) {
    const id = ++sequence;
    return new Promise((resolve, reject) => {
      const timer = setTimeout(() => {
        pending.delete(id);
        reject(Error('No WebView response to ' + method));
      }, 15000);
      pending.set(id, { timer, resolve, reject });
      socket.send(JSON.stringify({ id, method, params }));
    });
  }
  async function evaluate(expression) {
    const result = await call('Runtime.evaluate', { expression, returnByValue: true, awaitPromise: true });
    if (result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
    return result.result.value;
  }
  return { socket, call, evaluate };
}

// This runs inside the actual page and accounts for clipping by nested scrolling containers.
function inspectScene(kind) {
  const one = selector => document.querySelector(selector);
  const all = selector => Array.from(document.querySelectorAll(selector));
  const stage = one('.stage-root').getBoundingClientRect();
  function visible(element, min = 0.98) {
    if (!element || !element.checkVisibility({ opacityProperty: true, visibilityProperty: true })) return false;
    const rect = element.getBoundingClientRect();
    let top = stage.top, bottom = stage.bottom, left = stage.left, right = stage.right;
    for (let parent = element.parentElement; parent; parent = parent.parentElement) {
      const box = parent.getBoundingClientRect();
      const style = getComputedStyle(parent);
      if (['hidden', 'auto', 'scroll', 'clip'].includes(style.overflowY)) {
        top = Math.max(top, box.top);
        bottom = Math.min(bottom, box.bottom);
      }
      if (['hidden', 'auto', 'scroll', 'clip'].includes(style.overflowX)) {
        left = Math.max(left, box.left);
        right = Math.min(right, box.right);
      }
    }
    return rect.height > 0 && rect.width > 0 &&
      Math.min(right, rect.right) - Math.max(left, rect.left) >= min * rect.width &&
      Math.min(bottom, rect.bottom) - Math.max(top, rect.top) >= min * rect.height;
  }
  if (kind === 'chat') {
    const rows = all('#messageList .msg-row');
    const last = rows.at(-1);
    const bubble = last.querySelector('.msg-bubble');
    return {
      brandVisible: visible(one('#appBrand')) && one('#appBrand').textContent.includes('念隅 · Nearnook'),
      avatarVisible: visible(one('#railAvatarBtn img')) && one('#railAvatarBtn img').naturalWidth > 0,
      header: one('#chatHeaderName').textContent,
      lastText: last.querySelector('.bubble-text').innerText.trim(),
      lastVisible: visible(bubble),
      composerGap: one('.composer-card').getBoundingClientRect().top - bubble.getBoundingClientRect().bottom,
      photosInView: all('#messageList .msg-photo-btn img').filter(img => img.naturalWidth && visible(img)).length,
      phase: WhaleScenery.phase, poster: WhaleScenery.poster(), renderer: WhaleScenery.source,
      aurora: getComputedStyle(document.documentElement).getPropertyValue('--wc-aurora').trim()
    };
  }
  if (kind === 'photos') {
    return all('.album-entry .photo-card').map(card => {
      const stamp = card.querySelector('.album-stamp'), source = card.querySelector('.msg-source');
      const center = el => { const r = el.getBoundingClientRect(); return r.y + r.height / 2; };
      const img = card.querySelector('img');
      return {
        title: card.querySelector('.photo-card-title').textContent,
        photo: img.naturalWidth > 0 && visible(img), pills: visible(stamp) && visible(source),
        labels: [stamp.textContent, source.textContent], alignment: Math.abs(center(stamp) - center(source))
      };
    });
  }
  if (kind === 'diary') {
    const diary = one('.diary-card .diary-body');
    return {
      diary: visible(diary), hand: getComputedStyle(diary).fontFamily,
      excerpt: all('.reading-quote').some(el => visible(el) && el.innerText.trim()),
      annotation: all('.reading-comment').some(el => visible(el) && el.innerText.startsWith('你的批注'))
    };
  }
  if (kind === 'shelf') {
    return all('.shelf-book [role=progressbar]').filter(el => visible(el)).map(el => ({
      title: el.closest('.shelf-book').querySelector('h3').textContent,
      read: Number(el.getAttribute('aria-valuenow')), total: Number(el.getAttribute('aria-valuemax'))
    }));
  }
  if (kind === 'growth') {
    return {
      portrait: visible(one('.living-portrait summary')),
      branches: all('.living-portrait [data-branch]').filter(el => visible(el)).map(el => el.dataset.branch),
      timeline: all('.timeline-item').filter(el => visible(el)).map(el => el.querySelector('.photo-card-title').textContent)
    };
  }
  if (kind === 'palette') {
    return { open: visible(one('.command-palette')), title: one('#commandTitle').textContent,
      focused: document.activeElement.id === 'commandInput', results: all('.command-option').length };
  }
  const dialog = one('#effectsGalleryDialog'), frame = dialog.querySelector('iframe').contentWindow;
  const doc = frame.document, gallery = frame.WhaleGallery;
  const r = doc.querySelector('#waterCanvas').getBoundingClientRect();
  return {
    title: dialog.getAttribute('aria-label'), backend: gallery.backend, state: gallery.state,
    canvasVisible: r.top >= 0 && r.bottom <= frame.innerHeight && r.width > 150,
    cards: doc.querySelectorAll('.effect-card').length,
    fullStudyCards: [...doc.querySelectorAll('.effect-grid .effect-card')].filter(el => {
      const box = el.getBoundingClientRect();
      return box.top >= 0 && box.bottom <= frame.innerHeight && box.left >= 0 && box.right <= frame.innerWidth;
    }).length
  };
}

// Wait for the bundled fonts and transient navigation effects. Do not alter CSS or invent page data.
async function settle(evaluate) {
  await evaluate(`(async () => {
    await document.fonts.ready;
    const frame = document.querySelector('#effectsGalleryDialog[open] iframe');
    if (frame) await frame.contentDocument.fonts.ready;
    await new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)));
  })()`);
  await delay(620);
  await until(() => evaluate(`[document, ...[...document.querySelectorAll('dialog[open] iframe')].map(f => f.contentDocument)].every(doc =>
    !doc.querySelector('.wc-refract-lens,[data-magnifying="true"]') && !doc.defaultView.WhaleEffects?.rippleState.active)`), 'navigation and button ripples to settle');
}

function auditText(text) {
  const disallowed = [
    /[\w.+-]+@[\w.-]+\.[a-z]{2,}/i, /\b[a-z]:[\\/]|\\\\[^\s]+\\|file:\/\/|\/(?:Users|home)\//i,
    /\b(?:sk[-_]|gh[pousr]_|github_pat_|AKIA|AIza)[\w-]{12,}/, /Bearer\s+[\w.-]{12,}/i
  ];
  assert.ok(!disallowed.some(pattern => pattern.test(text)), 'Private identifier in rendered text');
  const account = process.env.USERNAME;
  if (account && account.length >= 3) assert.ok(!text.toLowerCase().includes(account.toLowerCase()), 'Account name in rendered text');
}

async function main() {
  validateRun();
  const { socket, call, evaluate } = await connect();
  const wait = (expression, name) => until(() => evaluate(expression), name);
  const work = (action, value) => evaluate('WhaleWorkbench.run(' + JSON.stringify({ action, value }) + ')');
  const inspect = kind => evaluate('(' + inspectScene + ')(' + JSON.stringify(kind) + ')');
  let layoutZoom = 1;
  async function fitLayout(kind, fits) {
    let proof = await inspect(kind);
    if (fits(proof)) return proof;
    const native = await evaluate(`(() => {
      const r = document.querySelector('.stage-root').getBoundingClientRect();
      return { width:r.width,height:r.height,right:innerWidth-r.width,bottom:innerHeight-r.height,dpr:devicePixelRatio };
    })()`);
    // Reflow the original responsive UI at a smaller browser zoom within the same physical HWND.
    for (const zoom of [0.9, 0.8, 0.75]) {
      await call('Emulation.setDeviceMetricsOverride', {
        width: Math.round(native.width / zoom + native.right), height: Math.round(native.height / zoom + native.bottom),
        deviceScaleFactor: native.dpr * zoom, mobile: false
      });
      layoutZoom = zoom;
      await settle(evaluate);
      proof = await inspect(kind);
      if (fits(proof)) break;
    }
    return proof;
  }
  async function restoreLayout() {
    if (layoutZoom !== 1) await call('Emulation.clearDeviceMetricsOverride');
    layoutZoom = 1;
  }
  async function phase(value) {
    await evaluate("WhaleScenery.choose(" + JSON.stringify(value) + ")");
    await wait(`document.documentElement.dataset.sceneTone === '${value}' && WhaleScenery.source !== 'loading' &&
      WhaleScenery.poster() === 'wallpapers/coast-${value}.jpg' && document.querySelector('[data-wall="coast"]').getAttribute('aria-pressed') === 'true'`, value + ' coast');
  }
  async function view(value, selector) {
    await work('view', value);
    await wait(`!!document.querySelector(${JSON.stringify(selector)})`, 'host data for ' + value);
    await settle(evaluate);
  }
  async function key(key, code, modifiers = 0) {
    const args = { key, modifiers, windowsVirtualKeyCode: code };
    await call('Input.dispatchKeyEvent', { type: 'keyDown', ...args });
    await call('Input.dispatchKeyEvent', { type: 'keyUp', ...args });
  }
  async function capture(file, proof) {
    const text = await evaluate(`[document, ...[...document.querySelectorAll('dialog[open] iframe')].map(f => f.contentDocument)].map(doc =>
      [doc.body.innerText, ...[...doc.querySelectorAll('input,textarea')].filter(e => e.checkVisibility()).map(e => e.value)].join(' ')).join(' ')`);
    auditText(text);
    assert.equal(await evaluate("document.documentElement.dataset.ownedWindows"), '0', 'Unexpected owned window');
    // The host deliberately extends WebView2 beneath the actual HWND to conceal native scrollbars.
    // Use the app surface so this overdraw never becomes part of the published PNG.
    const box = await evaluate(`(() => { const r = document.querySelector('.stage-root').getBoundingClientRect();
      return { x:r.x,y:r.y,width:r.width,height:r.height,dpr:devicePixelRatio }; })()`);
    const sizes = [[1200, 780], [1180, 760]];
    const ratio = box.width / box.height;
    const [width, height] = sizes.sort((a,b) => Math.abs(a[0]/a[1]-ratio)-Math.abs(b[0]/b[1]-ratio))[0];
    assert.ok(Math.abs(width / ratio - height) < 4, 'Unexpected client geometry ' + JSON.stringify(box));
    const scale = width / (box.width * box.dpr);
    const clip = { x: box.x, y: box.y, width: box.width, height: height / (scale * box.dpr), scale };
    const result = await call('Page.captureScreenshot', { format: 'png', fromSurface: true, captureBeyondViewport: false, clip });
    const bytes = Buffer.from(result.data, 'base64');
    assert.ok(bytes.subarray(0, 8).equals(Buffer.from('89504e470d0a1a0a', 'hex')), 'Invalid PNG signature');
    const chunks = new Set();
    for (let offset = 8; offset < bytes.length;) {
      assert.ok(offset + 12 <= bytes.length, 'Truncated PNG chunk header');
      const type = bytes.toString('ascii', offset + 4, offset + 8);
      assert.ok(['IHDR', 'IDAT', 'IEND'].includes(type), 'Unexpected PNG metadata chunk ' + type);
      chunks.add(type);
      offset += 12 + bytes.readUInt32BE(offset);
      assert.ok(offset <= bytes.length, 'Truncated PNG data');
      if (type === 'IEND') assert.equal(offset, bytes.length, 'Trailing data after PNG');
    }
    assert.deepEqual([...chunks], ['IHDR', 'IDAT', 'IEND']);
    assert.equal(bytes.readUInt32BE(16), width);
    assert.equal(bytes.readUInt32BE(20), height);
    fs.writeFileSync(path.join(run, 'screens', file), bytes, { flag: 'wx' });
    captures.push({ file, width, height, layoutZoom, chunks:[...chunks], bytes: bytes.length, sha256: crypto.createHash('sha256').update(bytes).digest('hex'), proof });
    console.log('PASS ' + file + ' ' + width + '×' + height);
  }
  function requireProof(ok, label, proof) {
    assert.ok(ok, label + ' ' + JSON.stringify(proof));
  }
  try {
    await wait('window.WhaleWorkbench?.ready && document.querySelector(".stage-root.connected") !== null', 'desktop bridge');
    assert.equal(await evaluate('document.title'), brand);
    await view('chat', '#view-chat.active .msg-row.bot');
    await wait('document.querySelector("#messageList").innerText.includes(' + JSON.stringify(lastReply) + ')', 'synthetic reply');
    for (const [tone, file] of [['day','01-chat-day.png'], ['night','02-chat-night-aurora.png']]) {
      await phase(tone);
      if (tone === 'day') {
        await evaluate(`(() => {
          const toggle = document.getElementById('futurePartnersToggle');
          if (toggle && toggle.getAttribute('aria-expanded') !== 'true') toggle.click();
          const times = ['17:52', '17:18', '16:40', '昨天', '昨天', '周日', '周六', '11-28'];
          const fallback = {
            claude: '我在读。你最想留下的是哪一句？',
            chatgpt: '我们先挑一件最想试的小事吧。',
            kimi: '这句话里，哪几个字让你停了一下？',
            qwen: '我腾出手啦，先替你记下来。',
            gemini: '好呀！脑海里第一个画面是什么？',
            grok: '我听着呢，给我个具体例子看看。',
            glm: '我翻到空白页了，先记哪几个字？',
            seed: '在听呢，后来怎么样了？'
          };
          const cards = [...document.querySelectorAll('#threadRows .index-card[data-thread]')].filter(c => c.dataset.thread !== 'whale');
          cards.forEach((card, i) => {
            const id = card.dataset.thread;
            const excerpt = card.querySelector('.index-excerpt');
            const time = card.querySelector('.index-time');
            const sample = (window.threads?.[id]?.messages?.at(-1)?.text) || fallback[id] || '等你回来接着聊。';
            if (excerpt) excerpt.textContent = sample;
            if (time && !time.textContent.trim()) time.textContent = times[i] || '11-26';
          });
          document.getElementById('indexList')?.scrollTo({ top: 0, behavior: 'instant' });
          document.getElementById('futurePartnersToggle')?.blur();
        })()`);
      } else {
        await evaluate(`(() => {
          const toggle = document.getElementById('futurePartnersToggle');
          if (toggle && toggle.getAttribute('aria-expanded') === 'true') toggle.click();
        })()`);
      }
      await evaluate("document.querySelector('#messageList').scrollTo({top:1e7,behavior:'instant'})");
      await settle(evaluate);
      const p = await inspect('chat');
      requireProof(p.brandVisible && p.avatarVisible && p.header === 'DeepSeek娘' && p.lastText === lastReply &&
        p.lastVisible && p.composerGap >= 8 && p.photosInView > 0 && p.aurora.includes('linear-gradient'), 'chat framing', p);
      await capture(file, p);
    }
    await phase('day');
    await view('photos', '#view-books.active .album-entry .msg-source');
    const photos = await inspect('photos');
    requireProof(photos.length === 2 && photos.every(p => p.photo && p.pills && p.alignment <= 1 &&
      p.labels.join('/') === '已入册/定位原话'), 'photo grid', photos);
    await capture('03-journal-photos.png', photos);

    await view('diary', '#view-books.active .reading-comment');
    await evaluate(`document.querySelector('.reading-comment').scrollIntoView({block:'nearest',behavior:'instant'})`);
    const diary = await inspect('diary');
    requireProof(diary.diary && diary.excerpt && diary.annotation && diary.hand.includes('Whale Hand'), 'diary and reading', diary);
    await capture('04-journal-diary-reading.png', diary);

    await view('shelf', '#view-books.active .shelf-book');
    await evaluate(`[...document.querySelectorAll('#booksContent .archive-directory > button')].find(b => b.textContent === '正在共读').click()`);
    await wait("document.querySelectorAll('#booksContent .shelf-book').length === 2", 'active co-reading filter');
    await settle(evaluate);
    await evaluate("document.querySelector('#booksContent').scrollTo({top:0,behavior:'instant'})");
    const shelf = await inspect('shelf');
    requireProof(shelf.length === 2 && shelf.every(b => b.read > 0 && b.read < b.total), 'both books in progress', shelf);
    await capture('05-bookshelf-coreading.png', shelf);

    await view('growth', '#view-growth.active .living-portrait [data-branch]');
    const growthFits = p => p.portrait && p.branches.length >= 2 && p.timeline.length >= 2;
    const growth = await fitLayout('growth', growthFits);
    requireProof(growthFits(growth), 'portrait, branches and timeline', growth);
    await capture('06-growth-portrait.png', growth);
    await restoreLayout();

    await view('chat', '#view-chat.active .msg-row.bot');
    await key('k', 75, 2);
    await wait("document.querySelector('.command-option') && !document.querySelector('.command-backdrop').hidden", 'Ctrl+K commands');
    await settle(evaluate);
    const palette = await inspect('palette');
    requireProof(palette.open && palette.title === '流光速览' && palette.focused && palette.results >= 5, 'Ctrl+K palette', palette);
    await capture('07-command-palette.png', palette);
    await key('Escape', 27);

    await work('gallery', '');
    await wait("document.querySelector('#effectsGalleryDialog[open] iframe')?.contentWindow.WhaleGallery?.ready", 'WebGL texture');
    await evaluate(`(() => {
      const doc = document.querySelector('#effectsGalleryDialog iframe').contentDocument;
      for (const [id,n] of Object.entries({pull:1, viscosity:0.8, speed:2, amplitude:1.2})) {
        const input = doc.getElementById(id); input.value = String(n);
        input.dispatchEvent(new Event('input', {bubbles:true}));
      }
      doc.querySelector('[data-freeze="2"]').click();
    })()`);
    await settle(evaluate);
    const gallery = await fitLayout('gallery', p => p.canvasVisible && p.fullStudyCards === 5);
    const s = gallery.state;
    requireProof(gallery.title.includes(brand) && gallery.backend === 'WebGL2' && gallery.canvasVisible &&
      gallery.cards === 6 && gallery.fullStudyCards >= 2 && s.step === 2 && !s.playing &&
      s.pull === 1 && s.viscosity === 0.8 && s.speed === 2 && s.amplitude === 1.2, 'coalescence and motion studies', gallery);
    await capture('08-effects-gallery.png', gallery);
    await restoreLayout();
    await evaluate("document.querySelector('#effectsGalleryDialog').close()");
    fs.writeFileSync(path.join(run, 'capture.json'), JSON.stringify({ passed: true, captures }, null, 2));
  } finally {
    socket.close();
  }
}

main().catch(error => {
  console.error(error.message);
  if (verifiedRun) fs.writeFileSync(path.join(run, 'capture.json'), JSON.stringify({ passed: false, failure: error.message, captures }, null, 2));
  process.exitCode = 1;
});
