/* Shared foreground loupe. Business state stays on the original native buttons. */
(() => {
  'use strict';
  const mounted=new Map(),wheelHolds=new Map();
  const reducedMotion=matchMedia('(prefers-reduced-motion:reduce)');
  const solid=matchMedia('(prefers-reduced-transparency:reduce),(forced-colors:active),(prefers-contrast:more)');
  const quiet=()=>reducedMotion.matches || solid.matches || document.documentElement.dataset.motion==='reduced';
  // Same fixed-step spring as the existing liquidUI engine, shared with kit.html.
  function createSpring(initial, onUpdate, {stiffness=330,damping=20}={}) {
    let value=initial,velocity=0,target=initial,frame=0,last=0;
    function step(now) {
      let remaining=Math.min(.1,(now-last)/1000||1/60);last=now;
      while(remaining>1e-6){const dt=Math.min(1/120,remaining);velocity+=(-stiffness*(value-target)-damping*velocity)*dt;value+=velocity*dt;remaining-=dt;}
      if(Math.abs(velocity)<.01 && Math.abs(value-target)<.001){value=target;velocity=0;frame=0;onUpdate(value,0);return;}
      onUpdate(value,velocity);frame=requestAnimationFrame(step);
    }
    return {set(next,{immediate=false}={}){target=next;if(immediate||quiet()){cancelAnimationFrame(frame);frame=0;value=next;velocity=0;onUpdate(value,0);return;}if(!frame){last=performance.now();frame=requestAnimationFrame(step);}},stop(){cancelAnimationFrame(frame);frame=0;}};
  }
  function track(group) {
    if(mounted.has(group))return mounted.get(group);
    group.classList.add('glass-group');
    if(getComputedStyle(group).position==='static')group.style.position='relative';
    const marker=document.createElement('span');marker.className='glass-marker';marker.dataset.wcGlass='magnifier';marker.setAttribute('aria-hidden','true');
    const viewport=document.createElement('div');viewport.className='wc-loupe-viewport';viewport.setAttribute('aria-hidden','true');viewport.inert=true;
    const clone=document.createElement('div');clone.className='wc-loupe-clone';viewport.append(clone);group.append(marker,viewport);
    let last=null,from,to,base,p=1,v=0,holding=false,pointer=null,scrubbed=false,syncFrame=0;
    let wheelLift=0,wheelTimer=0,wheelDelta=0,wheelAt=-Infinity,wheelTick=-Infinity;
    const wheelKey=(group.closest('.view-panel')?.id||'shell')+':'+(group.id||[...group.classList].filter(c=>c!=='glass-group').join('.'));
    const buttons=()=>[...group.children].filter(e=>e.tagName==='BUTTON');
    const active=()=>buttons().find(e=>e.matches('.active,[aria-pressed=true],[aria-selected=true]'));
    function syncMirror(){
      syncFrame=0;clone.replaceChildren();
      for(const button of buttons()){
        const copy=button.cloneNode(true);
        copy.querySelectorAll('.lg-surface,.glass-marker,canvas,.wc-ripple-clip').forEach(e=>e.remove());
        const originals=[button,...button.querySelectorAll('*')].filter(e=>!e.closest('.lg-surface,.glass-marker,canvas,.wc-ripple-clip'));
        [copy,...copy.querySelectorAll('*')].forEach((node,i)=>{
          for(const attr of [...node.attributes])if(attr.name==='id'||attr.name==='name'||attr.name==='for'||attr.name==='tabindex'||attr.name.startsWith('aria-')||attr.name.startsWith('data-')||attr.name.startsWith('on'))node.removeAttribute(attr.name);
          if(!originals[i])return;
          const style=getComputedStyle(originals[i]);
          for(const key of ['display','align-items','justify-content','flex-direction','gap','font-family','font-size','font-weight','font-style','line-height','letter-spacing','text-align','white-space','padding','box-sizing','width','height','color','fill','stroke','stroke-width','margin','border-radius'])node.style.setProperty(key,style.getPropertyValue(key));
        });
        copy.tabIndex=-1;copy.disabled=true;
        Object.assign(copy.style,{position:'absolute',left:button.offsetLeft+'px',top:button.offsetTop+'px',width:button.offsetWidth+'px',height:button.offsetHeight+'px',margin:'0',transform:'none',transition:'none',animation:'none',background:'transparent',border:'0',boxShadow:'none',opacity:'1',pointerEvents:'none'});
        clone.append(copy);
      }
      clone.style.width=group.clientWidth+'px';clone.style.height=group.clientHeight+'px';
    }
    function paint(){
      if(!to)return;
      const lerp=k=>from[k]+(to[k]-from[k])*p;
      base={x:lerp('x'),y:lerp('y'),w:lerp('w'),h:lerp('h')};
      const moving=Math.abs(1-p)>.008||Math.abs(v)>.02;
      const flight=quiet()?0:Math.max(wheelLift,holding?1:moving?Math.min(1,Math.sin(Math.min(1,Math.max(0,p))*Math.PI)*1.05+Math.min(.65,Math.abs(v)*.09)):0);
      const dx=to.x-from.x,dy=to.y-from.y,vertical=Math.abs(dy)>Math.abs(dx);
      const stretch=flight?Math.min(vertical?14:22,Math.hypot(dx,dy)*Math.abs(v)*.035):0;
      const w=base.w*(1+.28*flight)+(vertical?-stretch*.18:stretch),h=base.h*(1+.36*flight)+(vertical?stretch:-stretch*.18);
      const cx=base.x+base.w/2,cy=base.y+base.h/2,x=cx-w/2,y=cy-h/2;
      marker.style.transform=`translate(${x}px,${y}px) scale(${w/to.w},${h/to.h})`;
      if(flight>.02)group.dataset.magnifying='true';else delete group.dataset.magnifying;
      viewport.style.opacity=String(Math.min(1,flight*2.2));
      viewport.style.clipPath=`inset(${y+18}px ${group.clientWidth+18-x-w}px ${group.clientHeight+18-y-h}px ${x+18}px round ${marker.style.borderRadius})`;
      clone.style.transformOrigin=`${cx}px ${cy}px`;clone.style.transform=`scale(${1+.36*flight})`;
      // Local frost replaces the unscaled foreground below the mirror, avoiding double glyphs.
      viewport.style.setProperty('--loupe-veil',String(Math.min(1,flight*2.2)));
    }
    const spring=createSpring(1,(value,velocity)=>{p=value;v=velocity;paint();});
    const wheelSpring=createSpring(0,value=>{wheelLift=Math.max(0,Math.min(1,value));paint();});
    function wheel(e){
      const choices=buttons().filter(b=>!b.disabled&&b.getAttribute('aria-disabled')!=='true'&&b.offsetWidth&&(!group.matches('.nav-rail')||['chat','books','growth'].includes(b.dataset.nav)));
      if(choices.length<2)return;
      const raw=Math.abs(e.deltaY)>=Math.abs(e.deltaX)?e.deltaY:e.deltaX;if(!raw)return;
      e.preventDefault();e.stopPropagation();
      const delta=raw*(e.deltaMode===1?16:e.deltaMode===2?group.clientHeight:1),now=performance.now();
      if(now-wheelTick>220||Math.sign(delta)!==Math.sign(wheelDelta))wheelDelta=0;
      wheelTick=now;wheelHolds.set(wheelKey,now+360);clearTimeout(wheelTimer);wheelSpring.set(1,{immediate:true});
      wheelTimer=setTimeout(()=>wheelSpring.set(0),360);
      if(now-wheelAt<135){wheelDelta=0;return;}
      wheelDelta+=delta;if(Math.abs(delta)<80&&Math.abs(wheelDelta)<45)return;
      const index=choices.indexOf(active()),next=Math.max(0,Math.min(choices.length-1,(index<0?0:index)+Math.sign(wheelDelta)));
      wheelDelta=0;wheelAt=now;
      if(choices[next]!==active()){choices[next].click();move();syncMirror();paint();}
    }
    function move(immediate=false){
      const button=active();if(!button||!button.offsetWidth)return;
      const next={x:button.offsetLeft,y:button.offsetTop,w:button.offsetWidth,h:button.offsetHeight};
      if(!immediate&&last===button&&to&&Object.keys(next).every(k=>next[k]===to[k]))return;
      from=base||next;to=next;
      marker.style.width=to.w+'px';marker.style.height=to.h+'px';marker.style.transformOrigin='0 0';
      marker.style.borderRadius=group.matches('.nav-rail,.desk-tabs,.archive-directory')?'18px':'999px';
      spring.set(0,{immediate:true});spring.set(1,{immediate:immediate||!last||quiet()});last=button;
    }
    function schedule(){if(!syncFrame)syncFrame=requestAnimationFrame(()=>{syncMirror();move();});}
    const observer=new MutationObserver(records=>{if(records.some(r=>!viewport.contains(r.target)&&r.target!==marker))schedule();});
    observer.observe(group,{subtree:true,childList:true,characterData:true,attributes:true,attributeFilter:['class','aria-pressed','aria-selected','disabled','title']});
    const resize=new ResizeObserver(()=>{syncMirror();move(true);});resize.observe(group);buttons().forEach(b=>resize.observe(b));
    function down(e){const button=e.target.closest('button');if(e.button!==0||!e.isPrimary||button?.parentElement!==group||button.disabled)return;pointer=e.pointerId;holding=true;scrubbed=false;button.setPointerCapture(e.pointerId);syncMirror();paint();}
    function drag(e){if(!holding||e.pointerId!==pointer)return;const button=document.elementFromPoint(e.clientX,e.clientY)?.closest('button');if(button?.parentElement===group&&!button.disabled&&button!==active()){scrubbed=true;button.click();move();}}
    function release(e){if(e?.pointerId!==undefined&&e.pointerId!==pointer)return;if(!holding)return;holding=false;pointer=null;move();paint();}
    function click(e){if(scrubbed && e.isTrusted){e.preventDefault();e.stopImmediatePropagation();scrubbed=false;}}
    group.addEventListener('pointerdown',down);group.addEventListener('lostpointercapture',release);group.addEventListener('click',click,true);
    group.addEventListener('wheel',wheel,{passive:false});
    window.addEventListener('pointermove',drag);window.addEventListener('pointerup',release);window.addEventListener('pointercancel',release);window.addEventListener('blur',release);
    const api={move,refresh(){syncMirror();move(true);},dispose(){spring.stop();wheelSpring.stop();clearTimeout(wheelTimer);group.removeEventListener('wheel',wheel);resize.disconnect();observer.disconnect();cancelAnimationFrame(syncFrame);group.removeEventListener('pointerdown',down);group.removeEventListener('lostpointercapture',release);group.removeEventListener('click',click,true);window.removeEventListener('pointermove',drag);window.removeEventListener('pointerup',release);window.removeEventListener('pointercancel',release);window.removeEventListener('blur',release);marker.remove();viewport.remove();mounted.delete(group);}};
    mounted.set(group,api);syncMirror();move(true);
    const remaining=(wheelHolds.get(wheelKey)||0)-performance.now();
    if(remaining>0){wheelSpring.set(1,{immediate:true});wheelTimer=setTimeout(()=>wheelSpring.set(0),remaining);}
    return api;
  }
  const refresh=()=>mounted.forEach(api=>api.refresh());
  reducedMotion.addEventListener('change',refresh);solid.addEventListener('change',refresh);
  new MutationObserver(refresh).observe(document.documentElement,{attributes:true,attributeFilter:['data-motion','data-scene-tone']});
  window.WhaleLoupe={track};
  if(!document.querySelector('#appWindow'))document.querySelectorAll('.wc-segmented').forEach(track);
})();
