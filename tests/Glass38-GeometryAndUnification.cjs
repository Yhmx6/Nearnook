const fs=require('fs'),path=require('path'),assert=require('assert/strict');
module.exports=async(ctx)=>{
 const {phase,evaluate,call,click,evidence}=ctx;
 if(phase!=='v38')return require('./Glass37-HandwritingAndAurora.cjs')({...ctx,phase:phase.replace('v38','v37')});
 const checks=[],samples=[],pause=ms=>new Promise(r=>setTimeout(r,ms));
 const check=(ok,msg)=>{assert(ok,msg);checks.push(msg);console.log('PASS '+msg)};
 const run=async view=>{await evaluate(`WhaleWorkbench.run({action:'view',value:${JSON.stringify(view)}})`);await pause(850)};
 const groups={24:'.nav-rail,.index-pane,.archive-sheet,.composer-card,#modalSheet,.command-palette,#wallpaperDialog,#avatarProfileDialog,#quickCompanionPopover',18:'.photo-card,.diary-card,.reading-card,.shelf-book,.discovery-banner,.living-portrait,.persona-card,.timeline-item,.archive-directory,.msg-bubble,.workbench-editor',12:'.photo-card-media,.photo-card-media img,.reading-quote,.reading-comment,.workbench-editor textarea,.index-card,#threadSelection,.command-option,.wall-option,.wall-sample'};
 check(await evaluate("['.stage-root','#shellScene','#appWindow'].every(s=>{const c=getComputedStyle(document.querySelector(s));return [c.borderTopLeftRadius,c.borderTopRightRadius,c.borderBottomLeftRadius,c.borderBottomRightRadius].every(x=>x==='18px')})"),'还原窗口四角均18px');
 await evaluate("chrome.webview.postMessage({action:'window',value:'maximize'})");await ctx.wait("document.documentElement.classList.contains('window-maximized')",'最大化');
 check(await evaluate("['.stage-root','#shellScene','#appWindow'].every(s=>getComputedStyle(document.querySelector(s)).borderRadius==='0px')"),'最大化四角归零');
 await evaluate("chrome.webview.postMessage({action:'window',value:'maximize'})");await ctx.wait("!document.documentElement.classList.contains('window-maximized')",'还原');await pause(300);
 async function geometry(label){
  const values=await evaluate(`(()=>{const groups=${JSON.stringify(groups)},out=[];for(const [want,sel] of Object.entries(groups))for(const e of document.querySelectorAll(sel)){if(!e.getClientRects().length||!e.offsetWidth||getComputedStyle(e).visibility==='hidden')continue;const c=getComputedStyle(e);out.push({target:e.id||e.className,want:e.matches(".msg-bubble")&&e.closest(".msg-row.bot:is(.group-middle,.group-last)")?8:+want,actual:parseFloat(c.borderTopLeftRadius)})}return out})()`);
  samples.push({label,values});check(values.length>0&&values.every(v=>v.actual===v.want),label+' 五级圆角 '+JSON.stringify(values.filter(v=>v.actual!==v.want)));
  const pills=await evaluate(`(()=>{const out=[];for(const e of document.querySelectorAll('.workbench-search,.workbench-action,.command-trigger,.icon-segments>button,.search-box,#modalSheet .close-btn,[data-close-modal]')){if(!e.offsetWidth||!e.getClientRects().length)continue;const s=getComputedStyle(e);out.push({target:e.id||e.className,height:parseFloat(s.height),radius:parseFloat(s.borderTopLeftRadius)})}return out})()`);
  check(pills.every(p=>p.height===34&&p.radius>=17),label+' 工具栏34px胶囊 '+JSON.stringify(pills.filter(p=>p.height!==34||p.radius<17)));
 }
 for(const tone of ['day','night'])for(const view of ['chat','photos','diary','shelf','growth']){
  await evaluate(`WhaleScenery.choose('${tone}')`);await run(view);await geometry(tone+' '+view);
  const margins=await evaluate(`(()=>{const out=[];for(const s of ${JSON.stringify(['.nav-rail','.index-pane','.composer-card','.archive-sheet'])}){for(const e of document.querySelectorAll(s))if(e?.offsetWidth&&e.getClientRects().length){const r=e.getBoundingClientRect();out.push({s,transform:getComputedStyle(e).transform,margin:getComputedStyle(e).margin,parentHeight:e.parentElement.getBoundingClientRect().height,parentBottom:e.parentElement.getBoundingClientRect().bottom,bottom:document.querySelector('#appWindow').getBoundingClientRect().bottom-r.bottom})}}return out})()`);
  check(margins.every(m=>Math.abs(m.bottom-12)<=2),view+' 外沿12px '+JSON.stringify(margins));
  check(await evaluate("getComputedStyle(document.querySelector('.subview-scroll'),'::after').content==='none'"),'底部无灰条伪元素');
 }
 await evaluate("WhaleWorkbench.open()");await pause(200);await geometry('速览');await call('Input.dispatchKeyEvent',{type:'keyDown',key:'Escape',code:'Escape',windowsVirtualKeyCode:27});
 await evaluate("WhaleWorkbench.run({action:'book',value:'key-v1'})");await pause(500);await geometry('共读弹层');await click('[data-close-modal]');
 await run('chat');await click('#railAvatarBtn');await geometry('伴侣资料');await click('#avatarProfileClose');
 await click('#wallpaperOpen');await geometry('壁纸弹层');await click('#wallpaperDialog .close-btn');
 await click('#quickCompanionBtn');await geometry('陪伴快捷浮层');await click('#quickCompanionBtn');
 fs.writeFileSync(path.join(evidence,'geometry-checks.json'),JSON.stringify({passed:true,checks,samples},null,2));
 await require('./Glass37-HandwritingAndAurora.cjs')({...ctx,phase:'v37',contrastThreshold:5});
};
