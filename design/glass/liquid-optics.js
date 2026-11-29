/* Native Chromium backdrop lenses sample the compositor's SourceGraphic.
   The independent liquid-loupe foreground mirrors only button labels/icons. */
(() => {
  'use strict';
  const ns = 'http://www.w3.org/2000/svg';
  const presets = {
    // Optical depth and uniform pre-refraction blur (CSS px), saturation.
    stage:[19,9.5,1.45], card:[16,6.5,1.48], droplet:[13,3,1.56],
    pill:[8,3,1.48], lens:[29,1.2,1.62], bubble:[9,14,1.62], magnifier:[32,.45,1.75]
  };
  const defaults = {
    '.wc-stage-sheet':'stage', '.wc-card,.wc-topbar,.wc-composer':'card',
    '.wc-bubble,.msg-bubble':'bubble', '.glass-group>.glass-marker':'magnifier',
    '.wc-popover,.wc-popover-surface,.wc-control-surface':'droplet',
    '.wc-btn--secondary,.wc-pill':'pill', '.wc-segmented,.wc-switch':'droplet'
  };
  const selector = ['[data-wc-glass]', ...Object.keys(defaults)].join(',');
  const reduce = matchMedia('(prefers-reduced-transparency:reduce), (forced-colors:active), (prefers-contrast:more)');
  const motion = matchMedia('(prefers-reduced-motion:reduce)');
  const cache = new Map(), mounted = new Map(), dirty = new Set(), building = new Set();
  let serial = 0, frame = 0;
  function svg(tag, attrs, parent) {
    const node = document.createElementNS(ns,tag);
    for (const [key,value] of Object.entries(attrs)) node.setAttribute(key,value);
    parent?.append(node);
    return node;
  }
  const library = svg('svg',{width:0,height:0,'aria-hidden':'true',focusable:'false'},document.body);
  library.style.cssText = 'position:absolute;pointer-events:none;overflow:hidden';
  const defs = svg('defs',{},library);

  // Each inward contour is a p=3.6 rounded rectangle. Shrinking the
  // corner radius with the contour avoids the diagonal normal jump of an
  // ordinary box-distance field beyond the centre of a small corner.
  function displacement(w,h,radii,band,preset,depth) {
    const canvas=document.createElement('canvas');
    const density=Math.min(1,1400/w,1000/h);
    canvas.width=Math.ceil(w*density); canvas.height=Math.ceil(h*density);
    const ctx=canvas.getContext('2d'), pixels=ctx.createImageData(canvas.width,canvas.height);
    const data=pixels.data, half=Math.min(w,h)/2, p=3.6;
    new Uint32Array(data.buffer).fill(0xff008080);
    const largest=Math.max(...radii), skip=Math.ceil((largest+band)*canvas.width/w)+1;
    const incidence=1.30, deflection=Math.tan(incidence-Math.asin(Math.sin(incidence)/1.52));
    for(let y=0;y<canvas.height;y++) {
      const py=(y+.5)*h/canvas.height-h/2, dy=h/2-Math.abs(py);
      for(let x=0;x<canvas.width;x++) {
        if(dy>band+largest && x===skip && canvas.width>2*skip) x=canvas.width-skip;
        const px=(x+.5)*w/canvas.width-w/2, dx=w/2-Math.abs(px);
        const r=radii[py<0 ? (px<0?0:1) : (px<0?3:2)], radiusRatio=r/half;
        let inside=Math.min(dx,dy), nx=+(dx<dy), ny=+(dy<=dx);
        const radiusAtFace=r-inside*radiusRatio;
        if(radiusAtFace>Math.abs(dx-dy)) {
          // Solve F(t) = ||positive(q(t))||p - r(t) = 0. The start is
          // an upper bound; convexity gives monotone Newton convergence.
          for(let step=0;step<6;step++) {
            const radius=r-inside*radiusRatio;
            const cx=Math.max(0,radius+inside-dx), cy=Math.max(0,radius+inside-dy);
            const norm=(cx**p+cy**p)**(1/p);
            if(!norm) break;
            const gx=(cx/norm)**(p-1), gy=(cy/norm)**(p-1);
            const normalLength=Math.hypot(gx,gy);
            nx=gx/normalLength; ny=gy/normalLength;
            const delta=(norm-radius)/((1-radiusRatio)*(gx+gy)+radiusRatio);
            inside-=delta;
            if(Math.abs(delta)<.015) break;
          }
        }
        if(inside>=band || inside<=-1.5) continue;
        const u=Math.max(0,inside)/band;
        const profile=preset==='bubble' ? (1-u)**2.2 : (1-u)**2.8*(1+.8*u);
        const t=Math.min(1,Math.max(0,-inside/1.5));
        const coverage=1-t*t*t*(10+t*(-15+6*t));
        const travel=profile*deflection*coverage;
        const i=4*(y*canvas.width+x);
        // A convex lens samples towards its centre, not across its own rim.
        if(preset==='magnifier') {
          // Full convex barrel: a 1.36x centre with extra curvature at the meniscus.
          const rx=px/(w/2), ry=py/(h/2), radial=Math.max(Math.abs(rx),Math.abs(ry));
          const bend=(1-1/1.36)*(1+.22*radial**4)*coverage;
          data[i]=128-127*Math.max(-1,Math.min(1,px*bend/depth));
          data[i+1]=128-127*Math.max(-1,Math.min(1,py*bend/depth));
        } else {
          data[i]=128-127*nx*Math.sign(px)*travel;
          data[i+1]=128-127*ny*Math.sign(py)*travel;
        }
      }
    }
    ctx.putImageData(pixels,0,0);
    return canvas.toDataURL('image/png');
  }
  async function build(entry,w,h,radii,preset) {
    const [opticalDepth,frost,saturation]=presets[preset];
    const half=Math.min(w,h)/2;
    const band=preset==='card' || preset==='stage' ? Math.min(46,.9*half) : half;
    const depth=preset==='magnifier' ? Math.max(w,h)*.22 : Math.min(opticalDepth,.52*band);
    const url=displacement(w,h,radii,band,preset,depth), img=new Image();
    img.src=url;
    await img.decode();
    const filter=svg('filter',{id:entry.id,filterUnits:'userSpaceOnUse',primitiveUnits:'userSpaceOnUse',
      x:0,y:0,width:w,height:h,'color-interpolation-filters':'sRGB'},defs);
    entry.node=filter;
    svg('feImage',{href:url,width:w,height:h,preserveAspectRatio:'none',result:'normal'},filter);
    svg('feGaussianBlur',{in:'SourceGraphic',stdDeviation:frost,edgeMode:'duplicate',result:'softScene'},filter);
    for (const [i,channel] of ['red','green','blue'].entries()) {
      svg('feDisplacementMap',{in:'softScene',in2:'normal',xChannelSelector:'R',yChannelSelector:'G',
        scale:2*depth*(preset==='magnifier'?[.76,1,1.26]:[.88,1,1.14])[i],result:'bent'},filter);
      const values=new Array(20).fill(0); values[i*6]=1; values[19]=1;
      svg('feColorMatrix',{in:'bent',type:'matrix',values:values.join(' '),result:channel},filter);
    }
    const add={operator:'arithmetic',k1:0,k2:1,k3:1,k4:0};
    svg('feComposite',{...add,in:'red',in2:'green',result:'rg'},filter);
    svg('feComposite',{...add,in:'rg',in2:'blue',result:'glass'},filter);
    svg('feColorMatrix',{in:'glass',type:'saturate',values:saturation},filter);
  }
  function prune() {
    // Active filters are pinned. Retain only a small LRU of idle shapes.
    const idle = [...cache].filter(([,e])=>!e.refs && e.node);
    for(const [key,e] of idle.slice(0,Math.max(0,idle.length-12))) {
      e.node.remove(); cache.delete(key);
    }
  }
  function release(el,state) {
    if(state.entry) { state.entry.refs--; state.entry=null; }
    el.style.removeProperty('--wc-optics'); delete el.dataset.wcOptical;
    prune();
  }
  function update(el) {
    const state=mounted.get(el);
    if(!state) return;
    if(reduce.matches || !CSS.supports('backdrop-filter','url(#wc-test)') || !el.offsetWidth) {
      release(el,state); return;
    }
    let w=el.offsetWidth,h=el.offsetHeight;
    const style=getComputedStyle(el);
    let radii=['TopLeft','TopRight','BottomRight','BottomLeft'].map(corner=>parseFloat(style['border'+corner+'Radius'])||0);
    if(el.matches('.wc-segmented')) { w=(w-6)/el.querySelectorAll(':scope > button').length; h-=6; radii.fill(h/2); }
    if(el.matches('.wc-switch')) { w=h=18; radii.fill(9); }
    if(!(w>0 && h>0)) return;
    w=Math.ceil(w/2)*2; h=Math.ceil(h/2)*2;
    radii=radii.map(radius=>Math.min(Math.round(radius),w/2,h/2));
    const preset=el.dataset.wcGlass;
    if(!Object.hasOwn(presets,preset)) { release(el,state); return; }
    const key=[w,h,...radii,preset].join('/');
    if(state.entry?.key===key) return;
    release(el,state);
    let entry=cache.get(key);
    if(!entry) {
      entry={key,id:'wc-optic-'+(++serial),refs:0,node:null};
      cache.set(key,entry);
      entry.ready=build(entry,w,h,radii,preset);
      building.add(entry.ready);
      entry.ready.then(()=>building.delete(entry.ready),()=>{building.delete(entry.ready); cache.delete(key);});
    } else { cache.delete(key); cache.set(key,entry); }
    state.entry=entry; entry.refs++;
    entry.ready.then(()=>{
      if(state.entry===entry) {
        el.style.setProperty('--wc-optics','url("#'+entry.id+'")');
        el.dataset.wcOptical='ready';
      }
      prune();
    },()=>{if(state.entry===entry) release(el,state);});
  }
  function enqueue(el) {
    dirty.add(el);
    if(!frame) frame=requestAnimationFrame(()=>{
      frame=0;
      const batch=[...dirty]; dirty.clear(); batch.forEach(update);
    });
  }
  const resize=new ResizeObserver(entries=>entries.forEach(e=>enqueue(e.target)));
  function track(el) {
    if(el.closest('.wc-loupe-viewport')) return;
    if(mounted.has(el)) { enqueue(el); return; }
    if(!el.dataset.wcGlass) el.dataset.wcGlass=Object.entries(defaults).find(([s])=>el.matches(s))[1];
    mounted.set(el,{entry:null}); resize.observe(el); enqueue(el);
  }
  function visit(root,fn) {
    if(root.nodeType!==1) return;
    if(root.matches(selector)) fn(root);
    root.querySelectorAll(selector).forEach(fn);
  }
  function untrack(el) {
    if(el.isConnected || !mounted.has(el)) return;
    release(el,mounted.get(el)); resize.unobserve(el); mounted.delete(el); dirty.delete(el);
  }
  const observer=new MutationObserver(records=>{
    for(const rec of records) {
      if(library.contains(rec.target)) continue;
      if(rec.type==='attributes') {enqueue(rec.target); continue;}
      rec.removedNodes.forEach(n=>visit(n,untrack)); rec.addedNodes.forEach(n=>visit(n,track));
    }
  });
  visit(document.body,track);
  observer.observe(document.body,{childList:true,subtree:true,attributes:true,attributeFilter:['data-wc-glass']});
  reduce.addEventListener('change',()=>mounted.forEach((_,el)=>enqueue(el)));

  const reflective='.wc-card,.wc-btn,.wc-topbar,.wc-composer,[data-wc-specimen],.msg-bubble,.composer-card,.photo-card,.reading-card,.diary-card,.persona-card,.timeline-item,.composer-toolbar button,.msg-source';
  let lit=[],pointer=null,lightFrame=0;
  function relight() {
    lightFrame=0;
    const next=[];
    if(pointer && document.documentElement.dataset.motion!=="reduced" && !motion.matches && !reduce.matches) {
      let node=document.elementFromPoint(pointer.x,pointer.y)?.closest(reflective);
      while(node) {
        const rect=node.getBoundingClientRect();
        node.style.setProperty('--wc-light-x',(pointer.x-rect.left)+'px');
        node.style.setProperty('--wc-light-y',(pointer.y-rect.top)+'px');
        node.style.setProperty('--wc-glint','.32'); next.push(node);
        node=node.parentElement?.closest(reflective);
      }
    }
    lit.filter(n=>!next.includes(n)).forEach(n=>n.style.removeProperty('--wc-glint'));
    lit=next;
  }
  function light(event) {
    pointer=event && event.pointerType!=='touch'?{x:event.clientX,y:event.clientY}:null;
    if(!lightFrame) lightFrame=requestAnimationFrame(relight);
  }
  document.addEventListener('pointermove',light,{passive:true});
  document.documentElement.addEventListener('pointerleave',()=>light(null));
  // Consumers can await decoded maps and two compositor frames before capture.
  async function ready() {
    const tick=()=>new Promise(resolve=>requestAnimationFrame(resolve));
    do {await tick(); await Promise.all([...building]); await tick();} while(frame || building.size);
  }
  window.WhaleOptics={ready};
})();
