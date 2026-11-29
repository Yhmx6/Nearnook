/* Procedural coastal ambience: no network, samples or sound at startup. */
(() => {
  let context,master,voices=[],level='off',quiet=false,epoch=0,queue=Promise.resolve(),lastPhase='',fades=0;
  const labels={off:'关闭',soft:'轻柔',immersive:'沉浸'};
  const blocked=()=>quiet||document.hidden||document.documentElement.classList.contains('desktop-minimized')||document.documentElement.classList.contains('desk-docked');
  function ramp(param,value,seconds=.6){const now=context.currentTime;if(param.cancelAndHoldAtTime)param.cancelAndHoldAtTime(now);else {const v=param.value;param.cancelScheduledValues(now);param.setValueAtTime(v,now);}param.linearRampToValueAtTime(value,now+seconds);}
  function create(){
    context=new (window.AudioContext||window.webkitAudioContext)();master=context.createGain();master.gain.value=0;master.connect(context.destination);
    const noise=context.createBuffer(1,context.sampleRate*3,context.sampleRate),samples=noise.getChannelData(0);let seed=73219;
    for(let i=0;i<samples.length;i++){seed^=seed<<13;seed^=seed>>>17;seed^=seed<<5;samples[i]=(seed>>>0)/2147483648-1;}
    for(const [phase,type,hz,pace] of [['dawn','highpass',900,.12],['day','lowpass',1150,.16],['dusk','lowpass',430,.075],['night','lowpass',240,.045]]){
      const source=context.createBufferSource(),filter=context.createBiquadFilter(),wave=context.createGain(),gain=context.createGain(),lfo=context.createOscillator(),depth=context.createGain();
      source.buffer=noise;source.loop=true;filter.type=type;filter.frequency.value=hz;filter.Q.value=.45;wave.gain.value=.32;gain.gain.value=0;lfo.frequency.value=pace;depth.gain.value=.23;
      source.connect(filter).connect(wave).connect(gain).connect(master);lfo.connect(depth).connect(wave.gain);source.start();lfo.start();
      const nodes=[source,filter,wave,gain,lfo,depth];
      if(phase==='dawn')for(const hz of [880,1320]){const bell=context.createOscillator(),soft=context.createGain();bell.frequency.value=hz;soft.gain.value=.007;bell.connect(soft).connect(gain);bell.start();nodes.push(bell,soft);}
      voices.push({phase,gain,nodes});
    }
  }
  function phase(){if(!context)return;const next=window.WhaleScenery?.phase||'day';if(next===lastPhase)return;lastPhase=next;fades++;for(const voice of voices)ramp(voice.gain.gain,voice.phase===next?1:0);}
  function paint(){for(const node of document.querySelectorAll('.coastal-controls')){for(const b of node.querySelectorAll('[data-audio-level]'))b.setAttribute('aria-pressed',String(b.dataset.audioLevel===level));node.querySelector('.coastal-status').textContent=level==='off'?'未开启':blocked()?'已暂停 · 随安静状态':'随海岸时段变化';}}
  function sync(){
    const ticket=++epoch;paint();if(!context)return;
    if(blocked()||level==='off'){master.gain.cancelScheduledValues(context.currentTime);master.gain.setValueAtTime(0,context.currentTime);}
    queue=queue.catch(()=>{}).then(async()=>{
      if(ticket!==epoch||!context)return;
      if(blocked()||level==='off'){await context.suspend();return;}
      await context.resume();if(ticket!==epoch||blocked()||level==='off')return;
      phase();ramp(master.gain,level==='soft'?.065:.14);
    }).catch(()=>{document.dispatchEvent(new CustomEvent('whale-audio-error',{detail:'潮音尚未开启，请再次点击音量选项。'}));});
  }
  async function choose(value){
    if(!Object.hasOwn(labels,value))return;level=value;
    if(level==='off'){
      ++epoch;const previous=context;context=null;lastPhase='';
      for(const v of voices)for(const n of v.nodes){try{n.stop?.();n.disconnect();}catch{}}voices=[];
      if(previous)await previous.close();paint();return;
    }
    try{if(!context)create();phase();sync();}catch{level='off';paint();document.dispatchEvent(new CustomEvent('whale-audio-error',{detail:'当前环境不支持潮音。'}));}
  }
  function mount(parent,before=null){
    const section=document.createElement('section');section.className='quick-section coastal-controls';section.setAttribute('aria-label','环境潮音');
    const heading=document.createElement('strong');heading.textContent='环境潮音';const strip=document.createElement('div');strip.className='audio-level-strip';strip.setAttribute('role','group');strip.setAttribute('aria-label','潮音音量');
    for(const [value,label]of Object.entries(labels)){const b=document.createElement('button');b.type='button';b.className='workbench-action bare-control';b.dataset.audioLevel=value;b.textContent=label;b.onclick=()=>choose(value);strip.append(b);}
    const status=document.createElement('small');status.className='coastal-status';section.append(heading,strip,status);parent.insertBefore(section,before);paint();
  }
  document.addEventListener('whale-coast-phase',()=>{phase();sync();});document.addEventListener('visibilitychange',sync);
  new MutationObserver(sync).observe(document.documentElement,{attributes:true,attributeFilter:['class']});
  window.addEventListener('pagehide',()=>choose('off'));
  window.WhaleCoastalAudio={mount,choose,setQuiet(value){quiet=!!value;sync();},get status(){return {level,phase:lastPhase,state:context?.state||'closed',blocked:blocked(),nodes:voices.reduce((n,v)=>n+v.nodes.length,0),crossfadeMs:600,fades,gain:master&&context?master.gain.value:0};}};
})();
