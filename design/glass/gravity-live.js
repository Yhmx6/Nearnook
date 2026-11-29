/* Live composer coalescence. Decorative only: never owns or delays a chat turn. */
(()=>{'use strict';
 const preset={pull:1,viscosity:.8,speed:2,amplitude:1.2,mode:'A'},clamp=v=>Math.max(0,Math.min(1,v)),smooth=(a,b,x)=>{const t=clamp((x-a)/(b-a));return t*t*(3-2*t);};
 let current=null,lastState={playing:false,...preset};
 const vertex=`#version 300 es
 void main(){vec2 p=vec2((gl_VertexID<<1)&2,gl_VertexID&2);gl_Position=vec4(p*2.-1.,0.,1.);}`;
 const fragment=`#version 300 es
 precision highp float;out vec4 color;
 uniform vec2 u_size,u_center,u_screen,u_offset,u_sceneOrigin,u_sceneSize,u_imageSize;
 uniform float u_border,u_pull,u_viscosity,u_wave,u_time,u_night,u_hasImage,u_fade;
 uniform sampler2D u_bg;
 float box(vec2 p,vec2 b,float r){vec2 q=abs(p)-b+r;return length(max(q,0.))+min(max(q.x,q.y),0.)-r;}
 float field(vec2 p){vec2 p1=p,p2=p;float gap=u_border-(u_center.y+26.);
 float pull=u_pull*9.5*(1.-smoothstep(3.,38.,gap))*smoothstep(-14.,2.,gap)*exp(-pow((p.x-u_center.x)/46.,2.));
 p1.y-=pull*smoothstep(-10.,12.,p.y-u_center.y);p2.y+=pull;
 float xr=p.x-u_center.x,rx=sqrt(xr*xr+2704.)-52.;p2.y-=sin(rx*.042-u_time*4.6)*exp(-rx*.0052)*u_wave;
 float a=box(p1-u_center,vec2(min(108.,u_size.x*.23),26.),26.),b=box(p2-vec2(u_size.x*.5,u_border+120.),vec2(u_size.x*.5,120.),24.),k=22.*u_viscosity,h=clamp(.5+.5*(b-a)/k,0.,1.);return mix(b,a,h)-k*h*(1.-h);}
 float dome(float d){float b=clamp(-d/22.,0.,1.);return sqrt(max(0.,1.-(1.-b)*(1.-b)));}
 void main(){vec2 p=vec2(gl_FragCoord.x, u_screen.y-gl_FragCoord.y)*u_size/u_screen;float d=field(p);if(d>1.){color=vec4(0.);return;}
 float z=dome(d),nx=-(dome(field(p+vec2(1.,0.)))-dome(field(p-vec2(1.,0.))))*9.,ny=-(dome(field(p+vec2(0.,1.)))-dome(field(p-vec2(0.,1.))))*9.;vec3 n=normalize(vec3(nx,ny,1.));
 float rim=smoothstep(-2.4,-.4,d),light=pow(max(dot(n,normalize(vec3(-.45,-.65,.6))),0.),22.);
 vec3 tint=mix(vec3(.58,.78,.89),vec3(.17,.35,.53),u_night);
 if(u_hasImage>.5){vec2 uv=(u_offset+p-u_sceneOrigin)/u_sceneSize,f=vec2(1.);float a=u_sceneSize.x/u_sceneSize.y,b=u_imageSize.x/u_imageSize.y;if(b>a)f.x=a/b;else f.y=b/a;uv=(uv-.5)*f+.5+n.xy*.018;tint=texture(u_bg,clamp(uv,0.,1.),1.).rgb;}
 vec3 water=clamp(tint+rim*.38+light*.52,0.,1.);float alpha=(1.-smoothstep(-.75,1.,d))*(.34+rim*.58+light*.26)*(1.-smoothstep(u_border+8.,u_border+28.,p.y))*u_fade;
 color=vec4(water,alpha);}`;
 const rounded=(x,y,bx,by,r)=>{const qx=Math.abs(x)-bx+r,qy=Math.abs(y)-by+r;return Math.hypot(Math.max(0,qx),Math.max(0,qy))+Math.min(Math.max(qx,qy),0)-r;};
 function field(x,y,s){const cx=s.width/2,gap=s.border-s.y-26,pull=s.pull*9.5*(1-smooth(3,38,gap))*smooth(-14,2,gap)*Math.exp(-(((x-cx)/46)**2)),rx=Math.hypot(x-cx,52)-52;
 const a=rounded(x-cx,y-pull*smooth(-10,12,y-s.y)-s.y,Math.min(108,s.width*.23),26,26),b=rounded(x-cx,y+pull-Math.sin(rx*.042-s.time*4.6)*Math.exp(-rx*.0052)*s.wave-s.border-120,s.width/2,120,24),k=22*s.viscosity,h=clamp(.5+.5*(b-a)/k);return b+(a-b)*h-k*h*(1-h);}
 const dome=d=>Math.sqrt(Math.max(0,1-(1-clamp(-d/22))**2));
 function stop(){if(!current)return;const c=current;current=null;cancelAnimationFrame(c.frame);c.card.classList.remove('wc-composer-coalescing');c.overlay.remove();if(c.gl){c.gl.deleteTexture(c.texture);c.gl.deleteProgram(c.program);c.gl.getExtension('WEBGL_lose_context')?.loseContext();}lastState={...c.state,playing:false};}
 function launch(stage,options={}){if(!stage||window.WhaleEffects?.disabled())return;const card=stage.querySelector('.composer-card');if(!card)return;stop();
 const r=card.getBoundingClientRect();if(r.width<1||r.height<1)return;
 const s={...preset,...options,mode:'A',playing:true,width:r.width,border:174,y:70,wave:0,time:0,phase:'approach'};
 const overlay=document.createElement('div');overlay.className='wc-gravity-overlay';overlay.setAttribute('aria-hidden','true');const canvas=document.createElement('canvas');canvas.className='wc-gravity-canvas';const label=document.createElement('span');label.className='wc-gravity-label';label.textContent=(s.text||'').slice(0,32);overlay.append(canvas,label);document.body.append(overlay);card.classList.add('wc-composer-coalescing');
 const gl=options.forceCPU?null:canvas.getContext('webgl2',{alpha:true,premultipliedAlpha:false,antialias:false});const c={overlay,canvas,label,card,stage,state:s,gl,frame:0};current=c;s.backend=gl?'WebGL2':'Canvas2D';const start=performance.now();
 if(gl){const compile=(type,source)=>{const sh=gl.createShader(type);gl.shaderSource(sh,source);gl.compileShader(sh);if(!gl.getShaderParameter(sh,gl.COMPILE_STATUS))throw Error(gl.getShaderInfoLog(sh));return sh;};
 try{const vs=compile(gl.VERTEX_SHADER,vertex),fs=compile(gl.FRAGMENT_SHADER,fragment);c.program=gl.createProgram();gl.attachShader(c.program,vs);gl.attachShader(c.program,fs);gl.linkProgram(c.program);gl.deleteShader(vs);gl.deleteShader(fs);if(!gl.getProgramParameter(c.program,gl.LINK_STATUS))throw Error(gl.getProgramInfoLog(c.program));gl.useProgram(c.program);c.uniforms={};for(const name of ['size','center','screen','offset','sceneOrigin','sceneSize','imageSize','border','pull','viscosity','wave','time','night','hasImage','fade','bg'])c.uniforms[name]=gl.getUniformLocation(c.program,'u_'+name);
 c.texture=gl.createTexture();gl.bindTexture(gl.TEXTURE_2D,c.texture);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,1,1,0,gl.RGBA,gl.UNSIGNED_BYTE,new Uint8Array([120,180,210,255]));gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_S,gl.CLAMP_TO_EDGE);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_WRAP_T,gl.CLAMP_TO_EDGE);
 const scene=document.querySelector('#shellScene');c.scene=scene;const url=scene&&getComputedStyle(scene).backgroundImage.match(/url\(["']?(.*?)["']?\)/)?.[1];if(url){const image=new Image();image.onload=()=>{if(current!==c)return;try{gl.bindTexture(gl.TEXTURE_2D,c.texture);gl.texImage2D(gl.TEXTURE_2D,0,gl.RGBA,gl.RGBA,gl.UNSIGNED_BYTE,image);gl.texParameteri(gl.TEXTURE_2D,gl.TEXTURE_MIN_FILTER,gl.LINEAR_MIPMAP_LINEAR);gl.generateMipmap(gl.TEXTURE_2D);c.image=image;}catch{/* Theme tint remains available for non-readable custom images. */}};image.src=url;}
 }catch(error){window.WhaleEffects.errors.push(error.message);stop();return;}
 }else c.ctx=canvas.getContext('2d');
 function draw(){const rect=card.getBoundingClientRect(),height=s.border+28,dpr=Math.min(devicePixelRatio||1,1.5);s.width=rect.width;s.cardTop=rect.top;s.overlayTop=rect.top-s.border;
 Object.assign(overlay.style,{left:rect.left+'px',top:s.overlayTop+'px',width:rect.width+'px',height:height+'px'});
 const w=Math.round(s.width*(gl?dpr:.7)),h=Math.round(height*(gl?dpr:.7));if(canvas.width!==w||canvas.height!==h){canvas.width=w;canvas.height=h;}
 label.style.top=s.y+'px';label.style.opacity=String(1-smooth(s.border-22,s.border+14,s.y));
 const night=['night','dusk'].includes(document.documentElement.dataset.coastPhase)||['night','dusk'].includes(document.documentElement.dataset.sceneTone),fade=1-smooth(4.4,4.8,s.elapsed);
 if(gl){const u=c.uniforms,sr=c.scene?.getBoundingClientRect()||{x:0,y:0,width:innerWidth,height:innerHeight};gl.viewport(0,0,w,h);gl.uniform2f(u.size,s.width,height);gl.uniform2f(u.screen,w,h);gl.uniform2f(u.center,s.width/2,s.y);gl.uniform2f(u.offset,rect.left,s.overlayTop);gl.uniform2f(u.sceneOrigin,sr.x,sr.y);gl.uniform2f(u.sceneSize,sr.width,sr.height);gl.uniform2f(u.imageSize,c.image?.width||1,c.image?.height||1);for(const k of ['border','pull','viscosity','wave','time'])gl.uniform1f(u[k],s[k]);gl.uniform1f(u.night,night?1:0);gl.uniform1f(u.fade,fade);gl.uniform1f(u.hasImage,c.image?1:0);gl.drawArrays(gl.TRIANGLES,0,3);
 }else{const im=c.ctx.createImageData(w,h);for(let py=0;py<h;py++)for(let px=0;px<w;px++){const x=(px+.5)/w*s.width,y=(py+.5)/h*height,d=field(x,y,s);if(d>1)continue;const nx=-(dome(field(x+1,y,s))-dome(field(x-1,y,s)))*9,ny=-(dome(field(x,y+1,s))-dome(field(x,y-1,s)))*9,n=Math.hypot(nx,ny,1),rim=smooth(-2.4,-.4,d),light=Math.max(0,(-.45*nx-.65*ny+.6)/n/Math.hypot(.45,.65,.6))**22,i=(py*w+px)*4;for(let k=0;k<3;k++)im.data[i+k]=Math.min(255,255*((night?[.17,.35,.53]:[.58,.78,.89])[k]+rim*.38+light*.52));im.data[i+3]=255*(1-smooth(-.75,1,d))*(.34+rim*.58+light*.26)*(1-smooth(s.border+8,s.border+28,y))*fade;}c.ctx.putImageData(im,0,0);}
 }
 function tick(now){if(current!==c)return;if(window.WhaleEffects.disabled()||document.hidden||!stage.isConnected||!card.getClientRects().length){stop();return;}s.elapsed=(now-start)/1000*s.speed;const t=clamp(s.elapsed/3.2);s.y=s.border-104+152*t*t*(3-2*t);s.phase=s.y<s.border-47?'approach':s.y<s.border-14?'neck':s.y<s.border+31?'arch':'calm';s.time=Math.max(0,s.elapsed-1.75);s.wave=(1-Math.exp(-s.time*5))*Math.exp(-s.time*.95)*s.amplitude*6.8;if(s.elapsed>=4.8){s.wave=0;stop();return;}draw();c.frame=requestAnimationFrame(tick);}
 c.frame=requestAnimationFrame(tick);return s;
 }
 window.WhaleGravity={launch,stop,get state(){return {...(current?.state||lastState)};}};
})();
