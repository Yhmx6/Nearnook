const fs=require('fs'),path=require('path'),assert=require('assert/strict');
module.exports=async({call,evaluate,out})=>{
 await evaluate('document.fonts.ready');
 assert(await evaluate("document.fonts.check('14px \"Whale Sarasa\"') && getComputedStyle(document.documentElement).getPropertyValue('--wc-r-island').trim()==='24px'"));
 const geometry=await evaluate("['header','#compose','#messages article','#send'].map(s=>{const e=document.querySelector(s),c=getComputedStyle(e);return {s,r:parseFloat(c.borderTopLeftRadius),h:parseFloat(c.height)}})");
 assert(geometry[0].r===24&&geometry[1].r===24&&geometry[2].r===18&&geometry[3].r>=17&&geometry[3].h===34);
 const scrollBounds=[];
 for(const size of [{width:390,height:844},{width:1440,height:960},{width:390,height:540}]){
  await call('Emulation.setDeviceMetricsOverride',{...size,deviceScaleFactor:1,mobile:true});
  for(const tall of [false,true])for(const end of [false,true]){
   await evaluate(`(()=>{document.querySelector('#draft').style.height='${tall?180:64}px';const list=document.querySelector('#messages');list.scrollTop=${end?'list.scrollHeight':'0'}})()`);
   const b=await evaluate(`(()=>{const list=document.querySelector('#messages'),r=list.getBoundingClientRect(),c=document.querySelector('#compose').getBoundingClientRect(),s=getComputedStyle(list);return {listBottom:r.bottom,composerTop:c.top,composerBottom:c.bottom,viewport:innerHeight,overflow:s.overflowY,pageHeight:document.documentElement.scrollHeight,scrollable:list.scrollHeight>list.clientHeight}})()`);
   assert(b.listBottom<=b.composerTop&&b.composerBottom<=b.viewport&&b.pageHeight<=b.viewport&&b.overflow==='auto',JSON.stringify(b));scrollBounds.push({size,tall,end,...b});
  }
 }
 await call('Emulation.setDeviceMetricsOverride',{width:390,height:844,deviceScaleFactor:1,mobile:true});await evaluate("(()=>{document.querySelector('#draft').style.height='';const list=document.querySelector('#messages');list.scrollTop=list.scrollHeight})()");
 const contrasts=[];
 for(const tone of ['dawn','day','dusk','night']){
  await evaluate(`document.documentElement.dataset.sceneTone='${tone}'`);await new Promise(r=>setTimeout(r,250));
  const c=await require('./GlassTextContrast.cjs').auditText(call,evaluate,x=>x('Page.captureScreenshot',{format:'png'}),5);
  fs.writeFileSync(path.join(out,'mobile-'+tone+'-contrast.json'),JSON.stringify(c,null,2));assert(c.minimum>=5&&!c.failures.length,JSON.stringify(c));contrasts.push({tone,...c});
 }
 await call('Emulation.setEmulatedMedia',{features:[{name:'prefers-reduced-motion',value:'reduce'}]});assert(await evaluate("getComputedStyle(document.querySelector('header'),'::after').animationName==='none'"));await call('Emulation.setEmulatedMedia',{features:[]});
 await evaluate("document.documentElement.dataset.sceneTone='day'");
 const response=await evaluate("fetch('/theme.css').then(r=>({status:r.status,type:r.headers.get('content-type')}))");assert(response.status===200&&response.type.startsWith('text/css'));
 assert(await evaluate("fetch('/fonts/../../conversation.json').then(r=>r.status===401||r.status===404)"));
 fs.writeFileSync(path.join(out,'mobile-geometry.json'),JSON.stringify({passed:true,geometry,scrollBounds,contrasts,themeServed:true,privatePathDenied:true},null,2));console.log('PASS mobile shared tokens, separate composer row, 4-phase 5.0 contrast and public-asset allowlist');
};
