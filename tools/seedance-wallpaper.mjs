import {readFile, writeFile, rename, rm, readdir} from 'node:fs/promises';
import {randomUUID} from 'node:crypto';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import {parseArgs} from 'node:util';
import {setTimeout as delay} from 'node:timers/promises';

const wallpapers=fileURLToPath(new URL('../design/glass/wallpapers/',import.meta.url));
const endpoint='https://ark.cn-beijing.volces.com/api/v3/contents/generations/tasks';
const names={day:'coast-day',night:'coast-night',dawn:'mountain-dawn',dusk:'coast-dusk'};
const directions={
  day:'晴日的礁石海湾。只有湾内清澈的绿蓝海水轻拍礁石，细浪的日光稍纵即逝，远方海岬间薄雾极慢横移。岩石、积雪与海岸线保持清晰静止。',
  night:'深夜真实星海。远岬的暖金灯塔位置和亮度稳定，水中细长金色倒影随暗蓝细浪轻颤。星点微弱闪烁，礁石与天际线固定。',
  dawn:'清晨粉银天空下的雪峰。仅谷底原有的薄雾贴着地形轻轻流动，积雪、树影、峰脊及近景稳定。山谷中不生成水面。',
  dusk:'暮色蓝调的岩岸。沿海湾透视方向传来很小的暗蓝细纹，晚霞反光轻轻流动，远岬灯光微弱。礁石和陆地静止。'
};
const general='以输入的实景照片为首帧，三脚架全程锁定机位，保留原构图、曝光、色温和摄影纹理。';
const end='5秒自然微动，结尾回到起始姿态，首尾衔接。无推拉摇移、跳切、卡通化、字幕、新增人物或建筑。';
const help=`鲸鱼娘 · Seedance 实景壁纸（Node.js 22+）
  node tools/seedance-wallpaper.mjs --scene night --dry-run
  node tools/seedance-wallpaper.mjs --scene night
  node tools/seedance-wallpaper.mjs --input "风景.jpg" --scene dusk --prompt "仅让远处的薄雾缓慢流动"
  node tools/seedance-wallpaper.mjs --resume <任务ID> --scene night
ARK_API_KEY 提供密钥，ARK_MODEL_ID 为已开通的模型或推理接入点。也可传 --key 和 --model。
--scene 支持 day / night / dawn / dusk，默认 day。--input 支持 JPEG、PNG、WebP。
按指定场景保存同名 MP4。常规运行将向方舟上传照片并发起计费任务。
默认请求 1080p、16:9、5 秒，使用相同首尾帧。仅支持首帧的模型请加 --first-only。
选择支持 1080p 的模型；自定义 --prompt 将替换场景描述。--dry-run 不联网。`;

async function checked(res,label){
  if(res.ok)return res;
  let detail='';
  try{const e=(await res.json()).error;detail=String(e?.code||'')+' '+String(e?.message||'').replace(/data:image\/[^ ]+/g,'[图片]').slice(0,240);}catch{}
  throw Error(label+' HTTP '+res.status+' '+detail);
}
export async function generate(o,{request=fetch,directory=wallpapers,pollMs=10000,log=console.log}={}){
  const scene=o.scene||Object.keys(names).find(k=>names[k]===path.parse(o.input||'').name)||'day';
  if(!Object.hasOwn(names,scene))throw Error('未知场景 '+scene);
  const stem=names[scene],input=o.input||path.join(wallpapers,stem+'.jpg'),output=path.join(directory,stem+'.mp4');
  const prompt=general+(o.prompt||directions[scene])+end;
  if(o['dry-run']){log('离线预演 · '+scene+' · 1080p / 5 秒\n底片 '+input+'\n输出 '+output+'\n'+prompt);return;}
  if(!o.key||(!o.resume&&!o.model))throw Error('请设置 ARK_API_KEY 和 ARK_MODEL_ID，可先用 --dry-run 预览。');
  const headers={Authorization:'Bearer '+o.key,'Content-Type':'application/json'};
  let id=o.resume;
  if(!id){
    const bytes=await readFile(input);
    const mime=bytes[0]===255&&bytes[1]===216?'jpeg':bytes.subarray(0,8).equals(Buffer.from('89504e470d0a1a0a','hex'))?'png':bytes.toString('ascii',0,4)==='RIFF'&&bytes.toString('ascii',8,12)==='WEBP'?'webp':null;
    if(!mime||bytes.length>30*1024*1024)throw Error('请使用 30 MB 以内的 JPEG、PNG 或 WebP 底片。');
    const url='data:image/'+mime+';base64,'+bytes.toString('base64');
    const roles=o['first-only']?['first_frame']:['first_frame','last_frame'];
    const content=[{type:'text',text:prompt},...roles.map(role=>({type:'image_url',role,image_url:{url}}))];
    const body=JSON.stringify({model:o.model,content,resolution:'1080p',duration:5,ratio:'16:9'});
    if(Buffer.byteLength(body)>64*1024*1024)throw Error('首尾帧请求超过 64 MB，请缩小底片。');
    const res=await checked(await request(endpoint,{method:'POST',headers,body,signal:AbortSignal.timeout(90000)}),'提交任务');
    id=(await res.json()).id;if(!id)throw Error('方舟未返回任务 ID。');
    log('已提交 '+id+'。中断后可用 --resume '+id+' --scene '+scene+' 继续下载。');
  }
  const deadline=Date.now()+45*60*1000;
  while(Date.now()<deadline){
    const response=await request(endpoint+'/'+encodeURIComponent(id),{headers,signal:AbortSignal.timeout(30000)});
    if(response.status===429||response.status>=500){await delay(pollMs);continue;}
    const state=await (await checked(response,'查询任务')).json();
    if(state.status==='succeeded'){
      const url=new URL(state.content?.video_url);
      if(url.protocol!=='https:')throw Error('未获得 HTTPS 视频下载地址。');
      const video=await checked(await request(url,{signal:AbortSignal.timeout(120000)}),'下载视频');
      const data=Buffer.from(await video.arrayBuffer());
      if(data.length<12||data.toString('ascii',4,8)!=='ftyp')throw Error('下载的内容未通过 MP4 文件头校验。');
      async function publish(file,contents){
        const temp=file+'.'+randomUUID()+'.tmp';
        try{await writeFile(temp,contents,{flag:'wx'});await rename(temp,file);}finally{await rm(temp,{force:true});}
      }
      await publish(output,data);
      const files=(await readdir(directory)).filter(f=>Object.values(names).some(n=>f===n+'.mp4'||f===n+'.webm')).sort();
      await publish(path.join(directory,'catalog.js'),'window.whaleWallpaperVideos='+JSON.stringify(files)+';\n');
      log('壁纸已保存 '+output);return output;
    }
    if(!['queued','running','pending'].includes(state.status))throw Error('任务 '+id+' 状态 '+state.status+' '+(state.error?.code||''));
    await delay(pollMs);
  }
  throw Error('等待超时，可用 --resume '+id+' 继续查询。');
}
if(process.argv[1]&&path.resolve(process.argv[1])===fileURLToPath(import.meta.url)){
  try{
    const {values}=parseArgs({options:Object.fromEntries([
      ...['key','model','input','scene','prompt','resume'].map(n=>[n,{type:'string'}]),
      ...['help','dry-run','first-only'].map(n=>[n,{type:'boolean'}])
    ])});
    if(values.help)console.log(help);else await generate({...values,key:values.key||process.env.ARK_API_KEY,model:values.model||process.env.ARK_MODEL_ID});
  }catch(e){console.error(e.message);process.exitCode=1;}
}
