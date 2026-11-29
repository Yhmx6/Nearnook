const fs=require('fs'),path=require('path'),assert=require('assert/strict');
module.exports=async({phase,click,wait,evaluate,evidence})=>{
 if(phase.startsWith('v33-sky-')){
   const tone=phase.endsWith('night')?'night':'day';
   await click('[data-nav="chat"]');await click('#wallpaperOpen');await click(`[data-phase="${tone}"]`);await click('#wallpaperDialog .close-btn');
   await new Promise(r=>setTimeout(r,900));await click('[data-nav="desk"]');
   await evaluate(`chrome.webview.postMessage({action:'deskSection',value:'sky'})`);
   await wait("document.querySelector('.desk-sections')?.getBoundingClientRect().width>100",'原生侧栏可见');
   await new Promise(r=>setTimeout(r,500));
 }
 await evaluate(`window.__nativeCapture=null;window.__nativeHandler=e=>{if(e.data.kind==='nativeCapture'){window.__nativeCapture=e.data;chrome.webview.removeEventListener('message',window.__nativeHandler)}};chrome.webview.addEventListener('message',window.__nativeHandler);chrome.webview.postMessage({action:'nativeCapture'})`);
 await wait('!!window.__nativeCapture','原生 320ms + ApplicationIdle');
 const state=await evaluate('window.__nativeCapture');assert(state.idle&&state.delayMs>=320);assert(state.pages.length>0);assert(state.pages.every(p=>p.opacity===1));
 assert(state.alphas.every(a=>a>=.54&&a<=.62));
 if(phase.startsWith('v33-sky-'))assert.equal(state.skyNight,phase.endsWith('night'));
 fs.writeFileSync(path.join(evidence,phase+'-settled.json'),JSON.stringify(state,null,2));console.log('PASS native reveal Opacity=1, 320ms + ApplicationIdle, frost 54–62%');
};
