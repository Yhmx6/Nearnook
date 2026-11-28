/* Original coastal panorama. All dimensions below are in an 820-unit-high landscape. */
(() => {
  'use strict';
  const H = 820;
  const cache = new WeakMap();
  const tau = Math.PI * 2;
  function localPhase(date=new Date()){
    const m=date.getHours()*60+date.getMinutes();
    return m<300||m>=1170?"night":m<540?"dawn":m<990?"day":"dusk";
  }
  const palettes={
    day:["#82acc6","#a8c6d5","#d3dedc","#ece7d9","#c2d8d6","#b3d2d4","#96bdc5","#719ba7"],
    dawn:["#aca4be","#cdbac7","#e5d2c9","#ffe2bd","#d9c8bd","#c5ccca","#9bb9be","#819da6"],
    dusk:["#514b78","#94809c","#edaaa0","#ffd5a1","#e9b78e","#aa91a0","#746f8e","#494e72"],
    night:["#13223e","#243658","#3e5270","#69778a","#697d92","#425976","#324965","#243953"]
  };
  let choice="auto";
  try{const saved=localStorage.getItem("whalechat.coast-phase.v1");if(Object.hasOwn(palettes,saved))choice=saved;}catch{}
  let phase=choice==="auto"?localPhase():choice;
  function updatePhase(){
    const next=choice==="auto"?localPhase():choice;
    if(next!==phase){phase=next;document.dispatchEvent(new Event("whale-coast-phase"));}
  }
  setInterval(updatePhase,60000);

  function brush(c, fill, draw) {
    c.beginPath(); draw(c); c.fillStyle = fill; c.fill();
  }
  function stroke(c, color, width, draw) {
    c.beginPath(); draw(c); c.strokeStyle = color; c.lineWidth = width; c.stroke();
  }
  function wash(c, y1, y2, colors) {
    const g = c.createLinearGradient(0, y1, 0, y2);
    colors.forEach(([stop, color]) => g.addColorStop(stop, color));
    return g;
  }
  function randomFrom(seed) {
    return () => { seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0; return seed / 4294967296; };
  }
  function ellipse(c, x, y, rx, ry, color) {
    c.beginPath(); c.ellipse(x, y, rx, ry, 0, 0, tau); c.fillStyle = color; c.fill();
  }
  function silhouette(c, color, points) {
    brush(c, color, p => {
      p.moveTo(points[0], points[1]);
      for (let i = 2; i < points.length; i += 2) p.lineTo(points[i], points[i + 1]);
      p.closePath();
    });
  }
  function surface(width, height, density) {
    const canvas = document.createElement('canvas');
    canvas.width = Math.max(1, Math.round(width * density));
    canvas.height = Math.max(1, Math.round(height * density));
    const c = canvas.getContext('2d');
    c.scale(canvas.width / width, canvas.height / height);
    return {canvas, c};
  }

  // Irregular cloud silhouettes and warm, upward-facing lobes share a painted sprite.
  function cloud(width, height, seed, density) {
    const {canvas, c} = surface(width, height, density);
    const rnd = randomFrom(seed);
    const lobes = [];
    const bottom = height * .73;
    const count = Math.max(12, Math.round(width / 15));
    for (let i = 0; i < count; i++) {
      const t = (i + .5) / count;
      const envelope = Math.pow(Math.sin(Math.PI * t), .92);
      const crest = .47 + .48 * Math.exp(-Math.pow((t - .62) / .145, 2));
      const ry = (height * .29 + rnd() * height * .20) * envelope * crest;
      const rx = Math.min(2 * ry + 3, width / count * (1.4 + rnd()));
      const x = Math.max(rx, Math.min(width - rx, t * width));
      const y = bottom - ry * (.48 + rnd() * .18);
      lobes.push({x,y,rx,ry});
    }
    const shade = wash(c, height*.06, height*.93, [[0,'#fff9e7'],[.40,'#f7f3e4'],[.62,'#e8e8e1'],[.88,'#c1cfce'],[1,'#bad0d2']]);
    for (const l of lobes) ellipse(c,l.x,l.y,l.rx,l.ry,shade);
    c.save();
    c.globalCompositeOperation = 'source-atop';
    for (const l of lobes) {
      const x = l.x + l.rx * .16, y = l.y - l.ry * .30;
      const glow = c.createRadialGradient(x, y, 0, x, y, l.rx);
      glow.addColorStop(0,'rgba(255,253,236,.51)'); glow.addColorStop(1,'rgba(255,250,234,0)');
      ellipse(c,x,y,l.rx,l.ry,glow);
    }
    for (let i=0;i<12;i++) {
      const x=width*(.07+rnd()*.95), y=height*(.72+rnd()*.17);
      ellipse(c,x,y,width*(.06+rnd()*.19),height*(.007+rnd()*.016),'rgba(157,183,190,.14)');
    }
    c.restore();
    return canvas;
  }

  function coast(c, w) {
    // Distant island chain: low photographic skyline, with the open water at centre left.
    const pts = [[0,392],[.025,389],[.055,393],[.08,394],[.11,403],[.135,404],
      [.158,408],[.193,410],[.21,416],[.29,418],[.315,414],[.336,413],[.365,404],
      [.39,402],[.416,395],[.445,398],[.48,391],[.515,386],[.541,376],[.554,378],
      [.568,373],[.58,375],[.608,364],[.62,365],[.636,358],[.65,361],[.673,354],
      [.69,356],[.708,351],[.725,354],[.75,344],[.777,350],[.803,342],[.82,346],
      [.842,335],[.86,337],[.885,331],[.905,337],[.925,329],[.955,336],[1,324]];
    brush(c, wash(c,330,425,[[0,'#a0b6bd'],[1,'#c5d3ce']]),p=>{
      p.moveTo(0,426); for(const [x,y] of pts) p.lineTo(x*w,y);
      p.lineTo(w+1,428); p.closePath();
    });
    // Stepped slopes stack from sun-bleached blue to muted eucalyptus.
    brush(c,wash(c,353,447,[[0,'#879fa6'],[1,'#adbfbb']]),p=>{
      p.moveTo(w*.42,426); p.bezierCurveTo(w*.5,420,w*.51,408,w*.545,409);
      p.bezierCurveTo(w*.59,410,w*.626,374,w*.66,383);
      p.bezierCurveTo(w*.70,396,w*.755,355,w*.785,365);
      p.bezierCurveTo(w*.83,381,w*.9,335,w,345); p.lineTo(w,433);p.closePath();
    });
    brush(c,wash(c,353,464,[[0,'#829b98'],[.54,'#91a69d'],[1,'#acb7a8']]),p=>{
      p.moveTo(w*.59,430);p.bezierCurveTo(w*.625,424,w*.64,427,w*.662,421);
      p.bezierCurveTo(w*.70,414,w*.72,418,w*.743,404);
      p.bezierCurveTo(w*.77,389,w*.78,394,w*.805,390);
      p.bezierCurveTo(w*.843,383,w*.849,375,w*.877,377);
      p.bezierCurveTo(w*.914,380,w*.952,354,w,355);
      p.lineTo(w+1,450);p.bezierCurveTo(w*.88,444,w*.72,433,w*.59,430);
    });
    stroke(c,'rgba(243,230,202,.72)',2,p=>{
      p.moveTo(w*.60,430);p.bezierCurveTo(w*.75,432,w*.86,443,w,448);
    });
    const rnd = randomFrom(704);
    // Thin light-catching terraces describe the face of the headland.
    for(let i=0;i<7;i++){
      const x=w*(.785+rnd()*.19), y=405+rnd()*11;
      const extent=6+rnd()*w*.045;
      stroke(c,'rgba(209,210,183,.38)',.8,p=>{
        p.moveTo(x,y);p.bezierCurveTo(x+extent*.28,y-3,x+extent*.62,y-.6,x+extent,y-5);
      });
    }
    for(let i=0;i<Math.round(w/19);i++) {
      const t=rnd(), x=w*(.665+t*.335), y=426+t*15-rnd()*(4+15*t);
      c.fillStyle = ['#d6d4bb','#d3c3ac','#e8dfc6','#a4ada4'][i%4];
      const ww=1.2+rnd()*4.4; c.fillRect(x,y,ww,1+rnd()*1.6);
    }
    // A small harbour light gives scale to the far shore.
    const x=w*.708,y=431;
    silhouette(c,'#a5b4ac',[x-13,y,x+18,y-.3,x+23,y+1,x-14,y+1]);
    silhouette(c,'#f5ead0',[x-2.5,y,x-1.5,y-12,x+1.4,y-12,x+2.4,y]);
    c.fillStyle='#a77862';c.fillRect(x-1.9,y-14,3.8,3.2);
    silhouette(c,'#728b90',[x-3.1,y-14,x,y-16.5,x+3.1,y-14]);
  }

  const railHeight = (x,w) => 662 + 42 * (1 - x / w);
  function bridge(c,w) {
    const ry=x=>railHeight(x,w);
    const span=110;
    // The ocean remains visible through the viaduct.
    for(let x=-span; x<w+span; x+=span) {
      const y=ry(x), yn=ry(x+span), d=10;
      brush(c,wash(c,y,y+110,[[0,'#7d9390'],[.13,'#a4afa2'],[1,'#788d88']]),p=>{
        p.moveTo(x,y+10);p.lineTo(x+span,yn+10);p.lineTo(x+span,yn+130);
        p.lineTo(x+span-d,yn+130);p.lineTo(x+span-d,yn+56);
        p.bezierCurveTo(x+span-d,yn+20,x+d,y+19,x+d,y+56);
        p.lineTo(x+d,y+130);p.lineTo(x,y+130);p.closePath();
      });
      stroke(c,'rgba(227,216,187,.56)',2,p=>{
        p.moveTo(x+d+1,y+111);p.lineTo(x+d+1,y+56);
        p.bezierCurveTo(x+d+1,y+18,x+span-d,yn+20,x+span-d,yn+56);
      });
    }
    silhouette(c,'#a7aaa0',[-2,ry(0)-2,w+2,ry(w)-2,w+2,ry(w)+12,-2,ry(0)+12]);
    stroke(c,'#c7c5af',2.8,p=>{p.moveTo(0,ry(0)+7);p.lineTo(w,ry(w)+7);});
    stroke(c,'#586f71',2.5,p=>{p.moveTo(0,ry(0)-2);p.lineTo(w,ry(w)-2);});
    for(let x=0; x<w; x+=14) {
      stroke(c,'rgba(88,102,95,.49)',1.15,p=>{p.moveTo(x,ry(x));p.lineTo(x+1,ry(x)+3);});
    }
  }

  function baseLayer(w,density,phase) {
    const pal=palettes[phase];
    const {canvas,c}=surface(w,H,density);
    c.fillStyle=wash(c,0,425,[[0,pal[0]],[.33,pal[1]],[.73,pal[2]],[1,pal[3]]]);
    c.fillRect(0,0,w,430);
    // Quiet veils of high cirrus sit above the main cloud layer.
    for(let i=0;i<7;i++){
      const x=w*(.22+i*.106), y=95+i*6;
      brush(c,'rgba(244,247,234,.14)',p=>{
        p.moveTo(x-45,y+4);p.bezierCurveTo(x+8,y-4,x+65,y-3,x+133,y-11);
        p.bezierCurveTo(x+59,y+1,x+9,y+1,x-45,y+4);
      });
    }
    c.fillStyle=wash(c,417,H,[[0,pal[4]],[.13,pal[5]],[.40,pal[6]],[1,pal[7]]]);
    c.fillRect(0,417,w,H-417);
    const glow=c.createRadialGradient(w*.28,421,0,w*.28,421,w*.54);
    glow.addColorStop(0,'rgba(255,239,204,.38)');glow.addColorStop(1,'rgba(255,242,213,0)');
    c.fillStyle=glow;c.fillRect(0,417,w,H-417);
    const rnd=randomFrom(933);
    for(let i=0;i<Math.ceil(w*.34);i++){
      const d=Math.pow(rnd(),1.5), x=w*rnd(), y=419+340*d;
      const length=(3+43*rnd())*(.28+d);
      stroke(c,i%3?'rgba(238,240,221,.31)':'rgba(80,139,150,.24)',.45+d*.85,p=>{
        p.moveTo(x,y);p.quadraticCurveTo(x+length*.47,y-1.3*d,x+length,y-.3*d);
      });
    }
    if(phase==="night"){
      for(let i=0;i<Math.ceil(w/9);i++)ellipse(c,rnd()*w,30+rnd()*286,.65+rnd()*.65,.9,"rgba(251,241,210,.60)");
      ellipse(c,w*.30,100,13,13,"#f5e8ca");
    }
    coast(c,w);
    bridge(c,w);
    // Low foreground cape under the line, near vegetation confined to the banks.
    brush(c,wash(c,741,H,[[0,'#788f86'],[1,'#57776f']]),p=>{
      p.moveTo(0,738);p.bezierCurveTo(w*.085,739,w*.11,778,w*.21,780);
      p.bezierCurveTo(w*.30,783,w*.36,822,w*.46,827);p.lineTo(0,826);p.closePath();
    });
    brush(c,wash(c,702,H,[[0,'#98a58b'],[.32,'#849a86'],[1,'#5f817c']]),p=>{
      p.moveTo(w*.51,H+4);p.bezierCurveTo(w*.64,775,w*.70,791,w*.78,758);
      p.bezierCurveTo(w*.835,735,w*.91,749,w,701);p.lineTo(w,H+5);p.closePath();
    });
    for(let i=0;i<Math.round(w*.17);i++){
      const x=rnd()*w, y=H+rnd()*18;
      if(x>w*.23&&x<w*.76)continue;
      const z= .7 + rnd()*.7;
      const top=y-z*(11+35*rnd());
      stroke(c, i%4===0?'#b2b294':'#738b79',1.2,p=>{
        p.moveTo(x,y);p.quadraticCurveTo(x-2,top+7,x-4,top);
        if(i%4===0){p.moveTo(x-4,top);p.lineTo(x-8,top-4);}
      });
    }
    if(phase!=="day"){
      c.fillStyle=wash(c,330,H,[[0,"transparent"],[.18,phase==="night"?"rgba(21,40,66,.67)":phase==="dusk"?"rgba(135,81,77,.27)":"rgba(252,216,217,.25)"],[1,phase==="night"?"rgba(13,29,49,.78)":phase==="dusk"?"rgba(91,58,79,.46)":"rgba(214,206,221,.18)"]]);c.fillRect(0,330,w,H-330);
    }
    return canvas;
  }

  function carriage(c,x,lead) {
    c.save(); c.translate(x,0);
    c.fillStyle='#425c63'; c.fillRect(7,-8,59,4);
    for(const axle of [13,22,52,61]) ellipse(c,axle,-4,2.8,2.8,'#465d62');
    brush(c,'#cc8b65',p=>{
      p.moveTo(0,-8);p.lineTo(0,-25);p.quadraticCurveTo(1,-32,6,-33);
      p.lineTo(65,-33);p.quadraticCurveTo(70,-32,71,-28);
      p.lineTo(lead?74:71,-10);p.quadraticCurveTo(72,-7,68,-7);p.lineTo(3,-7);p.closePath();
    });
    brush(c,'#eee5cb',p=>{
      p.moveTo(1,-24);p.lineTo(70.9,-24);p.lineTo(lead?72.4:71,-15);
      p.lineTo(1,-15);p.closePath();
    });
    stroke(c,'#f1d4a9',1.5,p=>{p.moveTo(6,-32.5);p.lineTo(64,-32.5);});
    for(let i=0;i<6;i++) {
      const wx=5+i*10.6;
      c.fillStyle=phase==='night'?'#ffe29a':i===1||i===4?'#688b97':'#718e96'; c.fillRect(wx,-23.8,7.5,7.4);
      c.fillStyle='rgba(186,216,211,.60)';c.fillRect(wx+.7,-23.2,2.3,5.7);
    }
    if(lead) {
      if(phase==="night"){
        const beam=c.createLinearGradient(70,0,151,0);beam.addColorStop(0,"rgba(255,224,154,.55)");beam.addColorStop(1,"transparent");
        silhouette(c,beam,[71,-14,151,-22,151,0,71,-11]);
      }
      silhouette(c,'#536f7b',[66,-26,70.2,-26,71.8,-18,66,-18]);
      c.fillStyle='#fff1bb';c.fillRect(70.5,-13,2,.9);
    }
    stroke(c,'#ad8067',.8,p=>{p.moveTo(25,-24);p.lineTo(25,-9);p.moveTo(35,-24);p.lineTo(35,-9);});
    c.fillStyle='#84918b';c.fillRect(21,-35,13,2.5);c.fillRect(48,-35,9,2.5);
    c.restore();
  }
  function train(c,w,t) {
    const run=w+280;
    const x=((t*9.6+w*.73+225)%run+run)%run-225;
    c.save();c.translate(x,railHeight(x,w)-2);c.rotate(Math.atan(-42/w));
    if(phase==="night")ellipse(c,70,113,63,2.7,"rgba(255,215,141,.22)");
    carriage(c,0,false);
    c.fillStyle='#536969';c.fillRect(69,-15,7,5);
    carriage(c,75,true);c.restore();
  }
  function poles(c,w) {
    for(const ratio of [.085,.927]){
      const x=w*ratio, y=railHeight(x,w), sign=ratio<.5?1:-1;
      silhouette(c,'#748a88',[x-2.1,y+1,x-.9,y-72,x+.8,y-72,x+2.5,y+1]);
      stroke(c,'#788c88',1.8,p=>{
        p.moveTo(x,y-69);p.lineTo(x+sign*15,y-68);p.lineTo(x+sign*3,y-57);
      });
    }
    stroke(c,'rgba(104,125,127,.52)',.8,p=>{
      const a=w*.085,b=w*.927,ay=railHeight(a,w)-68,by=railHeight(b,w)-68;
      p.moveTo(0,railHeight(0,w)-65);p.lineTo(a,ay);p.quadraticCurveTo((a+b)/2,(ay+by)/2+9,b,by);p.lineTo(w,railHeight(w,w)-65);
    });
  }

  function sail(c,w,t) {
    const x=w*.348+Math.sin(t*.009)*w*.018, y=502+Math.sin(t*.45)*.4;
    c.save();c.translate(x,y);c.rotate(Math.sin(t*.33)*.025);
    stroke(c,'rgba(236,234,205,.77)',.85,p=>{p.moveTo(-18,.5);p.quadraticCurveTo(-11,0,-3,.3);});
    brush(c,'#f0e9cf',p=>{p.moveTo(1,-14);p.quadraticCurveTo(-1,-7,-5,-2);p.lineTo(1,-2);p.closePath();});
    silhouette(c,'#c0b6a1',[2,-11,6,-3,2,-2]);
    silhouette(c,'#7b9193',[-7,-1,7,-1,4,1,-4,1]);
    stroke(c,'rgba(102,147,154,.42)',1,p=>{p.moveTo(-5,3);p.lineTo(5,3);});c.restore();
  }

  function paint(ctx,width,height,time) {
    if(!(width>0&&height>0))return;
    const scale=height/H, w=width/scale;
    const density=Math.min(1.65,Math.max(.1,ctx.canvas.width/width*scale),2048/w);
    let layers=cache.get(ctx.canvas);
    if(!layers || layers.w!==w || layers.density!==density || layers.phase!==phase) {
      const widthMain=Math.min(510,w*.55);
      const widthSmall=Math.min(350,w*.40);
      layers={w,density,phase,previous:layers?.w===w && layers.phase!==phase?layers.base:null,changed:performance.now(),base:baseLayer(w,density,phase),widthMain,widthSmall,
        cloudA:cloud(widthMain,155,312,density),cloudB:cloud(widthSmall,78,866,density)};
      cache.set(ctx.canvas,layers);
    }
    const t=Number.isFinite(time)?time:0;
    ctx.save();
    ctx.scale(scale,scale);
    ctx.drawImage(layers.base,0,0,w,H);
    if(layers.previous){
      const mix=Math.max(0,1-(performance.now()-layers.changed)/760);
      if(mix && !matchMedia("(prefers-reduced-motion:reduce)").matches){ctx.globalAlpha=mix;ctx.drawImage(layers.previous,0,0,w,H);ctx.globalAlpha=1;}else layers.previous=null;
    }
    const cloudAlpha=phase==="night"?.12:phase==="dusk"?.42:phase==="dawn"?.83:1;
    ctx.globalAlpha=cloudAlpha;
    const drift=Math.sin(t/66);
    ctx.drawImage(layers.cloudA,w*.79-layers.widthMain/2+drift*20,110,layers.widthMain,155);
    ctx.globalAlpha=.84*cloudAlpha;
    ctx.drawImage(layers.cloudB,w*.10-layers.widthSmall/2+drift*12,300,layers.widthSmall,78);
    ctx.globalAlpha=1;
    // Sparse moving glints keep the surface alive without shimmering under small type.
    for(let i=0;i<27;i++) {
      const y=456+((i*47)%174), x=((i*139.3+w*.11)%w)+Math.sin(t*.12+i)*1.8;
      const alpha=.15+.14*Math.sin(t*.31+i*2.7);
      stroke(ctx,'rgba(255,246,216,'+alpha+')',.9,p=>{p.moveTo(x,y);p.quadraticCurveTo(x+6,y-.8,x+14+(i%8),y);});
    }
    for(let i=0;i<4;i++){
      const x=w*(.22+i*.021)+Math.sin(t*.024+i*.13)*22, y=342+(i%3)*6+Math.sin(t*.16+i)*1.2;
      const wing=.85+Math.sin(t*1.21+i)*.55;
      stroke(ctx,'rgba(79,112,125,.60)',.95,p=>{
        p.moveTo(x-3.3,y-wing);p.quadraticCurveTo(x-1,y-.6,x,y+.4);p.quadraticCurveTo(x+1.2,y-1.5,x+3.2,y-wing*.8);
      });
    }
    if(phase==="night"||phase==="dusk"){
      const x=w*.708,y=417,glow=ctx.createRadialGradient(x,y,0,x,y,26);
      glow.addColorStop(0,"rgba(255,223,151,.88)");glow.addColorStop(1,"transparent");
      ctx.globalAlpha=.68+Math.sin(t*.8)*.14;
      silhouette(ctx,"rgba(255,226,170,.13)",[x,y,x-71,y+3,x-74,y+14]);ellipse(ctx,x,y,26,26,glow);ctx.globalAlpha=1;
      if(phase==="night")for(let i=0;i<10;i++)ellipse(ctx,(w*.13+i*93)%w,65+i*17,.95,.95,"rgba(254,248,220,"+(.4+.3*Math.sin(t*.7+i))+")");
    }
    sail(ctx,w,t);train(ctx,w,t);poles(ctx,w);ctx.restore();
  }
  window.WhaleScenery={paint,get phase(){return phase;},get choice(){return choice;},localPhase,
    choose(value){if(value!=="auto"&&!Object.hasOwn(palettes,value))return;choice=value;
      try{localStorage.setItem("whalechat.coast-phase.v1",value);}catch{}updatePhase();}
  };
})();


