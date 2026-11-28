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
  const renderers = {coast: window.WhaleScenery, video: window.WhaleScenery, flow: window.WhaleFlow};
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
    if(id==='coast')return WhaleScenery.poster();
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
    return root.classList.contains('desktop-minimized') || document.hidden || calm.matches || solid.matches || root.dataset.motion === 'reduced' || root.classList.contains('desk-docked');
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
    WhaleScenery.syncVideo(paused());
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
    const frostScale = active==='flow' && optics?.blur ? 1 / Math.hypot(1, 1.8 * optics.blur) : Infinity;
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
    WhaleScenery.select(active);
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
  document.addEventListener('whale-photo-ready',()=>{paint();run();});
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
