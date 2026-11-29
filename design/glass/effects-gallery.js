/* One SDF supplies the silhouette, normals and rim. No separate interior line.
   Polynomial smooth union: https://iquilezles.org/articles/smin/ */
(() => {
 'use strict';
 const $=id=>document.getElementById(id),W=720,H=330,BORDER=224;
 const clamp=(x,a=0,b=1)=>Math.max(a,Math.min(b,x));
 const smooth=(a,b,x)=>{const t=clamp((x-a)/(b-a));return t*t*(3-2*t);};
 const params=()=>Object.fromEntries(['pull','viscosity','speed','amplitude'].map(k=>[k,+$(k).value]));
 const labels=['靠近前 · 微微拉扯','细腰水桥 · 边界打开','拱形半融 · 连成一体','平复融入 · 同一水面'];
 const snapshot=(step,mode='A')=>({x:360,y:[170,180,220,272][step-1],mode,...params(),wave:0,time:0,cross:0,step});
 const vertex=`#version 300 es
 void main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.-1.,0.,1.);}`;
 const fragment=`#version 300 es
 precision highp float;
 uniform sampler2D u_bg;
 uniform vec2 u_res,u_center,u_image;
 uniform float u_pull,u_viscosity,u_wave,u_time,u_mode,u_debug,u_cross;
 out vec4 color;
 float rounded(vec2 p,vec2 b,float r){vec2 q=abs(p)-b+r;return length(max(q,0.))+min(max(q.x,q.y),0.)-r;}
 float smin(float a,float b,float k){float h=clamp(.5+.5*(b-a)/k,0.,1.);return mix(b,a,h)-k*h*(1.-h);}
 float field(vec2 p){
   vec2 c=u_center,p1=p,p2=p;float gap=224.-(c.y+26.);
   vec2 c2=vec2(360.,344.),b2=vec2(331.2,120.);float r2=24.;
   if(u_mode>.5){c=vec2(mix(192.,450.,clamp((u_center.y-154.)/118.,0.,1.)),165.+u_cross);c2=vec2(466.,165.);b2=vec2(86.,40.);r2=40.;gap=c2.x-86.-(c.x+108.);}
   float strength=u_pull*9.5*(1.-smoothstep(3.,38.,gap))*smoothstep(-14.,2.,gap);
   if(u_mode<.5){float g=exp(-pow((p.x-c.x)/46.,2.));p1.y-=strength*g*smoothstep(-10.,12.,p.y-c.y);p2.y+=strength*g;
     float xRel=p.x-c.x,rx=sqrt(xRel*xRel+52.*52.)-52.;p2.y-=sin(rx*.042-u_time*4.6)*exp(-rx*.0052)*u_wave;
   }else{float g=exp(-pow((p.y-c.y)/28.,2.));p1.x-=strength*g*smoothstep(-14.,20.,p.x-c.x);p2.x+=strength*g;}
   return smin(rounded(p1-c,vec2(108.,26.),26.),rounded(p2-c2,b2,r2),22.*u_viscosity);
 }
 float dome(float d){float b=clamp(-d/22.,0.,1.);return sqrt(max(0.,1.-(1.-b)*(1.-b)));}
 vec3 background(vec2 uv,float footprint){vec2 f=vec2(1.);float a=720./330.,b=u_image.x/u_image.y;if(b>a)f.x=a/b;else f.y=b/a;return texture(u_bg,clamp((uv-.5)*f+.5,0.,1.),footprint).rgb;}
 vec3 background(vec2 uv){return background(uv,0.);}
 void main(){
   vec2 uv=vec2(gl_FragCoord.x/u_res.x,1.-gl_FragCoord.y/u_res.y),p=uv*vec2(720.,330.);
   float d=field(p);if(u_debug>1.5){color=vec4(background(uv),1.);return;}if(u_debug>.5){color=vec4(d<0.?1.:0.,clamp(.5+d/128.,0.,1.),0.,1.);return;}
   vec3 base=background(uv);float cover=1.-smoothstep(-.75,.75,d);
   if(d>2.){color=vec4(base*(1.-.06*exp(-d/5.)),1.);return;}
   float z=dome(d),eps=1.;
   float nx=-(dome(field(p+vec2(eps,0.)))-dome(field(p-vec2(eps,0.))))*9./eps;
   float ny=-(dome(field(p+vec2(0.,eps)))-dome(field(p-vec2(0.,eps))))*9./eps;
   vec3 n=normalize(vec3(nx,ny,1.));
   // Integrate a two-pixel optical footprint instead of amplifying fine photographic noise at the bevel.
   vec2 bend=n.xy*.048;vec3 refracted=vec3(background(uv+bend+n.xy*.0025,1.).r,background(uv+bend,1.).g,background(uv+bend-n.xy*.0025,1.).b);
   float fresnel=smoothstep(-2.4,-.4,d),light=pow(max(dot(n,normalize(vec3(-.45,-.65,.6))),0.),22.);
   float contact=max(n.y,0.)*(1.-z)*.15;
   vec3 water=refracted*(.98-contact)+vec3(.014,.024,.03)+fresnel*(.13+.25*max(-n.y,0.))+light*.65;
   color=vec4(mix(base,clamp(water,0.,1.),cover),1.);
 }`;
 const image=new Image();let imageReady=false,main,frame=0,last=0,elapsed=0,playing=false,drag=null,serial=0;
 let state=snapshot(1),history=[],completed=[],renderers=[],frameTimes=[];
 function rounded(x,y,bx,by,r){const qx=Math.abs(x)-bx+r,qy=Math.abs(y)-by+r;return Math.hypot(Math.max(qx,0),Math.max(qy,0))+Math.min(Math.max(qx,qy),0)-r;}
 function field(x,y,s){
   let cx=s.x,cy=s.y,x1=x,y1=y,x2=x,y2=y,c2x=360,c2y=344,bx=331.2,by=120,r=24,gap=BORDER-(cy+26);
   if(s.mode==='B'){cx=192+258*clamp((cy-154)/118);cy=165+(s.cross||0);c2x=466;c2y=165;bx=86;by=40;r=40;gap=c2x-bx-(cx+108);}
   const strength=s.pull*9.5*(1-smooth(3,38,gap))*smooth(-14,2,gap);
   if(s.mode==='A'){const g=Math.exp(-(((x-cx)/46)**2));y1-=strength*g*smooth(-10,12,y-cy);y2+=strength*g;const xRel=x-cx,rx=Math.hypot(xRel,52)-52;y2-=Math.sin(rx*.042-s.time*4.6)*Math.exp(-rx*.0052)*s.wave;}
   else {const g=Math.exp(-(((y-cy)/28)**2));x1-=strength*g*smooth(-14,20,x-cx);x2+=strength*g;}
   const a=rounded(x1-cx,y1-cy,108,26,26),b=rounded(x2-c2x,y2-c2y,bx,by,r),k=22*s.viscosity,h=clamp(.5+.5*(b-a)/k);
   return b+(a-b)*h-k*h*(1-h);
 }
 const dome=d=>{const b=clamp(-d/22);return Math.sqrt(Math.max(0,1-(1-b)**2));};
 function renderer(canvas,forceCPU=false){
   const gl=!forceCPU&&canvas.getContext('webgl2',{alpha:false,antialias:false,preserveDrawingBuffer:true});let program,texture,uniforms={},ctx,source,pixels;
   const status={backend:gl?'WebGL2':'Canvas2D',draws:0};
   if(gl){
     const shader=(type,src)=>{const sh=gl.createShader(type);gl.shaderSource(sh,src);gl.compileShader(sh);if(!gl.getShaderParameter(sh,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(sh));return sh;};
     const vs=shader(gl.VERTEX_SHADER,vertex),fs=shader(gl.FRAGMENT_SHADER,fragment);program=gl.createProgram();gl.attachShader(program,vs);gl.attachShader(program,fs);gl.linkProgram(program);gl.deleteShader(vs);gl.deleteShader(fs);if(!gl.getProgramParameter(program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(program));
     gl.useProgram(program);for(const name of ['bg','res','center','image','pull','viscosity','wave','time','mode','debug','cross'])uniforms[name]=gl.getUniformLocation(program,'u_'+name);
     // Refraction locally minifies the coastal photo; mipmaps avoid high-frequency texture aliasing.
     texture=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,texture);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR_MIPMAP_LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MAG_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGB,gl.RGB,gl.UNSIGNED_BYTE,image);gl.generateMipmap(gl.TEXTURE_2D);gl.uniform1i(uniforms.bg,0);gl.uniform2f(uniforms.image,image.width,image.height);
   }else ctx=canvas.getContext('2d',{alpha:false});
   // Keep moving water at one sample per CSS pixel; typography stays native DOM.
   // Frozen views and CPU fallback retain full high-DPI detail (up to 2x).
   function resize(){const moving=gl&&canvas.id==='waterCanvas'&&(playing||drag),dpr=Math.min(devicePixelRatio||1,moving?1:2),r=canvas.getBoundingClientRect(),w=Math.max(1,Math.round((r.width||720)*dpr)),h=Math.max(1,Math.round((r.height||330)*dpr));if(canvas.width===w&&canvas.height===h)return;canvas.width=w;canvas.height=h;source=null;pixels=null;}
   function draw(s,debug=false){resize();status.draws++;
     if(gl){gl.viewport(0,0,canvas.width,canvas.height);gl.useProgram(program);gl.uniform2f(uniforms.res,canvas.width,canvas.height);gl.uniform2f(uniforms.center,s.x,s.y);for(const key of ['pull','viscosity','wave','time'])gl.uniform1f(uniforms[key],s[key]);gl.uniform1f(uniforms.mode,s.mode==='B'?1:0);gl.uniform1f(uniforms.cross,s.cross||0);gl.uniform1f(uniforms.debug,Number(debug));gl.drawArrays(gl.TRIANGLES,0,3);return;}
     const w=canvas.width,h=canvas.height;
     if(!source){const buffer=document.createElement('canvas');buffer.width=w;buffer.height=h;const c=buffer.getContext('2d');const scale=Math.max(w/image.width,h/image.height),sw=w/scale,sh=h/scale;c.drawImage(image,(image.width-sw)/2,(image.height-sh)/2,sw,sh,0,0,w,h);source=c.getImageData(0,0,w,h).data;pixels=ctx.createImageData(w,h);}
     const sample=(x,y,c)=>source[(Math.round(clamp(y,0,h-1))*w+Math.round(clamp(x,0,w-1)))*4+c];
     for(let py=0;py<h;py++)for(let px=0;px<w;px++){
       const x=(px+.5)/w*W,y=(py+.5)/h*H,d=field(x,y,s),i=(py*w+px)*4,out=pixels.data;
       if(debug){out[i]=d<0?255:0;out[i+1]=clamp(.5+d/128)*255;out[i+2]=0;out[i+3]=255;continue;}
       if(d>2||d<-24){for(let c=0;c<3;c++)out[i+c]=source[i+c]*(d>2?1-.06*Math.exp(-d/5):.98)+(d<-24?[.014,.024,.03][c]*255:0);out[i+3]=255;continue;}
       const z=dome(d),eps=1,dx=-(dome(field(x+eps,y,s))-dome(field(x-eps,y,s)))*9/eps,dy=-(dome(field(x,y+eps,s))-dome(field(x,y-eps,s)))*9/eps,norm=Math.hypot(dx,dy,1);
       const nx=dx/norm,ny=dy/norm,nz=1/norm;
       const cover=1-smooth(-.75,.75,d),rim=smooth(-2.4,-.4,d),glint=Math.max(0,(-.45*nx-.65*ny+.6*nz)/Math.hypot(.45,.65,.6))**22,shadow=Math.max(ny,0)*(1-z)*.15;
       for(let c=0;c<3;c++){const bend=.048+[.0025,0,-.0025][c],refract=sample(px+nx*bend*w,py+ny*bend*h,c)/255,water=clamp(refract*(.98-shadow)+[.014,.024,.03][c]+rim*(.13+.25*Math.max(-ny,0))+glint*.65);out[i+c]=source[i+c]*(1-cover)+water*255*cover;}out[i+3]=255;
     }ctx.putImageData(pixels,0,0);
   }
   function probe(s){draw(s,true);const w=canvas.width,h=canvas.height,data=new Uint8Array(w*h*4);if(gl)gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,data);else data.set(ctx.getImageData(0,0,w,h).data);
     const inside=(x,y)=>{const px=Math.min(w-1,Math.floor(x/W*w)),py=Math.min(h-1,Math.floor(y/H*h));return data[((gl?h-1-py:py)*w+px)*4]>127;};
     const tips=[];for(const x of [210,300,360,420,510]){let top=H;for(let y=20;y<H;y+=.5)if(inside(x,y)){top=y;break;}tips.push(top);}
     const middle=(s.y+26+BORDER)/2;let neck=0;for(let x=240;x<=480;x++)if(inside(x,middle))neck++;
     const centerTops=[348,354,360,366,372].map(x=>{let lo=200,hi=245;for(let i=0;i<32;i++){const y=(lo+hi)/2;if(field(x,y,s)<0)hi=y;else lo=y;}return (lo+hi)/2;});
     const proof={backend:status.backend,centerGapInside:inside(360,middle),neckWidth:neck,tops:tips,centerTops,internalSeam:!inside(360,224),size:[w,h],glError:gl?gl.getError():0};draw(s);return proof;
   }
   function opticsProbe(s){if(!gl)return null;draw(s);const w=canvas.width,h=canvas.height,a=new Uint8Array(w*h*4),b=new Uint8Array(a.length),calm=new Uint8Array(a.length);gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,a);draw(s,2);gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,b);let changed=0;for(let i=0;i<a.length;i+=4)if(Math.abs(a[i]-b[i])+Math.abs(a[i+1]-b[i+1])+Math.abs(a[i+2]-b[i+2])>30)changed++;
     draw({...s,wave:0});gl.readPixels(0,0,w,h,gl.RGBA,gl.UNSIGNED_BYTE,calm);
     const pixel=(x,y)=>((h-1-Math.floor(y/H*h))*w+Math.floor(x/W*w))*4;
     let centerMaxDelta=0,interiorMaxDelta=0;const centerSamples=[];
     for(let y=226;y<=244;y++){const delta=[0,1,2].map(c=>Math.abs(a[pixel(359,y)+c]-a[pixel(361,y)+c]));centerSamples.push({y,delta,calmDelta:[0,1,2].map(c=>Math.abs(calm[pixel(359,y)+c]-calm[pixel(361,y)+c]))});centerMaxDelta=Math.max(centerMaxDelta,...delta);}
     for(let y=260;y<=305;y++)for(let x=250;x<=470;x++)for(let c=0;c<3;c++)interiorMaxDelta=Math.max(interiorMaxDelta,Math.abs(a[pixel(x,y)+c]-calm[pixel(x,y)+c]));
     draw(s);return {changedPixels:changed,totalPixels:a.length/4,centerMaxDelta,interiorMaxDelta,centerSamples,size:[w,h]};}
   return {canvas,status,draw,probe,opticsProbe,dispose(){if(gl){gl.deleteTexture(texture);gl.deleteProgram(program);gl.getExtension('WEBGL_lose_context')?.loseContext();}source=null;pixels=null;}};
 }
 function updateLabel(){const c=state.mode==='B'?{x:192+258*clamp((state.y-154)/118),y:165+(state.cross||0)}:{x:state.x,y:state.y};$('dropletLabel').style.left=(c.x/W*100)+'%';$('dropletLabel').style.top=(Math.min(279,c.y)/H*100)+'%';$('dropletLabel').textContent=state.text||$('bubbleWords').value;$('phaseLabel').textContent=state.previewWave&&state.wave>.02?'宽幅潮纹 · 慢放中':labels[state.step-1];$('physicsStage').dataset.phase=['approach','neck','arch','calm'][state.step-1];for(const b of document.querySelectorAll('[data-freeze]'))b.setAttribute('aria-pressed',String(+b.dataset.freeze===state.step));}
 function paint(){if(!main)return;main.draw(state);updateLabel();}
 function freeze(step){playing=false;cancelAnimationFrame(frame);frame=0;state={...snapshot(step,$('physicsMode').value),text:$('bubbleWords').value};paint();return state;}
 function slowWave(){if(!$('fourStages').hidden)fourStages();$('physicsMode').value='A';freeze(4);if(WhaleEffects.disabled())return;state.previewWave=true;state.speed=.65;elapsed=1.75;history=['calm'];playing=true;last=performance.now();frame=requestAnimationFrame(tick);}
 function stepOf(y){return y<177?1:y<210?2:y<255?3:4;}
 function launch(stage,options={}){if(stage!==$('physicsStage'))throw Error('Pass the physics stage');serial++;elapsed=0;history=['approach'];state={...snapshot(1,options.mode||$('physicsMode').value),...options,y:120,step:1,wave:0,time:0};$('physicsMode').value=state.mode;playing=true;
   if(WhaleEffects.disabled()){state.y=272;state.step=4;history.push('calm');finish();paint();return;}
   if(!frame){last=performance.now();frame=requestAnimationFrame(tick);}return serial;
 }
 function finish(){playing=false;completed.push({id:serial,mode:state.mode,states:history.slice()});if(completed.length>24)completed.shift();const row=document.createElement('span');row.className='settled-row';row.textContent=state.text||$('bubbleWords').value;$('settledMessages').replaceChildren(row);}
 function tick(now){frame=0;const raw=Math.max(0,now-last),dt=Math.min(.04,raw/1000);if(raw>0)frameTimes.push(raw);if(frameTimes.length>300)frameTimes.shift();last=now;
   if(playing){elapsed+=dt*state.speed;if(WhaleEffects.disabled())elapsed=4.8;const t=clamp(elapsed/3.2),ease=t*t*(3-2*t);state.y=state.previewWave?272:120+152*ease;state.step=stepOf(state.y);const name=['approach','neck','arch','calm'][state.step-1];if(history.at(-1)!==name)history.push(name);const wTime=Math.max(0,elapsed-1.75);state.time=wTime;state.wave=WhaleEffects.disabled()?0:(1-Math.exp(-wTime*5))*Math.exp(-wTime*.95)*state.amplitude*6.8;if(elapsed>=4.8){state.y=272;state.wave=0;finish();}}
   paint();if(playing)frame=requestAnimationFrame(tick);
 }
 function eventPoint(e){const r=$('waterCanvas').getBoundingClientRect();return {x:(e.clientX-r.x)/r.width*W,y:(e.clientY-r.y)/r.height*H};}
 function bindPointer(canvas){canvas.addEventListener('pointerdown',e=>{if(e.button!==0)return;const p=eventPoint(e),cx=state.mode==='B'?192+258*clamp((state.y-154)/118):state.x,cy=state.mode==='B'?165+(state.cross||0):state.y;if(Math.abs(p.x-cx)>120||Math.abs(p.y-cy)>40)return;playing=false;drag={id:e.pointerId,x:p.x,y:p.y,startX:state.x,startY:state.y,startCross:state.cross||0};canvas.setPointerCapture(e.pointerId);canvas.style.cursor='grabbing';});canvas.addEventListener('pointermove',e=>{if(!drag||drag.id!==e.pointerId)return;const p=eventPoint(e);if(state.mode==='A'){state.x=clamp(drag.startX+p.x-drag.x,140,580);state.y=clamp(drag.startY+p.y-drag.y,55,292);}else {state.y=clamp(drag.startY+(p.x-drag.x)*118/258,120,272);state.cross=clamp(drag.startCross+p.y-drag.y,-100,100);}state.step=stepOf(state.y);state.wave=0;paint();});const release=()=>{drag=null;canvas.style.cursor='grab';};canvas.addEventListener('pointerup',release);canvas.addEventListener('pointercancel',release);canvas.addEventListener('lostpointercapture',release);canvas.addEventListener('keydown',e=>{if(!['ArrowUp','ArrowDown','ArrowLeft','ArrowRight'].includes(e.key))return;e.preventDefault();playing=false;if(state.mode==='B'){state.y=clamp(state.y+(e.key==='ArrowRight'?1:e.key==='ArrowLeft'?-1:0)*118/258,120,272);state.cross=clamp((state.cross||0)+(e.key==='ArrowDown'?1:e.key==='ArrowUp'?-1:0),-100,100);}else{state.y=clamp(state.y+(e.key==='ArrowDown'?1:e.key==='ArrowUp'?-1:0),55,292);state.x=clamp(state.x+(e.key==='ArrowRight'?1:e.key==='ArrowLeft'?-1:0),140,580);}state.step=stepOf(state.y);paint();});}
 function fourStages(){const host=$('fourStages');host.hidden=!host.hidden;$('showFourStages').setAttribute('aria-pressed',String(!host.hidden));$('physicsStage').hidden=!host.hidden;
   if(host.hidden){renderers.forEach(r=>r.dispose());renderers=[];host.replaceChildren();paint();return;}
   playing=false;host.innerHTML=[1,2,3,4].map((n)=>`<figure><figcaption>${['① 间隙拉扯','② 细腰水桥','③ 拱形半融','④ 平复融入'][n-1]}</figcaption><canvas aria-label="${labels[n-1]}"></canvas><span>${n===4?'这一句话，已在水面之内。':'让这一句话，落进海里。'}</span></figure>`).join('');
   for(const [i,c] of [...host.querySelectorAll('canvas')].entries()){const r=renderer(c);renderers.push(r);r.draw(snapshot(i+1,'A'));host.children[i].querySelector('span').style.top=(28+[170,180,220,272][i]/H*c.clientHeight)+'px';}
 }
 const resize=new ResizeObserver(()=>{paint();renderers.forEach((r,i)=>r.draw(snapshot(i+1,'A')));});
 image.onload=()=>{try{main=renderer($('waterCanvas'));$('rendererLabel').textContent=main.status.backend+' · 拖拽 / 方向键微调';imageReady=true;bindPointer($('waterCanvas'));resize.observe($('physicsStage'));paint();}catch(e){WhaleEffects.errors.push(e.message);$('phaseLabel').textContent='水面初始化失败：'+e.message;}};
 image.onerror=()=>{$('phaseLabel').textContent='海岸图片未能载入';};
 // Standalone file origins are opaque: the embedded bytes are the same JPEG.
 image.src=location.protocol==='file:'?$('physicsStage').dataset.fileBg:'wallpapers/coast-day.jpg';
 const liveGravity=WhaleEffects.gravityBubble;
 Object.assign(WhaleEffects,{gravityBubble:(stage,options)=>stage===$('physicsStage')?launch(stage,options):liveGravity(stage,options),loupe:el=>WhaleLoupe.track(el),aurora:el=>el.classList.add('wc-aurora'),feather:el=>el.classList.add('feather-demo'),dewdrop:el=>el.dataset.wcGlass='bubble'});
 window.WhaleGallery={launch:options=>launch($('physicsStage'),options),freeze,fourStages,slowWave,get ready(){return imageReady;},get state(){return {...state,playing};},get backend(){return main?.status.backend;},get active(){return playing?[state]:[];},completed,probe:(step,overrides={})=>main.probe({...snapshot(step,'A'),...overrides}),opticsProbe:(step=2,overrides={})=>main.opticsProbe({...snapshot(step,'A'),...overrides}),fallbackProbe(step=2,overrides={}){const c=document.createElement('canvas');c.style.cssText='width:360px;height:165px;position:absolute;left:0;top:0;visibility:hidden';document.body.append(c);const r=renderer(c,true),proof=r.probe({...snapshot(step,'A'),...overrides});r.dispose();c.remove();return proof;},get timing(){return {frames:frameTimes.length,medianMs:frameTimes.length?[...frameTimes].sort((a,b)=>a-b)[Math.floor(frameTimes.length/2)]:0};}};
 $('launchBubble').onclick=()=>launch($('physicsStage'));$('bubbleWords').addEventListener('keydown',e=>{if(e.key==='Enter'){e.preventDefault();launch($('physicsStage'));}});
 document.querySelectorAll('[data-freeze]').forEach(b=>b.onclick=()=>{if(!$('fourStages').hidden)fourStages();freeze(+b.dataset.freeze);});$('showFourStages').onclick=fourStages;$('slowWaterWave').onclick=slowWave;$('physicsMode').onchange=()=>freeze(1);
 for(const key of ['pull','viscosity','speed','amplitude'])$(key).oninput=()=>{const value=+$(key).value;$(key+'Value').textContent=value.toFixed(1);state[key]=value;paint();renderers.forEach((r,i)=>r.draw(snapshot(i+1,'A')));};
 document.addEventListener('visibilitychange',()=>{if(document.hidden){cancelAnimationFrame(frame);frame=0;}else if(playing){last=performance.now();frame=requestAnimationFrame(tick);}});
 window.addEventListener('pagehide',()=>{cancelAnimationFrame(frame);resize.disconnect();main?.dispose();renderers.forEach(r=>r.dispose());});
 $('copyPhysics').onclick=async()=>{const value='WhaleEffects.gravityBubble(stage, '+JSON.stringify({...params(),mode:$('physicsMode').value})+')';try{await navigator.clipboard.writeText(value);$('copyPhysics').textContent='参数已复制';}catch{const input=document.createElement('textarea');input.value=value;document.body.append(input);input.select();const ok=document.execCommand('copy');input.remove();$('copyPhysics').textContent=ok?'参数已复制':'请选择下方参数复制';if(!ok)$('copyPhysics').nextElementSibling.textContent=value;}};
 // Button ripples are delegated globally, avoiding duplicate pointer and click waves.
 $('pageDemo').onclick=event=>WhaleEffects.pageWave(event.currentTarget,event.detail?event.clientX:undefined,event.detail?event.clientY:undefined);$('sendDemo').onclick=()=>WhaleEffects.bubbleSendRipple($('demoBubble'));
 const loupe=$('galleryLoupe');loupe.addEventListener('click',e=>{const b=e.target.closest('button');if(b?.parentElement!==loupe)return;for(const other of loupe.querySelectorAll(':scope>button')){other.classList.toggle('active',other===b);other.setAttribute('aria-pressed',String(other===b));}});WhaleEffects.loupe(loupe);
 WhaleEffects.aurora($('auroraDemo'));WhaleEffects.feather($('featherDemo'));WhaleEffects.dewdrop($('domeDemo'));$('domeDemo').onclick=()=>WhaleEffects.bubbleSendRipple($('domeDemo'));$('featherToggle').onclick=()=>$('featherDemo').classList.toggle('feather-off');

})();