(function () {
  'use strict';

  // Each cross-section describes the same fold, from its open end to its narrow waist.
  const sections = [
    [-0.28, 1.06, 1.14], [-0.04, 1.02, 0.96], [0.18, 0.72, 0.68],
    [0.40, 0.61, 0.51], [0.57, 0.60, 0.43], [0.72, 0.46, 0.54],
    [0.86, 0.14, 0.85], [1.02, -0.08, 1.10], [1.27, -0.10, 1.26]
  ];
  // Mid-tones stay light enough for ink text. A few narrow folds pick up reflected colour.
  const layers = [
    [-1.25, '#a7bed1', '#c7d8e0', '#dae5e9'],
    [-0.87, '#b9ccda', '#e0e9ec', '#e9eeee'],
    [-0.61, '#d0dde6', '#c4d3dd', '#d6d6dc'],
    [-0.48, '#c8d0dd', '#d9d8e0', '#e5dbd9'],
    [-0.33, '#dddde3', '#f0e8e2', '#e6d9d5'],
    [-0.25, '#f1ece8', '#f8f5ed', '#f3eee6'],
    [ 0.09, '#c6d8e1', '#d2e1e5', '#e9eef0'],
    [ 0.16, '#9eb9cc', '#b0cad9', '#cfdee7'],
    [ 0.42, '#b1c7d9', '#ccd9e7', '#dadce7'],
    [ 0.59, '#cbd0df', '#dedde8', '#e6dfe4'],
    [ 0.83, '#dfe7e8', '#f1efeb', '#eae5e5'],
    [ 1.05, '#c4d7e1', '#d0e0e6', '#e2e9ec']
  ];

  function traceFold(ctx, points) {
    ctx.moveTo(points[0].x, points[0].y);
    for (let i = 0; i < points.length - 1; i++) {
      const before = points[Math.max(0, i - 1)];
      const a = points[i], b = points[i + 1];
      const after = points[Math.min(points.length - 1, i + 2)];
      ctx.bezierCurveTo(
        a.x + (b.x - before.x) / 6, a.y + (b.y - before.y) / 6,
        b.x - (after.x - a.x) / 6, b.y - (after.y - a.y) / 6,
        b.x, b.y
      );
    }
  }

  // The gradients depend on the viewport and context, while the paths move every frame.
  const paints = new WeakMap();
  function getPaints(ctx, w, h) {
    let entry = paints.get(ctx);
    if (entry && entry.w === w && entry.h === h) return entry;
    const fills = layers.map(function (layer) {
      const g = ctx.createLinearGradient(0, 0.78 * h, w, 0.26 * h);
      g.addColorStop(0, layer[1]);
      g.addColorStop(0.54, layer[2]);
      g.addColorStop(1, layer[3]);
      return g;
    });
    const light = ctx.createLinearGradient(0, h, w, 0);
    light.addColorStop(0, 'rgba(251,250,247,.02)');
    light.addColorStop(0.37, 'rgba(255,255,255,.58)');
    light.addColorStop(0.62, 'rgba(243,252,255,.80)');
    light.addColorStop(1, 'rgba(255,255,255,.07)');
    entry = { w: w, h: h, fills: fills, light: light };
    paints.set(ctx, entry);
    return entry;
  }

  function paint(ctx, w, h, time) {
    if (!w || !h) return;
    const palette = getPaints(ctx, w, h);
    const frame = sections.map(function (s, i) {
      const bend = Math.sin(time * 0.115 - i * 0.72);
      const rise = Math.cos(time * 0.079 + i * 0.92);
      return {
        x: w * (s[0] + 0.036 * bend),
        y: h * (s[1] + 0.041 * rise),
        width: h * (s[2] + 0.045 * bend)
      };
    });
    ctx.save();
    ctx.fillStyle = '#a3bacd';
    ctx.fillRect(0, 0, w, h);
    for (let k = 0; k < layers.length; k++) {
      const level = layers[k][0];
      const points = frame.map(function (f) {
        return { x: f.x, y: f.y + f.width * level };
      });
      ctx.beginPath();
      traceFold(ctx, points);
      ctx.lineTo(points[points.length - 1].x, h * 3);
      ctx.lineTo(points[0].x, h * 3);
      ctx.closePath();
      ctx.fillStyle = palette.fills[k];
      ctx.fill();
      // A short, soft falloff on the inside of three folds gives the broad shapes depth.
      // Stroke the same curve at nested widths; no full-viewport blur on each frame.
      if (k === 4 || k === 7 || k === 10) {
        ctx.save();
        ctx.clip();
        ctx.beginPath();
        traceFold(ctx, points);
        ctx.strokeStyle = 'rgba(42,68,99,.033)';
        const falloff = Math.min(w, h) * 0.087;
        for (let step = 5; step > 0; step--) {
          ctx.lineWidth = Math.max(0.7, falloff * step * step / 25);
          ctx.stroke();
        }
        ctx.restore();
      }
      if (k === 3 || k === 6 || k === 9) {
        ctx.beginPath();
        traceFold(ctx, points);
        ctx.strokeStyle = palette.light;
        ctx.lineWidth = Math.max(0.65, Math.min(w, h) * 0.0022);
        ctx.stroke();
      }
    }
    ctx.restore();
  }

  window.WhaleFlow = { paint: paint };
})();


