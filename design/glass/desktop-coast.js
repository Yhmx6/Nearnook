/* Photographic sources for the shared wallpaper compositor and the native desk. */
(() => {
  'use strict';
  const {scenes,gpu,cpu}=WhalePhotoCore;
  const shell=document.getElementById('shellScene');
  let buffer,renderer,picture=null,loadedPhase='',generation=0,builtin=null,custom=null,active='',paused=true;
  function localPhase(date=new Date()){
    const minutes=date.getHours()*60+date.getMinutes();
    return minutes<300||minutes>=1170?'night':minutes<540?'dawn':minutes<990?'day':'dusk';
  }
  let choice='auto';
  try{const saved=localStorage.getItem('whalechat.coast-phase.v1');if(Object.hasOwn(scenes,saved))choice=saved;}catch{}
  let phase=choice==='auto'?localPhase():choice;
  function updatePhase(){
    const next=choice==='auto'?localPhase():choice;
    if(next===phase)return;
    phase=next;
    if(active==='coast')loadPhoto();
    document.dispatchEvent(new Event('whale-coast-phase'));
  }
  setInterval(updatePhase,60000);
  function poster(){return 'wallpapers/'+scenes[phase].file+'.jpg';}
  function movie(){return active==='video'?custom:active==='coast'?builtin:null;}
  function syncVideo(stop){
    paused=stop;
    for(const v of [custom,builtin]){
      if(!v)continue;
      if(v!==movie()){v.pause();v.remove();continue;}
      v.style.objectPosition=(scenes[phase].x*100)+'% 50%';
      if(!v.isConnected)shell.prepend(v);
      v.autoplay=!stop;
      if(stop)v.pause();else v.play().catch(()=>{});
    }
  }
  function release(v){
    if(!v)return;
    v.pause();const url=v.src;v.removeAttribute('src');v.load();v.remove();
    if(url.startsWith('blob:'))URL.revokeObjectURL(url);
  }
  async function decodeVideo(src){
    const v=document.createElement('video');
    v.muted=true;v.loop=true;v.playsInline=true;v.preload='auto';v.className='wc-native-wallpaper';
    try{
      await new Promise((resolve,reject)=>{
        const finish=ok=>{clearTimeout(timer);v.onloadeddata=v.onerror=null;ok?resolve():reject(Error('视频解码失败'));};
        const timer=setTimeout(()=>finish(false),15000);
        v.onloadeddata=()=>finish(true);v.onerror=()=>finish(false);v.src=src;v.load();
      });
      return v;
    }catch(error){release(v);throw error;}
  }
  function ready(){document.dispatchEvent(new Event('whale-photo-ready'));}
  async function loadPhoto(){
    const token=++generation;
    release(builtin);builtin=null;picture=null;loadedPhase='';
    const img=new Image();img.src=poster();
    try{await img.decode();}catch{return;}
    if(token!==generation)return;
    picture=img;loadedPhase=phase;
    try{
      if(!renderer){buffer=document.createElement('canvas');renderer=gpu(buffer);}
      renderer.load(img,scenes[phase]);
    }catch{buffer=document.createElement('canvas');renderer=cpu(buffer);renderer.load(img,scenes[phase]);}
    ready();
    const stem=scenes[phase].file;
    for(const name of [stem+'.mp4',stem+'.webm']){
      if(![...(window.whaleRuntimeVideos||[]),...(window.whaleWallpaperVideos||[])].includes(name))continue;
      try{
        const v=await decodeVideo('wallpapers/'+name);
        if(token!==generation){release(v);return;}
        builtin=v;syncVideo(paused);ready();break;
      }catch{}
    }
  }
  function select(id){
    active=id;
    if(id==='coast' && loadedPhase!==phase)loadPhoto();
    syncVideo(paused);
  }
  function paint(ctx,w,h,time){
    let frame=movie();let zoom=1;
    if(!frame && active==='coast' && picture){
      renderer.draw(time);frame=buffer;zoom=1.025-.01*Math.cos(time*Math.PI/16);
    }
    if(!frame)return;
    const fw=frame.videoWidth||frame.width,fh=frame.videoHeight||frame.height;
    if(!fw || !fh)return;
    const scale=Math.max(w/fw,h/fh)*zoom;
    ctx.drawImage(frame,(w-fw*scale)*(scenes[phase].x),(h-fh*scale)/2,fw*scale,fh*scale);
  }
  function storeFile(operation,key,file){
    return new Promise((resolve,reject)=>{
      const open=indexedDB.open('whale-wallpaper-v1',1);open.onupgradeneeded=()=>open.result.createObjectStore('media');
      open.onerror=()=>reject(open.error);
      open.onsuccess=()=>{
        const db=open.result,tx=db.transaction('media',operation==='get'?'readonly':'readwrite'),store=tx.objectStore('media');
        const req=operation==='put'?store.put(file,key):operation==='delete'?store.delete(key):store.get(key);
        tx.oncomplete=()=>{db.close();resolve(req.result);};
        tx.onabort=()=>{db.close();reject(tx.error);};
      };
    });
  }
  let storedKey=null,previousKey=null;
  window.WhaleVideos={
    keep(key){for(const old of [previousKey,storedKey])if(old && old!==key)storeFile('delete',old).catch(()=>{});previousKey=null;storedKey=key;},
    async import(file,current){
      const v=await decodeVideo(URL.createObjectURL(file));
      try{
        if(!current())return '';
        const c=document.createElement('canvas');c.width=Math.min(v.videoWidth,640);c.height=Math.max(1,Math.round(c.width*v.videoHeight/v.videoWidth));
        c.getContext('2d').drawImage(v,0,0,c.width,c.height);const thumb=c.toDataURL('image/jpeg',.8);
        const key=crypto.randomUUID();await storeFile('put',key,file);
        if(!current()){await storeFile('delete',key);return '';}previousKey=storedKey;
        release(custom);custom=v;syncVideo(paused);return {key,thumb};
      }finally{if(v!==custom)release(v);}
    },
    async restore(key){storedKey=key;try{const file=await storeFile('get',key);if(!file)return false;const v=await decodeVideo(URL.createObjectURL(file));if(custom){release(v);return true;}custom=v;syncVideo(paused);return true;}catch{return false;}}
  };
  window.WhaleScenery={select,syncVideo,paint,poster,localPhase,get phase(){return phase;},get choice(){return choice;},
    choose(next){if(next!=='auto'&&!Object.hasOwn(scenes,next))return;choice=next;try{localStorage.setItem('whalechat.coast-phase.v1',next);}catch{}updatePhase();},
    get source(){return movie()?'video':picture?renderer.kind:'loading';}
  };
})();
