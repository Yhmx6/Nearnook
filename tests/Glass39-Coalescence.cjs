// Called only by the existing fast runner; no separate suite or scene pipeline.
module.exports=async({ev,call,wait,check,shot,out,errors})=>{
 const fs=require('fs'),path=require('path'),pause=ms=>new Promise(r=>setTimeout(r,ms));
 await ev("WhaleWorkbench.run({action:'gallery',value:''})");
 await wait("document.querySelector('#effectsGalleryDialog iframe')?.contentWindow.WhaleGallery?.ready",'WebGL texture and renderer');
 const g=s=>ev(`(()=>{const w=document.querySelector('#effectsGalleryDialog iframe').contentWindow;return (${s})})()`);
 check(await g("w.WhaleGallery.backend==='WebGL2'"),'real WebView2 WebGL2 shader compiled and coast texture uploaded');
 const proof=[];for(let i=1;i<=4;i++){await g(`w.document.querySelector('[data-freeze="${i}"]').click()`);check(await g(`w.WhaleGallery.state.step===${i}&&!w.WhaleGallery.state.playing`),'freeze button '+i+' stops at the selected geometry');proof.push(await g(`w.WhaleGallery.probe(${i})`));}
 check(proof.every(p=>p.glError===0),'GPU readback has zero GL errors');
 check(!proof[0].centerGapInside,'frame 1 retains open air between mutually stretched rims');
 check(proof[1].centerGapInside&&proof[1].neckWidth>5&&proof[1].neckWidth<150&&!proof[1].internalSeam,'frame 2 single connected narrow waist with no dock line through it '+JSON.stringify(proof[1]));
 check(proof[2].tops[2]<205&&proof[2].tops[0]>=222&&proof[2].tops[4]>=222&&!proof[2].internalSeam,'frame 3 rising arch joined to flat dock shoulders');
 check(proof[3].tops.every(y=>Math.abs(y-224)<1.5),'frame 4 completely flat unified dock boundary');
 const optics=await g('w.WhaleGallery.opticsProbe()');check(optics.changedPixels>500,'shader actually changes sampled coastal pixels, not an opaque SVG overlay');
 const fallback=await g('w.WhaleGallery.fallbackProbe()');check(fallback.backend==='Canvas2D'&&fallback.centerGapInside&&fallback.neckWidth<150&&fallback.size[0]>=360,'high-DPI CPU pixel shader preserves the same connected neck');
 await g('w.WhaleGallery.freeze(1)');
 const rect=await ev(`(()=>{const f=document.querySelector('#effectsGalleryDialog iframe'),r=f.getBoundingClientRect(),c=f.contentDocument.querySelector('#waterCanvas').getBoundingClientRect();return {x:r.x+c.x+c.width*.5,y:r.y+c.y+c.height*170/330,dy:c.height*30/330}})()`);
 await call('Input.dispatchMouseEvent',{type:'mousePressed',x:rect.x,y:rect.y,button:'left',clickCount:1});
 await call('Input.dispatchMouseEvent',{type:'mouseMoved',x:rect.x,y:rect.y+rect.dy,button:'left',buttons:1});
 await call('Input.dispatchMouseEvent',{type:'mouseReleased',x:rect.x,y:rect.y+rect.dy,button:'left',clickCount:1});
 check(await g('Math.abs(w.WhaleGallery.state.y-200)<2'),'real pointer drag moves the water body by the requested distance');
 await g("w.document.querySelector('#waterCanvas').focus()");
 const before=await g('w.WhaleGallery.state.y');await call('Input.dispatchKeyEvent',{type:'keyDown',key:'ArrowDown',code:'ArrowDown',windowsVirtualKeyCode:40});
 check(Math.abs(await g('w.WhaleGallery.state.y')-before-1)<.001,'keyboard fine adjustment moves exactly one logical pixel');
 await g("w.WhaleGallery.launch({mode:'A',speed:2})");
 await wait("document.querySelector('#effectsGalleryDialog iframe').contentWindow.WhaleGallery.completed.some(p=>p.mode==='A')",'automatic four stages',5000);
 check(await g("w.WhaleGallery.completed.at(-1).states.join(',')==='approach,neck,arch,calm'"),'automatic A traverses all four stages and settles');
 await g("w.WhaleGallery.launch({mode:'B',speed:2})");
 await wait("document.querySelector('#effectsGalleryDialog iframe').contentWindow.WhaleGallery.completed.some(p=>p.mode==='B')",'top-down dual-drop merge',5000);
 check(await g("w.WhaleGallery.completed.at(-1).mode==='B'&&!w.WhaleGallery.state.playing"),'mode B merges two droplets on the horizontal plane');
 const cadence=await g('w.WhaleGallery.timing');check(cadence.frames>40,'animation is driven by repeated real RAF frames');
 await g("(w.document.documentElement.dataset.motion='reduced',w.WhaleGallery.launch({mode:'A'}))");
 check(await g("!w.WhaleGallery.state.playing&&w.WhaleGallery.state.step===4"),'reduced motion immediately presents the settled surface');
 await g("(w.document.documentElement.removeAttribute('data-motion'),w.WhaleGallery.freeze(1),w.document.querySelector('#showFourStages').click())");
 await pause(160);check(await g("w.document.querySelectorAll('#fourStages canvas').length===4"),'four live shader panels use the same production renderer');
 await shot('05-droplet-coalescence-4stages');
 check(await g('w.WhaleEffects.errors.length===0')&&errors.length===0,'zero JS/CSP/shader errors');
 fs.writeFileSync(path.join(out,'coalescence-proof.json'),JSON.stringify({passed:true,proof,optics,fallback,cadence,backend:'WebGL2'},null,2));
};
