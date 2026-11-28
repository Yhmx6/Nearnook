import http from 'node:http';
import {createReadStream} from 'node:fs';
import {readdir,stat} from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

const root=fileURLToPath(new URL('../design/glass/',import.meta.url));
const video=/^(coast-(day|night|dusk)|mountain-dawn)\.(mp4|webm)$/;
const mime={'.html':'text/html; charset=utf-8','.js':'text/javascript; charset=utf-8','.css':'text/css','.ttf':'font/ttf',
  '.jpg':'image/jpeg','.mp4':'video/mp4','.webm':'video/webm'};

// Only publish the gallery and its assets on loopback. Range requests let the
// native decoder seek in large local movies without reading the whole file.
export async function serve(directory=root,videoDirectory=path.join(directory,'wallpapers')) {
  const server=http.createServer(async(req,res)=>{
    try {
      const route=new URL(req.url,'http://localhost').pathname.slice(1) || 'kit.html';
      if(!['GET','HEAD'].includes(req.method)){res.writeHead(405).end();return;}
      if(route==='wallpapers/catalog.js'){
        const files=(await readdir(videoDirectory)).filter(f=>video.test(f));
        res.writeHead(200,{'Content-Type':mime['.js'],'Cache-Control':'no-store'}).end('window.whaleWallpaperVideos='+JSON.stringify(files)+';');return;
      }
      const allowed=/^(kit\.html|theme\.css|(liquid-optics|living-wallpapers)\.js|fonts\/[\w.-]+\.ttf|wallpapers\/(coast-(day|dusk|night)|mountain-dawn)\.(jpg|mp4|webm))$/;
      if(!allowed.test(route)){res.writeHead(404).end();return;}
      const file=video.test(path.basename(route))?path.join(videoDirectory,path.basename(route)):path.join(directory,route);
      const info=await stat(file);
      const headers={'Content-Type':mime[path.extname(file)],'Accept-Ranges':'bytes','Cache-Control':'no-cache'};
      let start=0,end=info.size-1;
      if(req.headers.range){
        const m=/^bytes=(\d*)-(\d*)$/.exec(req.headers.range);
        if(!m || (!m[1]&&!m[2])){res.writeHead(416).end();return;}
        start=m[1]?Number(m[1]):Math.max(0,info.size-Number(m[2]));
        end=m[1]&&m[2]?Math.min(end,Number(m[2])):end;
        if(start>end || start>=info.size){res.writeHead(416,{'Content-Range':'bytes */'+info.size}).end();return;}
        headers['Content-Range']='bytes '+start+'-'+end+'/'+info.size;
      }
      res.writeHead(req.headers.range?206:200,{...headers,'Content-Length':end-start+1});
      if(req.method==='HEAD'||!info.size){res.end();return;}
      const stream=createReadStream(file,{start,end});
      res.on('close',()=>stream.destroy());stream.on('error',()=>res.destroy());stream.pipe(res);
    } catch {if(!res.headersSent)res.writeHead(404);res.end();}
  });
  await new Promise((resolve,reject)=>{server.once('error',reject);server.listen(0,'127.0.0.1',resolve);});
  return {url:'http://127.0.0.1:'+server.address().port+'/kit.html',close:()=>new Promise(resolve=>{server.close(resolve);server.closeAllConnections();})};
}

if(process.argv[1] && path.resolve(process.argv[1])===fileURLToPath(import.meta.url)){
  const {url}=await serve();console.log('实景画廊已就绪，关闭此窗口可停止预览。\n'+url);
  if(process.argv.includes('--open') && process.platform==='win32'){
    const {spawn}=await import('node:child_process');
    spawn('rundll32.exe',['url.dll,FileProtocolHandler',url],{windowsHide:true,stdio:'ignore'}).unref();
  }
}
