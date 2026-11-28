const http = require('node:http');
const fs = require('node:fs/promises');
const path = require('node:path');
const crypto = require('node:crypto');
const { spawn } = require('node:child_process');

const file = path.join(__dirname, 'WhaleChat-PRD.html');
const server = http.createServer(async (req, res) => {
  try {
    if (req.method !== 'GET' || !['/', '/revision'].includes(req.url)) {
      res.writeHead(404).end();
      return;
    }
    const content = await fs.readFile(file);
    const revision = req.url === '/revision';
    res.writeHead(200, {
      'Content-Type': revision ? 'text/plain; charset=utf-8' : 'text/html; charset=utf-8',
      'Cache-Control': 'no-store'
    });
    res.end(revision ? crypto.createHash('sha256').update(content).digest('hex') : content);
  } catch {
    res.writeHead(503).end('PRD unavailable');
  }
});
server.listen(0, '127.0.0.1', () => {
  const url = 'http://127.0.0.1:' + server.address().port + '/';
  console.log('WhaleChat PRD: ' + url);
  if (!process.argv.includes('--no-open')) {
    const opener = spawn('rundll32.exe', ['url.dll,FileProtocolHandler', url], {
      detached: true, stdio: 'ignore', windowsHide: true
    });
    opener.on('error', () => console.log('Open the URL above in your browser.'));
    opener.unref();
  }
});