// One animated painting supplies the window and the visible crops used by its glass lenses.
(function () {
  'use strict';
  const renderers = {coast: window.WhaleScenery, flow: window.WhaleFlow};
  const posters = Object.create(null);
  const crops = new Map();
  const shell = document.getElementById('shellScene');
  const root = document.documentElement;
  const canvas = document.createElement('canvas');
  canvas.className = 'wall-motion-scene';
  canvas.setAttribute('aria-hidden', 'true');
  const ctx = canvas.getContext('2d', {alpha: false});
  const calm = matchMedia('(prefers-reduced-motion: reduce)');
  const solid = matchMedia('(forced-colors: active), (prefers-reduced-transparency: reduce), (prefers-contrast: more)');
  let active = '', width = 0, height = 0, clock = 0, frame = 0, last = 0;
  let optics = null, rim = null, edges = [];

  // The main canvas is also the source for the bubbles and the native snapshot.
  // Separate strips avoid copying a full texture onto itself or changing those pixels.
  function layoutRim() {
    if (!active || !optics || !width || !height) return;
    if (!rim) {
      rim = document.createElement('span');
      rim.setAttribute('aria-hidden', 'true');
      Object.assign(rim.style, {position:'absolute', inset:'0', pointerEvents:'none', overflow:'hidden'});
      edges = ['top','bottom','left','right'].map(side => {
        const strip = document.createElement('canvas');
        Object.assign(strip.style, {position:'absolute', display:'block', [side]:'0'});
        rim.append(strip);
        return {side, strip, brush:strip.getContext('2d')};
      });
      shell.append(rim);
    }
    const {bezel, curvature, refraction, specular, chroma, radius} = optics;
    const band = Math.min(1.2 + 4.2 * bezel, width / 4, height / 4);
    const reach = Math.min(band + .35 * refraction * (.6 + curvature / 9), width / 2, height / 2);
    const sx = canvas.width / width, sy = canvas.height / height;
    shell.style.clipPath = 'inset(0 round ' + radius + 'px)';
    rim.style.borderRadius = radius + 'px';
    // Inset highlights go on top of the sampled strips.
    rim.style.outline = '1px solid rgba(241,249,255,' + (.44 * specular) + ')';
    rim.style.outlineOffset = '-1px';
    for (const edge of edges) {
      const {side, strip} = edge;
      const horizontal = side === 'top' || side === 'bottom';
      const near = side === 'top' || side === 'left';
      const w = horizontal ? width : band, h = horizontal ? band : height;
      // Inward-facing reflected sample meets the underlying scene at the inner seam.
      const start = near ? band : (horizontal ? height : width) - band - reach;
      edge.sample = horizontal ? [0,start*sy,canvas.width,reach*sy] : [start*sx,0,reach*sx,canvas.height];
      const cw = Math.max(1, Math.ceil(w * sx)), ch = Math.max(1, Math.ceil(h * sy));
      if (strip.width !== cw) strip.width = cw;
      if (strip.height !== ch) strip.height = ch;
      strip.style.width = w + 'px'; strip.style.height = h + 'px';
      strip.style[horizontal ? 'left' : 'top'] = '0';
      strip.style.opacity = refraction ? String(Math.min(.94, .30 + refraction / 50)) : '0';
      edge.brush.setTransform(horizontal ? 1 : -1, 0, 0, horizontal ? -1 : 1, horizontal ? 0 : cw, horizontal ? ch : 0);
      const tint = near ? '237,249,255' : '79,105,145';
      edge.glint = 'rgba(' + tint + ',' + ((near ? .30 : .19) * specular + .07 * chroma) + ')';
    }
  }
  function drawRim() {
    for (const {sample,brush,strip,glint} of edges) {
      brush.drawImage(canvas, ...sample, 0, 0, strip.width, strip.height);
      brush.fillStyle = glint;
      brush.fillRect(0, 0, strip.width, strip.height);
    }
  }
  function setShellOptics(next) {
    optics = next;
    if (!active || !next) {
      if (rim) { rim.remove(); shell.style.removeProperty('clip-path'); }
      rim = null; edges = [];
      return;
    }
    resize();
    layoutRim(); drawRim();
  }

  function makePoster(id) {
    if (!renderers[id]) return '';
    if (!posters[id]) {
      const still = document.createElement('canvas');
      still.width = 800; still.height = 450;
      const brush = still.getContext('2d', {alpha: false});
      if (!brush) return '';
      renderers[id].paint(brush, still.width, still.height, 0);
      posters[id] = still.toDataURL('image/jpeg', .86);
    }
    return posters[id];
  }

  function blit(crop) {
    if (!width || !height || !crop.w || !crop.h) return;
    const sx = canvas.width / width, sy = canvas.height / height;
    crop.ctx.drawImage(canvas, crop.x * sx, crop.y * sy, crop.w * sx, crop.h * sy,
      0, 0, crop.canvas.width, crop.canvas.height);
  }
  function align(copy, layer, source) {
    if (!active || copy?.dataset.scene !== 'shell') return;
    const x = Math.max(0, layer.left - source.left), y = Math.max(0, layer.top - source.top);
    const w = Math.min(source.width, layer.right - source.left) - x;
    const h = Math.min(source.height, layer.bottom - source.top) - y;
    if (w <= 0 || h <= 0) { release(copy); return; }
    let crop = crops.get(copy);
    if (crop && x === crop.x && y === crop.y && w === crop.w && h === crop.h) return;
    if (!crop) {
      const tile = document.createElement('canvas');
      copy.append(tile);
      crop = {canvas: tile, ctx: tile.getContext('2d', {alpha: false})};
      crops.set(copy, crop);
    }
    Object.assign(crop, {x, y, w, h});
    const scale = Math.min(1, canvas.width / Math.max(1, width), canvas.height / Math.max(1, height));
    const cw = Math.max(1, Math.ceil(w * scale)), ch = Math.max(1, Math.ceil(h * scale));
    if (crop.canvas.width !== cw) crop.canvas.width = cw;
    if (crop.canvas.height !== ch) crop.canvas.height = ch;
    Object.assign(crop.canvas.style, {left:x+'px', top:y+'px', width:w+'px', height:h+'px'});
    blit(crop);
  }
  function release(copy) {
    const crop = crops.get(copy);
    if (crop) { crop.canvas.remove(); crops.delete(copy); }
  }
  function refreshCopies() {
    if (active) for (const crop of crops.values()) blit(crop);
  }
  function paint() {
    if (!active || !width || !height || !ctx) return;
    ctx.setTransform(canvas.width / width, 0, 0, canvas.height / height, 0, 0);
    renderers[active].paint(ctx, width, height, clock);
    drawRim();
    if (!root.hasAttribute('data-chat-scrolling')) refreshCopies();
    window.whaleBubbleGlass?.request();
  }
  function paused() {
    return document.hidden || calm.matches || solid.matches || root.dataset.motion === 'reduced' || root.classList.contains('desk-docked');
  }
  function tick(now) {
    frame = 0;
    if (!active || paused()) { last = 0; return; }
    const elapsed = now - last;
    if (!last || elapsed >= 1000 / 24 - 1) {
      const dt = last ? Math.min(.15, elapsed / 1000) : 0;
      last = now;
      clock += dt;
      paint();
    }
    frame = requestAnimationFrame(tick);
  }
  function run() {
    if (!active || paused()) {
      cancelAnimationFrame(frame); frame = 0; last = 0;
    } else if (!frame) frame = requestAnimationFrame(tick);
  }
  function resize() {
    if (!active) return;
    const w = shell.clientWidth, h = shell.clientHeight;
    if (!w || !h) return;
    // At higher frost levels, sample the painting on a coarser grid and interpolate
    // it to the viewport. No window-sized blur or readback runs on moving pixels.
    const frostScale = optics?.blur ? 1 / Math.hypot(1, 1.8 * optics.blur) : Infinity;
    const scale = Math.min(devicePixelRatio || 1, 1.5, 1920 / w, 1200 / h, frostScale);
    const cw = Math.max(1, Math.round(w * scale)), ch = Math.max(1, Math.round(h * scale));
    if (w !== width || h !== height || cw !== canvas.width || ch !== canvas.height) {
      width = w; height = h;
      canvas.width = cw;
      canvas.height = ch;
      layoutRim();
      paint();
    }
  }
  function select(id) {
    const next = Object.hasOwn(renderers, id) && renderers[id] && ctx ? id : '';
    root.dataset.sceneTone=next==='coast'?window.WhaleScenery.phase:'neutral';
    if (next === active) return;
    active = next;
    clock = last = 0;
    if (active) {
      root.dataset.wallMotion = active;
      if (!canvas.isConnected) shell.append(canvas);
      width = height = 0; resize();
    } else {
      delete root.dataset.wallMotion;
      setShellOptics(null);
      for (const copy of crops.keys()) release(copy);
      canvas.remove();
      canvas.width = canvas.height = 1;
      width = height = 0;
    }
    run();
    document.dispatchEvent(new Event('whale-wall-motion-change'));
  }
  document.addEventListener('whale-coast-phase',()=>{
    delete posters.coast;
    if(active==='coast'){root.dataset.sceneTone=window.WhaleScenery.phase;paint();}
  });
  document.addEventListener('visibilitychange', run);
  calm.addEventListener('change', run);
  solid.addEventListener('change', run);
  new MutationObserver(run).observe(root, {attributes:true, attributeFilter:['data-motion','class']});
  new ResizeObserver(resize).observe(shell);

  window.whaleWallMotion = {
    select, align, release, setShellOptics, refreshCopies, poster: makePoster,
    snapshot() {
      if (!active || !width || !height) return '';
      const still = document.createElement('canvas');
      const scale = Math.min(1, 1400 / canvas.width, 1050 / canvas.height);
      still.width = Math.max(1, Math.round(canvas.width * scale));
      still.height = Math.max(1, Math.round(canvas.height * scale));
      still.getContext('2d').drawImage(canvas, 0, 0, still.width, still.height);
      return still.toDataURL('image/jpeg', .86);
    }
  };
})();
