const fs = require('node:fs');
const path = require('node:path');
const assert = require('node:assert/strict');
const {pathToFileURL} = require('node:url');
const {spawn} = require('node:child_process');
const root = path.resolve(__dirname, '..');
const sleep = ms => new Promise(r => setTimeout(r, ms));
const check = (value, label) => { assert.ok(value, label); console.log('PASS: ' + label); };
async function run() {
  const html = fs.readFileSync(path.join(root, 'WhaleChat-PRD.html'), 'utf8');
  const data = JSON.parse(html.match(/<script id="project-data" type="application\/json">([\s\S]*?)<\/script>/)[1]);
  const nodes = data.phases.flatMap(p => p[3]);
  check(new Set(nodes.map(n => n[0])).size === nodes.length, 'PRD node identities are unique');
  check(data.log.every(l => nodes.some(n => n[0] === l[3])), 'every historical log still targets an existing node');
  check(data.nextSteps.every(s => data.phases.some(p => p[0] === s[0] && p[3].some(n => n[0] === s[1]))), 'every roadmap link resolves to an actual node');
  check(nodes.find(n => n[0] === 'scene-experience')[2] === 'todo', 'scene experience remains unimplemented');
  const baseline = fs.readFileSync(path.join(root, 'build/milestone-a/PRD-baseline.html'), 'utf8').replace(/^\uFEFF/, '');
  const old = JSON.parse(baseline.match(/<script id="project-data" type="application\/json">([\s\S]*?)<\/script>/)[1]);
  check(old.phases.flatMap(p => p[3]).every(n => nodes.some(x => x[0] === n[0])), 'all previously shared node IDs are retained');
  check(old.log.every(l => data.log.some(x => JSON.stringify(x) === JSON.stringify(l))), 'historical acceptance log is preserved');
  const profile = fs.mkdtempSync(path.join(root, 'build/milestone-a/prd-browser-'));
  const child = spawn('C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', ['--headless', '--disable-gpu', '--no-first-run', '--remote-debugging-port=0', '--user-data-dir=' + profile, pathToFileURL(path.join(root, 'WhaleChat-PRD.html')).href], {windowsHide: true, stdio: 'ignore'});
  let socket, timer;
  try {
    const portFile = path.join(profile, 'DevToolsActivePort');
    for (let i = 0; !fs.existsSync(portFile) && i < 100; i++) await sleep(100);
    const port = fs.readFileSync(portFile, 'utf8').split('\n')[0];
    const pages = await (await fetch('http://127.0.0.1:' + port + '/json/list')).json();
    socket = new WebSocket(pages.find(p => p.type === 'page').webSocketDebuggerUrl);
    await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
    let serial = 0; const pending = new Map(); const errors = [];
    socket.onmessage = e => { const message = JSON.parse(e.data); if (message.method === 'Runtime.exceptionThrown') errors.push(message.params); if (message.id) { const p = pending.get(message.id); pending.delete(message.id); message.error ? p.reject(Error(message.error.message)) : p.resolve(message.result); } };
    const call = (method, params = {}) => new Promise((resolve, reject) => { const id = ++serial; pending.set(id, {resolve, reject}); socket.send(JSON.stringify({id, method, params})); });
    const evaluate = async expression => { const value = await call('Runtime.evaluate', {expression, returnByValue: true, awaitPromise: true}); if (value.exceptionDetails) throw Error(value.exceptionDetails.text); return value.result.value; };
    timer = setTimeout(() => { child.kill(); }, 25000);
    await call('Runtime.enable');
    for(let i=0;i<50 && !(await evaluate("document.getElementById('main')?.innerText.length>100"));i++)await sleep(100);
    for (const hash of ['#overview', '#changes', '#roadmap/life/life-milestone-a', '#roadmap/life/scene-experience']) {
      await evaluate(`location.hash=${JSON.stringify(hash)}`); await sleep(120);
      const body = await evaluate("document.getElementById('main').innerText");
      check(body.length > 100 && (hash.includes('scene-experience') ? body.includes('暂不开发') : hash.includes('life-milestone-a') ? body.includes('68/68') : true), 'actual browser renders ' + hash);
    }
    await call('Emulation.setDeviceMetricsOverride', {width: 440, height: 1000, deviceScaleFactor: 1, mobile: true});
    check(await evaluate('document.documentElement.scrollWidth<=440'), 'deferred scene specification fits the narrow layout');
    await evaluate("location.hash='#roadmap/life/life-milestone-a'"); await sleep(120);
    const shot = await call('Page.captureScreenshot', {format: 'png'});
    fs.writeFileSync(path.join(root, 'build/milestone-a/PRD-440.png'), Buffer.from(shot.data, 'base64'));
    check(errors.length === 0, 'PRD renders without JavaScript errors');
  } finally { clearTimeout(timer); if (socket) socket.close(); child.kill(); }
}
run().catch(e => { console.error(e); process.exitCode = 1; });
