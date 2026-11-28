const assert=require('node:assert/strict');
module.exports=async function({phase,click,wait,evaluate}){
  const playing="document.documentElement.dataset.wallMotion==='video' && document.querySelector('#shellScene video')?.currentTime>0";
  if(phase==='v28-restart'){
    await wait(playing,'重启后从 IndexedDB 恢复视频');
    assert(await evaluate("document.fonts.check('16px \"Whale Sarasa\"') && WhalePhotoCore.scenes.night.file==='coast-night'"));
    assert(await evaluate("whaleWallMotion.snapshot().startsWith('data:image/jpeg;base64,')"));
    return;
  }
  await click('[data-nav="chat"]');await click('#wallpaperOpen');
  await evaluate(`(async()=>{
    const c=document.createElement('canvas');c.width=160;c.height=96;
    const g=c.getContext('2d');g.fillStyle='#345a76';g.fillRect(0,0,160,96);
    const stream=c.captureStream(12), recorder=new MediaRecorder(stream,{mimeType:'video/webm;codecs=vp8'}),parts=[];
    recorder.ondataavailable=e=>parts.push(e.data);const end=new Promise(r=>recorder.onstop=r);
    recorder.start();for(let i=0;i<8;i++){g.fillStyle='#b3d4e6';g.fillRect(i*20,40,10,3);await new Promise(r=>setTimeout(r,100));}
    recorder.stop();await end;stream.getTracks().forEach(t=>t.stop());
    const dt=new DataTransfer();dt.items.add(new File(parts,'测试.webm',{type:'video/webm'}));
    wallpaperFile.files=dt.files;wallpaperFile.dispatchEvent(new Event('change'));
  })()`);
  await wait(playing,'导入视频后播放');await wait('!wallpaperDialog.open','背景设定已落盘');
  await click('[data-nav="desk"]');
  await wait("document.documentElement.classList.contains('desk-docked') && document.querySelector('#shellScene video').paused",'控制台暂停解码');
  await click('[data-nav="chat"]');await wait("!document.querySelector('#shellScene video').paused",'返回聊天继续播放');
};
