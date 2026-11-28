/* One photographic frame source, two compositions. Mask coordinates are in
   the original, uncropped photograph (origin at its top left). */
(() => {
  'use strict';
  const scenes={
    day:{file:'coast-day',title:'晴海礁湾',x:.52,focus:[.46,.43,.90],
      water:[[.52,.51],[.67,.48],[1,.48],[1,1],[.72,1],[.68,.94],[.58,.94],[.55,1],[.35,1],[.36,.84],[.39,.79],[.36,.70],[.40,.65],[.48,.62]],
      fog:[[.50,.48],[.68,.452],[.95,.455],[.95,.48],[.69,.49],[.52,.50]]},
    night:{file:'coast-night',title:'星潮灯塔',x:.62,focus:[.64,.535,.73],
      water:[[0,.529],[.49,.537],[.71,.545],[.79,.582],[.94,.615],[1,.63],[1,.705],[.89,.76],[.80,.80],[.67,.82],[.53,.845],[.38,.903],[.22,.935],[.06,.975],[0,.96]],
      fog:[[.04,.495],[.18,.49],[.21,.496],[.19,.513],[.03,.51]]},
    dawn:{file:'mountain-dawn',title:'晨雾雪岭',x:.55,focus:[.50,.68,.97],water:[],
      fog:[[.04,.81],[.17,.80],[.32,.813],[.52,.8],[.69,.79],[.87,.762],[.89,.78],[.69,.832],[.48,.855],[.29,.86],[.12,.845],[.04,.84]]},
    dusk:{file:'coast-dusk',title:'暮色蓝调',x:.50,focus:[.56,.527,.93],
      water:[[0,.543],[.49,.54],[.68,.55],[.77,.568],[.77,.598],[.96,.635],[1,.645],[1,.78],[.75,.768],[.62,.80],[.60,.843],[.39,.84],[.29,.85],[.23,.81],[.17,.776],[.12,.76],[0,.70]],
      fog:[[.04,.495],[.19,.48],[.23,.49],[.22,.509],[.05,.515]]}
  };
  function canvas(w,h){const c=document.createElement('canvas'); c.width=w;c.height=h;return c;}
  function maskFor(points,w,h,color) {
    const c=canvas(w,h),ctx=c.getContext('2d');
    if(points.length){
      ctx.filter='blur(2px)';ctx.fillStyle=color;ctx.beginPath();
      points.forEach(([x,y],i)=>i?ctx.lineTo(x*w,y*h):ctx.moveTo(x*w,y*h));
      ctx.closePath();ctx.fill();
    }
    return c;
  }
  const vertex=`#version 300 es
  out vec2 uv;
  void main(){vec2 p=vec2(float((gl_VertexID<<1)&2),float(gl_VertexID&2));
    uv=vec2(p.x,1.-p.y);gl_Position=vec4(p*2.-1.,0,1);}
  `;
  const fragment=`#version 300 es
  precision highp float;
  uniform sampler2D photo,regions;
  uniform vec2 pixel;
  uniform float t,night;
  in vec2 uv; out vec4 outColor;
  float noise(vec2 p){
    vec2 i=floor(p),f=fract(p);f=f*f*(3.-2.*f);
    vec4 h=fract(sin(vec4(0.,37.,19.,56.)+dot(i,vec2(37,19)))*4375.53);
    return mix(mix(h.x,h.y,f.x),mix(h.z,h.w,f.x),f.y);
  }
  void main(){
    vec2 m=texture(regions,uv).rg;
    float z=smoothstep(.47,1.,uv.y);
    float a=uv.y*145./(.34+z)+uv.x*18.;
    float b=uv.y*221./(.52+z)-uv.x*31.;
    vec2 wave=vec2(sin(a+t*1.23)+.42*sin(b-t*.77),.46*cos(b+t*.81));
    vec2 d=wave*(.60+1.55*z)*pixel*m.r;
    vec3 c=texture(photo,uv+d).rgb;
    float crest=sin(a+t*1.23)*cos(b-t*.77);
    c+=vec3(.010,.014,.017)*crest*m.r*(.25+z);
    if(m.g>.001){
      vec2 p=uv*vec2(18.,47.);p.x-=t*.065;
      float mist=.54*noise(p)+.30*noise(p*2.1)+.16*noise(p*4.3);
      c+=vec3(.046,.049,.053)*(mist-.46)*m.g;
    }
    if(night>.5){
      float lamp=exp(-dot((uv-vec2(.641,.488))*vec2(180.,170.),(uv-vec2(.641,.488))*vec2(180.,170.)));
      float gold=smoothstep(.025,.18,c.r-c.b)*m.r;
      c+=vec3(.075,.048,.016)*(lamp+.43*gold)*sin(t*.89);
      float l=dot(c,vec3(.2126,.7152,.0722));
      float local=dot(texture(photo,uv+pixel*2.).rgb,vec3(.2126,.7152,.0722));
      float star=smoothstep(.035,.18,l-local)*(1.-smoothstep(.1,.31,uv.y));
      c+=.036*star*sin(t*.72+uv.x*53.);
    }
    outColor=vec4(c,1.);
  }`;
  function gpu(c) {
    const gl=c.getContext('webgl2',{alpha:false,antialias:false,depth:false,stencil:false});
    if(!gl)return null;
    function compile(type,source){
      const s=gl.createShader(type);gl.shaderSource(s,source);gl.compileShader(s);
      if(!gl.getShaderParameter(s,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(s));return s;
    }
    const p=gl.createProgram();
    for(const [type,source] of [[gl.VERTEX_SHADER,vertex],[gl.FRAGMENT_SHADER,fragment]]){
      const s=compile(type,source);gl.attachShader(p,s);gl.deleteShader(s);
    }
    gl.linkProgram(p);if(!gl.getProgramParameter(p,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(p));
    gl.useProgram(p);
    const uniform=n=>gl.getUniformLocation(p,n),time=uniform('t');
    const textures=['photo','regions'].map((name,i)=>{
      const tex=gl.createTexture();gl.activeTexture(gl.TEXTURE0+i);gl.bindTexture(gl.TEXTURE_2D,tex);
      for(const a of [gl.TEXTURE_MIN_FILTER,gl.TEXTURE_MAG_FILTER])gl.texParameteri(gl.TEXTURE_2D,a,gl.LINEAR);
      for(const a of [gl.TEXTURE_WRAP_S,gl.TEXTURE_WRAP_T])gl.texParameteri(gl.TEXTURE_2D,a,gl.CLAMP_TO_EDGE);
      gl.uniform1i(uniform(name),i);return tex;
    });
    return {kind:'webgl2',load(img,spec){
      const w=img.naturalWidth,h=img.naturalHeight;
      const mask=canvas(w,h),ctx=mask.getContext('2d');ctx.fillRect(0,0,w,h);ctx.globalCompositeOperation='lighter';
      ctx.drawImage(maskFor(spec.water,w,h,'red'),0,0);ctx.drawImage(maskFor(spec.fog,w,h,'lime'),0,0);
      [img,mask].forEach((v,i)=>{gl.activeTexture(gl.TEXTURE0+i);gl.bindTexture(gl.TEXTURE_2D,textures[i]);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,v);});
      c.width=w;c.height=h;gl.viewport(0,0,w,h);gl.uniform2f(uniform('pixel'),1/w,1/h);
      gl.uniform1f(uniform('night'),+(spec===scenes.night));
    },draw(t){gl.uniform1f(time,t);gl.drawArrays(gl.TRIANGLES,0,3);}};
  }
  function cpu(c) {
    const ctx=c.getContext('2d',{alpha:false});let img,water,layer,brush,hasWater,base;
    return {kind:'canvas2d',load(photo,spec){
      img=photo;c.width=Math.min(960,img.naturalWidth);c.height=Math.round(c.width*img.naturalHeight/img.naturalWidth);
      base=canvas(c.width,c.height);base.getContext('2d').drawImage(img,0,0,c.width,c.height);
      hasWater=!!spec.water.length;water=maskFor(spec.water,c.width,c.height,'white');layer=canvas(c.width,c.height);brush=layer.getContext('2d');
    },draw(t){
      const w=c.width,h=c.height;ctx.drawImage(base,0,0);
      if(!hasWater)return;
      brush.clearRect(0,0,w,h);
      for(let y=Math.floor(.46*h);y<h;y+=4){
        const dy=Math.min(4,h-y),dx=1.65*Math.sin(y*.15+t);
        brush.drawImage(img,0,y/h*img.naturalHeight,img.naturalWidth,dy/h*img.naturalHeight,dx,y,w,dy);
      }
      brush.globalCompositeOperation='destination-in';brush.drawImage(water,0,0);brush.globalCompositeOperation='source-over';ctx.drawImage(layer,0,0);
    }};
  }

  window.WhalePhotoCore={scenes,gpu,cpu};
  if(!document.querySelector('#specimenCoast'))return;
  const wall=document.querySelector('#shellScene'),bench=document.querySelector('#specimenCoast'),brush=bench.getContext('2d');
  let surface=canvas(1,1);wall.append(surface);
  let renderer;
  function switchToCanvas(){
    const next=canvas(1,1);surface.replaceWith(next);surface=next;renderer=cpu(next);
  }
  try{renderer=gpu(surface);}catch{}
  if(!renderer)switchToCanvas();
  const still=matchMedia('(prefers-reduced-motion:reduce)');
  const imported=new Map(), photos=new Map();
  let poster=null,heldTime=null;
  let phase='day',revision=0,video=null,task=Promise.resolve(),spec=scenes.day,photoReady=false;
  let raf=0,last=-Infinity,clock=0,previous=0,benchVisible=true,videoFrame=0;
  const status=document.querySelector('#wallpaperStatus');
  const restoreButton=document.querySelector("#restoreWallpaper");
  const active=()=>!document.hidden && !still.matches;
  function frameBench(source){
    if(!benchVisible || !source)return;
    const w=bench.clientWidth,h=bench.clientHeight;if(!w||!h)return;
    const density=Math.min(devicePixelRatio,1.5);
    if(bench.width!==Math.round(w*density)||bench.height!==Math.round(h*density)){bench.width=Math.round(w*density);bench.height=Math.round(h*density);}
    const sw=source.videoWidth||source.naturalWidth||source.width,sh=source.videoHeight||source.naturalHeight||source.height;
    if(!sw||!sh)return;
    const [fx,fy,fraction]=spec.focus;
    const cw=Math.min(sw*fraction,sh*w/h),ch=cw*h/w;
    const cx=Math.max(0,Math.min(sw-cw,sw*fx-cw*(phase==='night'?.85:.56)));
    const cy=Math.max(0,Math.min(sh-ch,sh*fy-ch*.54));
    brush.drawImage(source,cx,cy,cw,ch,0,0,bench.width,bench.height);
  }
  function paint(t){
    if(video){if(video.readyState>=2)frameBench(video);return;}
    if(!photoReady)return;
    renderer.draw(t);frameBench(surface);
    // One rigid photographic breathing transform. The shader never displaces
    // rock or mountain pixels; camera motion is separate and can be frozen.
    surface.style.transform='scale('+(1.025-.01*Math.cos(t*Math.PI/16))+')';
  }
  function tick(now){
    raf=0;if(!active() || video || !photoReady)return;
    if(now-last>=1000/(renderer.kind==='webgl2'?24:10)-1){
      clock+=previous?Math.min(.25,(now-previous)/1000):0;last=previous=now;paint(clock);
    }
    raf=requestAnimationFrame(tick);
  }
  function watchVideo(){
    if(videoFrame||!video||!benchVisible||!active())return;
    videoFrame=video.requestVideoFrameCallback(()=>{videoFrame=0;if(video){frameBench(video);watchVideo();}});
  }
  function sync(){
    cancelAnimationFrame(raf);raf=0;last=-Infinity;previous=0;
    if(video){
      if(videoFrame)video.cancelVideoFrameCallback(videoFrame);videoFrame=0;
      if(active())video.play().then(watchVideo).catch(()=>{});else video.pause();
      frameBench(video);
    }else if(photoReady){
      const showPoster=still.matches && heldTime===null;
      surface.hidden=showPoster;poster.hidden=!showPoster;
      if(showPoster)frameBench(poster);
      else if(heldTime!==null)paint(heldTime);
      else if(active()){paint(clock);raf=requestAnimationFrame(tick);}
    }
  }
  function discard(el){
    if(!el)return;el.pause();el.removeAttribute('src');el.load();el.remove();
  }
  function dropActive(){
    if(video && videoFrame)video.cancelVideoFrameCallback(videoFrame);
    videoFrame=0;discard(video);video=null;surface.hidden=false;if(poster)poster.hidden=true;
  }
  function install(el){
    dropActive();video=el;el.autoplay=active();el.className='native-wallpaper';wall.append(el);
    surface.hidden=true;wall.dataset.mode='video';sync();
  }
  async function loadMovie(url){
    const el=document.createElement('video');el.muted=true;el.defaultMuted=true;el.loop=true;el.playsInline=true;el.preload='auto';
    try{
      await new Promise((resolve,reject)=>{
        const finish=err=>{clearTimeout(timer);el.onloadeddata=el.onerror=null;err?reject(err):resolve();};
        const timer=setTimeout(()=>finish(Error('视频读取超时')),15000);
        el.onloadeddata=()=>finish();el.onerror=()=>finish(Error('此视频无法解码'));el.src=url;el.load();
      });
      return el;
    }catch(e){discard(el);throw e;}
  }
  function getPhoto(s){
    if(!photos.has(s.file)){
      const img=new Image();img.src='wallpapers/'+s.file+'.jpg';
      photos.set(s.file,img.decode().then(()=>img).catch(e=>{photos.delete(s.file);throw e;}));
    }
    return photos.get(s.file);
  }
  async function choose(name){
    restoreButton.hidden=!imported.has(name);
    const token=++revision;phase=name;spec=scenes[name];const s=spec;
    dropActive();photoReady=false;wall.dataset.mode='loading';
    document.documentElement.dataset.sceneTone=name;wall.style.setProperty('--scene-x',(s.x*100)+'%');
    clock=0;sync();
    const urls=[imported.get(name),...(window.whaleWallpaperVideos||[]).filter(f=>[s.file+'.mp4',s.file+'.webm'].includes(f)).sort().map(f=>'wallpapers/'+f)].filter(Boolean);
    for(const url of urls){
      if(token!==revision)return;
      try{const el=await loadMovie(url);if(token!==revision){discard(el);return;}install(el);status.textContent=s.title+' · 视频';return;}catch{}
    }
    const img=await getPhoto(s);if(token!==revision)return;
    try{renderer.load(img,s);}catch{switchToCanvas();renderer.load(img,s);}
    if(poster!==img){poster?.remove();poster=img;poster.alt='';wall.prepend(poster);}
    photoReady=true;wall.dataset.mode=renderer.kind;status.textContent=s.title+' · 实景微动';sync();
  }
  function select(name){
    if(!scenes[name])return task;
    task=choose(name).catch(()=>{status.textContent='底片加载失败，请重新选择场景';});return task;
  }
  async function importFile(file){
    if(!file || !/\.(mp4|webm)$/i.test(file.name)){status.textContent='请选择 MP4 或 WebM 视频';return false;}
    const token=++revision,name=phase,url=URL.createObjectURL(file);
    try{
      const el=await loadMovie(url);
      if(token!==revision){discard(el);URL.revokeObjectURL(url);return false;}
      const old=imported.get(name);imported.set(name,url);install(el);if(old)URL.revokeObjectURL(old);
      restoreButton.hidden=false;status.textContent=scenes[name].title+' · 已导入视频';return true;
    }catch{URL.revokeObjectURL(url);if(token===revision){await select(name);status.textContent='视频未能解码，已恢复当前背景';}return false;}
  }
  async function restore(){
    const old=imported.get(phase);imported.delete(phase);await select(phase);if(old)URL.revokeObjectURL(old);
  }
  restoreButton.onclick=restore;
  const chooser=document.querySelector('#wallpaperFile');
  chooser.onchange=()=>{if(chooser.files[0])importFile(chooser.files[0]);chooser.value='';};
  document.querySelector('#importWallpaper').onclick=()=>chooser.click();
  document.addEventListener('dragover',e=>{if(e.dataTransfer.types.includes('Files'))e.preventDefault();});
  document.addEventListener('drop',e=>{if(e.dataTransfer.files.length){e.preventDefault();importFile(e.dataTransfer.files[0]);}});
  still.addEventListener('change',sync);document.addEventListener('visibilitychange',sync);
  new ResizeObserver(()=>{if(photoReady&&still.matches&&heldTime===null&&!video)frameBench(poster);else if(video || photoReady) paint(heldTime??clock);}).observe(bench);
  new IntersectionObserver(([entry])=>{benchVisible=entry.isIntersecting;sync();}).observe(bench);
  surface.addEventListener('webglcontextlost',e=>{e.preventDefault();switchToCanvas();select(phase);});
  window.WhaleLiving={select,restore,importFile,ready:()=>task,get phase(){return phase;},
    // Render a deterministic photographic instant for optical calibration.
    hold(t){heldTime=Number.isFinite(t)?t:null;sync();},
    frame(t){if(!video && photoReady){paint(t);return surface;}return video;}};
})();
