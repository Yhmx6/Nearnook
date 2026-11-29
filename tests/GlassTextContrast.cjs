function textSamples(strict=false) {
  const samples=[];
  const walker=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT);
  function add(el,rect,caption,style) {
    // Range rectangles include text hidden by ellipsis and scrolling ancestors.
    // Audit the visible glyph area, never the sea outside a clipped text box.
    let left=rect.left,right=rect.right,top=rect.top,bottom=rect.bottom;
    for(let parent=el;parent;parent=parent.parentElement){
      const css=getComputedStyle(parent),box=parent.getBoundingClientRect();
      // Hover toolbars stay in keyboard order while fully transparent. Their text
      // is not painted; audit their revealed state separately, not the sea beneath.
      if(Number(css.opacity)===0 || css.visibility==='hidden' || css.display==='none')return;
      if(/hidden|clip|auto|scroll/.test(css.overflowX)){left=Math.max(left,box.left+parent.clientLeft);right=Math.min(right,box.left+parent.clientLeft+parent.clientWidth);}
      if(/hidden|clip|auto|scroll/.test(css.overflowY)){top=Math.max(top,box.top+parent.clientTop);bottom=Math.min(bottom,box.top+parent.clientTop+parent.clientHeight);}
    }
    rect=new DOMRect(left,top,Math.max(0,right-left),Math.max(0,bottom-top));
    if(el.closest('script,style,svg,[hidden],:disabled') || !el.checkVisibility() ||
       rect.width<1 || rect.height<1 || rect.bottom<=0 || rect.top>=innerHeight) return;
    // A floating composer can cover only the bottom half of a line. A single
    // midpoint test would incorrectly score its glass pixels as message pixels.
    const occluded=[];let point=0;
    for(let y=rect.y+2;y<rect.y+rect.height-1;y+=2)for(let x=rect.x+1;x<rect.x+rect.width;x+=2){
      const front=document.elementFromPoint(x,y);
      if(front && !el.contains(front) && !front.contains(el))occluded.push(point);
      point++;
    }
    if(!point || occluded.length===point)return;
    const size=parseFloat(style.fontSize), large=size>=24 || (size>=18.67 && Number(style.fontWeight)>=700);
    samples.push({text:caption.slice(0,36),color:style.color,limit:typeof strict==='number'?strict:!strict && large?3:4.5,
      x:rect.x,y:rect.y,w:rect.width,h:rect.height,occluded});
  }
  let n;
  while(n=walker.nextNode()) {
    if(!n.textContent.trim()) continue;
    const el=n.parentElement;
    if(!el || el.closest('option,script,style,svg')) continue;
    const range=document.createRange();
    range.selectNodeContents(n);
    for(const rect of range.getClientRects()) add(el,rect,n.textContent.trim(),getComputedStyle(el));
  }
  for(const el of document.querySelectorAll('input[type=text],input:not([type]),textarea,select.wc-field')) {
    const rect=el.getBoundingClientRect(),style=getComputedStyle(el);
    const label=el.selectedOptions?.[0]?.textContent || el.value || el.placeholder;
    if(!label)continue;
    const pad=parseFloat(style.paddingLeft);
    const w=Math.min(rect.width-2*pad,Math.max(5,label.length*parseFloat(style.fontSize)));
    const textStyle=!el.value && el.placeholder?getComputedStyle(el,'::placeholder'):style;
    add(el,new DOMRect(rect.left+pad,rect.top+5,w,rect.height-10),label,textStyle);
  }
  return samples;
}
async function pixels(base64) {
  const img=new Image();
  img.src='data:image/png;base64,'+base64;
  await img.decode();
  const canvas=new OffscreenCanvas(img.width,img.height),ctx=canvas.getContext('2d');
  ctx.drawImage(img,0,0);
  return ctx.getImageData(0,0,img.width,img.height);
}
async function scoreText(png,samples) {
  const image=await pixels(png), scale=image.width/innerWidth;
  const linear=v=>(v/=255)<=.04045?v/12.92:((v+.055)/1.055)**2.4;
  const lum=(r,g,b)=>.2126*linear(r)+.7152*linear(g)+.0722*linear(b);
  let minimum=Infinity; const failures=[];
  for(const item of samples) {
    const [r,g,b,alpha=1]=item.color.match(/[\d.]+/g).map(Number);
    let worst=Infinity,point=0;const occluded=new Set(item.occluded||[]);
    for(let y=item.y+2;y<item.y+item.h-1;y+=2) for(let x=item.x+1;x<item.x+item.w;x+=2) {
      if(occluded.has(point++))continue;
      const ix=Math.floor(x*scale),iy=Math.floor(y*scale);
      if(ix<0||iy<0||ix>=image.width||iy>=image.height) continue;
      const i=4*(iy*image.width+ix), bg=lum(image.data[i],image.data[i+1],image.data[i+2]);
      const fg=lum(r*alpha+image.data[i]*(1-alpha),g*alpha+image.data[i+1]*(1-alpha),b*alpha+image.data[i+2]*(1-alpha));
      worst=Math.min(worst,(Math.max(bg,fg)+.05)/(Math.min(bg,fg)+.05));
    }
    if(worst<item.limit) failures.push({text:item.text,ink:item.color,ratio:+worst.toFixed(2),x:Math.round(item.x),y:Math.round(item.y)});
    minimum=Math.min(minimum,worst);
  }
  return {runs:samples.length,minimum:+minimum.toFixed(2),failures};
}
async function auditText(call,evaluate,capture,strict=false) {
  // CDP pointer replay may leave a selection range. Its system Highlight paint
  // is a different state/foreground from the normal computed text being audited.
  await evaluate('window.getSelection()?.removeAllRanges()');
  const samples=await evaluate('('+textSamples.toString()+')('+strict+')');
  await evaluate(`(()=>{const style=document.createElement('style');style.id='wc-audit';
    style.textContent='*,:is(input,textarea)::placeholder{-webkit-text-fill-color:transparent!important;text-shadow:none!important;caret-color:transparent!important}';
    document.head.append(style)})()`);
  try{
    // Backdrop-filter layers can retain the previous glyph texture for a frame.
    // Wait for the text-hidden state to paint before sampling the background.
    await evaluate('new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)))');
    await new Promise(resolve=>setTimeout(resolve,100));
    const {data}=await capture(call,evaluate);
    return await evaluate('(()=>{'+pixels.toString()+';return ('+scoreText.toString()+')('+JSON.stringify(data)+','+JSON.stringify(samples)+')})()');
  }finally{await evaluate('document.querySelector("#wc-audit").remove()');}
}
module.exports={auditText,pixels};
