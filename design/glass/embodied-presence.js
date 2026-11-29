/* Speech engines report confirmed UTF-16 boundaries; delivery never uses elapsed time. */
(() => {
  class ISpeechSynthesizer {cancel(){} speak(){throw Error('未配置朗读引擎');}}
  class WebSpeechSynthesizer extends ISpeechSynthesizer {
    speak(text,boundary,done,error){
      const synth=window.speechSynthesis,voices=synth?.getVoices()||[];
      const voice=voices.find(v=>v.localService&&/^zh/i.test(v.lang))||voices.find(v=>v.localService);
      if(!voice)throw Error('当前没有可用的本机语音，请在系统中安装语音后重试。');
      const u=new SpeechSynthesisUtterance(text);this.utterance=u;u.voice=voice;u.lang=voice.lang;u.rate=.94;u.volume=.85;
      u.onboundary=e=>boundary(e.charIndex);u.onend=done;u.onerror=e=>error(e.error);synth.speak(u);
    }
    cancel(){if(this.utterance){this.utterance.onend=this.utterance.onboundary=this.utterance.onerror=null;this.utterance=null;}window.speechSynthesis?.cancel();}
  }
  class DeterministicSpeechSynthesizer extends ISpeechSynthesizer {
    speak(text,boundary,done){this.text=text;this.boundary=boundary;this.done=done;this.offset=0;}
    advance(count){if(!this.done)return;this.offset=Math.min(this.text.length,this.offset+count);this.boundary(this.offset);if(this.offset===this.text.length){const done=this.done;this.done=null;done();}}
    cancel(){this.done=null;this.boundary=null;}
  }
  const driver=window.whaleSpeechTestDriver==='deterministic'?new DeterministicSpeechSynthesizer():new WebSpeechSynthesizer();
  const root=document.documentElement,seen=new Set(),receipts=new Map(),outbox=new Map();let bridge,active=null,pendingAuto=null,enabled=false,model={quiet:false,busy:false,recalling:false,thought:'',mood:5,live:true},listeningUntil=0,timer,lastStopMs=0,lastOffset=0,messages=[];
  function boundary(text,n){n=Math.max(0,Math.min(text.length,n));if(n>0&&n<text.length&&/[\uD800-\uDBFF]/.test(text[n-1])&&/[\uDC00-\uDFFF]/.test(text[n]))n--;return n;}
  const blocked=()=>model.quiet||!model.live||model.busy||document.hidden||root.classList.contains('desktop-minimized')||root.classList.contains('desk-docked');
  function postReceipt(run,state){const payload={action:'speechReceipt',runId:run.runId,messageId:run.id,length:String(run.offset),state};if(state!=='progress')outbox.set(run.id,payload);bridge.post(payload);}
  function stop(reason='interrupted'){
    pendingAuto=null;if(reason==='send')listeningUntil=0;
    const began=performance.now(),run=active;if(!run)return;
    active=null;clearTimeout(run.timeout);driver.cancel();lastStopMs=performance.now()-began;lastOffset=run.offset;
    if(run.started)postReceipt(run,'interrupted');else run.cancelled=true;
    receipts.set(run.id,{length:run.offset,state:'interrupted',pending:true});paint();decorate();
  }
  function speak(message){
    stop();if(blocked()){bridge.toast('当前状态下保持安静。');return;}
    const run={id:message.id,text:message.text,runId:crypto.randomUUID(),offset:0,started:false};active=run;
    document.querySelector('[data-msg-id="'+message.id+'"]')?.scrollIntoView({block:'center',behavior:matchMedia('(prefers-reduced-motion: reduce)').matches||root.dataset.motion==='reduced'?'instant':'smooth'});
    bridge.post({action:'speechStart',runId:run.runId,messageId:run.id,text:run.text});paint();decorate();
    // If the host never accepts the run, never make sound or claim delivery.
    run.timeout=setTimeout(()=>{if(active===run&&!run.started){stop();bridge.toast('朗读未能开始，请稍后重试。');}},5000);
  }
  function receipt(data){
    const run=active;
    if(!data.ok){if(run?.runId===data.runId)stop();const r=receipts.get(data.id)||{length:0,state:'interrupted'};receipts.set(data.id,{...r,pending:false,failed:true});decorate();bridge.toast(data.text);return;}
    const pending=outbox.get(data.id);
    if(pending?.runId===data.runId && data.requestState==='progress'){paint();decorate();return;}
    const failed=pending?.runId===data.runId && data.action!=='speechStart' && (data.length<+pending.length || data.state!==pending.state);
    if(pending?.runId===data.runId && data.action!=='speechStart' && !failed)outbox.delete(data.id);
    receipts.set(data.id,{length:data.length,state:data.state,pending:false,failed});
    if(data.action==='speechStart'){
      if(!run||run.runId!==data.runId){bridge.post({action:'speechReceipt',runId:data.runId,messageId:data.id,length:'0',state:'interrupted'});return;}
      if(run.started)return;
      clearTimeout(run.timeout);run.started=true;
      try{driver.speak(run.text,n=>{
        if(active!==run)return;const offset=boundary(run.text,n);if(offset<=run.offset)return;run.offset=offset;
        postReceipt(run,'progress');root.style.setProperty('--speech-beat',String(.45+(offset%3)*.23));paint();decorate();
      },()=>{
        if(active!==run)return;run.offset=run.text.length;active=null;postReceipt(run,'completed');receipts.set(run.id,{length:run.offset,state:'completed',pending:true});paint();decorate();
      },()=>{if(active===run){stop();bridge.toast('语音已停止，保留最后确认的已读位置。');}});}catch(e){stop();bridge.toast(e.message);}
    }
    paint();decorate();
  }
  function state(){return model.quiet?'quiet':performance.now()<listeningUntil?'listening':active?.started?'speaking':model.recalling?'recalling':model.busy?'thinking':'idle';}
  function paint(){
    const presence=state(),mood=parseFloat(model.mood)||5,warmth=mood>=7?'warm':mood<=3?'mist':'sea';root.dataset.presence=presence;root.dataset.presenceMood=warmth;
    const text={idle:'在这里',listening:'倾听中',recalling:'回想中',thinking:'思考中',speaking:'轻读中',quiet:'安静陪伴'}[presence];
    for(const el of document.querySelectorAll('#railAvatarBtn,.header-avatar,#chatPresenceBar')){el.dataset.presence=presence;el.dataset.presenceMood=warmth;}
    const label=document.querySelector('#embodiedPresenceLabel');if(label){label.textContent=text;label.dataset.presence=presence;}
    for(const b of document.querySelectorAll('[data-voice-toggle]')){b.setAttribute('aria-pressed',String(enabled));b.textContent='语音轻读 · '+(enabled?'开启':'关闭');}
    for(const b of document.querySelectorAll('[data-stop-speech]'))b.hidden=!active;
  }
  function decorate(list=messages){
    messages=list;
    for(const row of document.querySelectorAll('#messageList .msg-row.bot:not(.typing-row)')){
      const m=messages.find(m=>m.id===row.dataset.msgId);if(!m)continue;
      row.dataset.presence=active?.id===m.id?'speaking':'idle';const tools=row.querySelector('.bubble-tools');if(!tools)continue;
      let button=tools.querySelector('[data-read-message]');if(!button){button=document.createElement('button');button.type='button';button.className='workbench-action bare-control';button.dataset.readMessage=m.id;tools.append(button);}
      button.textContent=active?.id===m.id?'停止':'朗读';button.onclick=()=>active?.id===m.id?stop():speak(m);button.disabled=!active&&(blocked()||!m.text.trim());
      const r=receipts.get(m.id)||{length:m.spokenLength||0,state:m.speechState};let status=row.querySelector('.speech-delivery');
      if(!r.state&&!active){status?.remove();continue;}
      if(!r.state&&active?.id!==m.id)continue;
      if(!status){status=document.createElement('small');status.className='speech-delivery';row.querySelector('.msg-content-col').append(status);}
      const n=active?.id===m.id?active.offset:r.length;status.dataset.spokenLength=String(n);status.dataset.speechState=active?.id===m.id?'speaking':r.state;
      status.textContent=active?.id===m.id?'轻读 · '+n+' / '+m.text.length:r.state==='completed'?'已轻读全文':(n?'已读到「'+m.text.slice(Math.max(0,n-12),n)+'」':'尚无已读字界')+' · 插话已停播';
      if(r.pending&&active?.id!==m.id)status.textContent+=' · 回执保存中';
      if(r.failed)status.textContent+=' · 回执未保存';
      let retry=tools.querySelector('[data-retry-speech]');
      if(r.failed&&outbox.has(m.id)){
        if(!retry){retry=document.createElement('button');retry.type='button';retry.className='workbench-action bare-control';retry.dataset.retrySpeech='';retry.textContent='重试回执';tools.append(retry);}
        retry.onclick=()=>{receipts.set(m.id,{...r,pending:true,failed:false});bridge.post(outbox.get(m.id));decorate();};
      }else retry?.remove();
      status.title='已确认 '+n+' / '+m.text.length+' 字符；正文保持完整';
    }
  }
  function update(next){Object.assign(model,next);window.WhaleCoastalAudio?.setQuiet(model.quiet);if(blocked()&&active)stop();if(pendingAuto&&!blocked()&&performance.now()>=listeningUntil){const next=pendingAuto;pendingAuto=null;speak(next);}paint();decorate();}
  function setEnabled(value){enabled=!!value;if(!enabled)stop();paint();}
  function quick(parent){
    const section=document.createElement('section');section.className='quick-section';const title=document.createElement('strong');title.textContent='声息';
    const group=document.createElement('div');group.className='quick-actions';
    const toggle=document.createElement('button');toggle.type='button';toggle.className='workbench-action bare-control';toggle.dataset.voiceToggle='';toggle.onclick=()=>setEnabled(!enabled);
    const end=document.createElement('button');end.type='button';end.className='workbench-action bare-control';end.dataset.stopSpeech='';end.textContent='停止朗读';end.onclick=()=>stop();group.append(toggle,end);section.append(title,group);parent.append(section);window.WhaleCoastalAudio.mount(parent);paint();
  }
  function init(api){
    window.speechSynthesis?.getVoices();
    bridge=api;const label=document.createElement('span');label.id='embodiedPresenceLabel';label.className='presence-caption';label.setAttribute('role','status');document.querySelector('#chatPresenceBar>span').append(label);
    const waves=document.createElement('span');waves.className='presence-waves';waves.setAttribute('aria-hidden','true');for(let i=0;i<3;i++)waves.append(document.createElement('i'));document.querySelector('#railAvatarBtn').append(waves);
    window.WhaleCoastalAudio.mount(document.querySelector('#wallpaperDialog .dialog-foreground'),document.querySelector('#glassAdjustments'));
    for(const type of ['input','compositionstart'])document.addEventListener(type,e=>{if(e.target.id!=='draftInput')return;stop();listeningUntil=performance.now()+2200;clearTimeout(timer);timer=setTimeout(paint,2250);paint();},true);
    document.querySelector('#sendBtn').addEventListener('pointerdown',()=>stop('send'),true);document.querySelector('#sendBtn').addEventListener('click',()=>stop('send'),true);
    const changed=()=>{if(blocked())stop();paint();decorate();};new MutationObserver(changed).observe(root,{attributes:true,attributeFilter:['class']});document.addEventListener('visibilitychange',changed);
    window.addEventListener('pagehide',()=>stop());document.addEventListener('whale-audio-error',e=>bridge.toast(e.detail));paint();
  }
  window.WhaleEmbodied={setEnabled,init,update,quick,decorate,receipt,stop,speak,history(list,initial){let candidate;for(const m of list){if(!initial&&!seen.has(m.id)&&m.sender==='bot')candidate=m;seen.add(m.id);}messages=list;if(candidate&&enabled&&!model.quiet&&model.live){pendingAuto=candidate;if(!blocked()&&performance.now()>=listeningUntil){pendingAuto=null;speak(candidate);}}},get status(){return {state:state(),enabled,active:active?.id||null,offset:active?.offset??lastOffset,stopMs:lastStopMs,driver:driver.constructor.name};}};
  if(driver instanceof DeterministicSpeechSynthesizer)window.WhaleEmbodied.testAdvance=n=>driver.advance(n);
})();
