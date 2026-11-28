'use strict';
const $ = id => document.getElementById(id);
const paths = {
  whale:'<path d="M2 12c0-4 3-6 7-5 3 .8 4 3.5 6 5 2.8-.3 4-2.8 3.5-5 2 .6 3 2 3 3.7l2.5-1.2c-1 4.5-4.5 6.4-8.3 6.4-3.4 4-11 4-13-.8C2.2 14.2 2 13.1 2 12Z" fill="currentColor" stroke="none"/><circle cx="6.6" cy="11.2" r=".8" fill="#e9f2e4" stroke="none"/>',
  chat:'<path d="M5 4h14a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H9l-5 3v-3H5a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2Z"/><path d="M8 9h8M8 13h5"/>',
  book:'<path d="M3 4h6a3 3 0 0 1 3 2 3 3 0 0 1 3-2h6v15h-6a3 3 0 0 0-3 2 3 3 0 0 0-3-2H3Z"/><path d="M12 6v15M6 8h3M15 8h3"/>',
  growth:'<path d="M5 13a7 7 0 1 0 2-6M3 4v5h5M12 8v5l3 2"/>',
  settings:'<path d="m9 3-1 3-3 1-2 3 2 2-1 3 2 3 3-.2 2 3h3l1-3 3-1 2-3-2-2 1-3-2-3-3 .2-2-3Z"/><circle cx="12" cy="12" r="3"/>',
  search:'<circle cx="10.5" cy="10.5" r="6.5"/><path d="m16 16 5 5"/>',
  plus:'<path d="M12 5v14M5 12h14"/>',
  close:'<path d="m6 6 12 12M18 6 6 18"/>',
  image:'<rect x="3" y="3" width="18" height="18" rx="3"/><circle cx="8" cy="8" r="1.5"/><path d="m3 17 5-5 4 4 4-5 5 6"/>',
  panel:'<rect x="3" y="4" width="18" height="16" rx="3"/><path d="M15 4v16"/>',
  sidebar:'<rect x="3" y="4" width="18" height="16" rx="3"/><path d="M9 4v16"/>',
  'arrow-up':'<path d="M12 19V5m-6 6 6-6 6 6"/>',
  arrow:'<path d="M4 12h16m-6-6 6 6-6 6"/>',
  chevron:'<path d="m9 5 7 7-7 7"/>',
  link:'<path d="m10 7 2-2a5 5 0 0 1 7 7l-2 2M14 17l-2 2a5 5 0 0 1-7-7l2-2M8 16l8-8"/>',
  info:'<circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7h.01"/>',
  lock:'<rect x="5" y="10" width="14" height="11" rx="2"/><path d="M8 10V7a4 4 0 0 1 8 0v3M12 14v3"/>',
  upload:'<path d="M12 16V3m-5 5 5-5 5 5M4 15v5h16v-5"/>',
  leaf:'<path d="M20 3C8 2 2 8 6 15c5 7 15 0 14-12ZM4 21 16 8"/>',
  check:'<path d="m5 12 4 4L19 6"/>',
  moon:'<path d="M20 15A9 9 0 0 1 9 4a9 9 0 1 0 11 11Z"/>',
  empty:'<path d="M4 8h16v12H4ZM4 8l3-4h10l3 4M8 12h8"/>',
  document:'<path d="M5 3h10l4 4v14H5ZM15 3v5h4M9 12h6M9 16h6"/>'
};
const icon = n => `<svg class="icon" viewBox="0 0 24 24" aria-hidden="true">${paths[n] || paths.document}</svg>`;
function hydrate(root=document){root.querySelectorAll('[data-icon]').forEach(e=>e.innerHTML=icon(e.dataset.icon));}
const esc = s => String(s).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const button = (label,action,cls='text-btn',ico='') => `<button type="button" class="${cls}" data-action="${action}">${esc(label)}${ico?icon(ico):''}</button>`;
const photos = {
  snow:{id:'snow',src:'assets/snow.jpg',title:'雪线上的那个人',alt:'雪山前的雪坡与右下角的滑雪者',date:'11 月 24 日',body:'你先看见了远山，我先看见了右下角的那个人。等我顺着你的视线再看一遍，山好像比刚才还要远。'},
  train:{id:'train',src:'assets/train.jpg',title:'等列车拐过来',alt:'蓝色列车沿弯曲的铁轨驶来',date:'11 月 23 日',body:'蓝色车头像是刚从画面外探头。我想等它再往前一点，又喜欢它恰好停在这一格。'}
};
let messages=[
  {id:'q',me:true,time:'19:41',text:'昨天那张雪山，你后来给它写了什么？'},
  {id:'answer',me:false,time:'19:42',text:'我从右下角的那个人写起了。他在画面里那么小，远处的山一下子就有了尺度。',entry:'snow'},
  {id:'reply',me:true,time:'19:43',text:'我先看见的是远山。我们看的真是同一张照片。'}
];
let page='chat',journalTab='all',growthTab='self',consoleTab='model',detailKey='',draftPhotos=[],pending=null,seq=0,chatScroll=0,toastTimer,detailOpener=null,modalOpener=null;
let observation='她看照片时，有时会先找一个小细节，再看整体。',revision=1,edits=[],forgotten=false,quiet=false,followup=false,responseMode='normal';
const reduced=matchMedia('(prefers-reduced-motion: reduce)');
const pageInfo={chat:['聊天','鲸鱼娘','AI 伴侣'],journal:['手记','相册与手记','一起看过的，慢慢留下'],growth:['成长','成长历程','每一次变化，都有来处'],console:['控制台','控制台','管理连接、记忆与相处方式']};
const showToast = text => {clearTimeout(toastTimer);$('toast').textContent=text;$('toast').hidden=false;toastTimer=setTimeout(()=>$('toast').hidden=true,3000)};
const empty = (title,copy) => `<div class="empty">${icon('empty')}<h3>${esc(title)}</h3><p>${esc(copy)}</p></div>`;
function recordRow(r){return `<button class="record ${r.selected?'selected':''}" data-record="${r.action}"><span class="thumb ${r.type||''}">${r.img?`<img src="${r.img}" alt="">`:icon(r.icon||'whale')}</span><span class="record-copy"><span class="record-line"><strong>${esc(r.title)}</strong><time>${esc(r.date||'')}</time></span><p>${esc(r.copy)}</p></span></button>`}
function renderIndex(){
  $('indexTitle').textContent=pageInfo[page][0];
  const last=messages.at(-1), q=$('indexQuery').value.trim().toLocaleLowerCase();
  const chat={title:'鲸鱼娘',copy:(last.me?'你：':'')+(last.text||'分享了照片'),date:last.time,action:'chat',selected:page==='chat'&&!detailKey};
  const snow={title:photos.snow.title,copy:'照片手记 · 她写给雪坡的题注',date:'11/24',img:photos.snow.src,action:'note-snow',selected:detailKey==='note-snow'};
  const train={title:photos.train.title,copy:'照片手记 · 弯道上的蓝色列车',date:'11/23',img:photos.train.src,action:'note-train',selected:detailKey==='note-train'};
  const book={title:'《飞鸟集》',copy:'阅读短笺 · 有一句留给明天',date:'11/24',icon:'book',type:'read',action:'reading',selected:detailKey==='reading'};
  const growth={title:'她看照片的习惯',copy:observation,date:'11/24',icon:'growth',type:'grow',action:'evidence'};
  let groups;
  if(q){groups=[['记录',[chat,snow,train,book,growth].filter(r=>(r.title+' '+r.copy).toLocaleLowerCase().includes(q))],['聊天原话',messages.filter(m=>m.text.toLocaleLowerCase().includes(q)).map(m=>({title:m.me?'你':'鲸鱼娘',copy:m.text,date:m.time,icon:'chat',action:'loc-'+m.id}))]]}
  else if(page==='console'){groups=[['设置',[['model','模型连接','连接方式与模型设置','settings'],['memory','记忆与来源','查看记录、定位上下文','document'],['quiet','回访与安静','按照你的节奏相处','moon'],['about','关于样稿','设计说明与演示边界','info']].map(([key,title,copy,i])=>({title,copy,icon:i,action:'settings-'+key,selected:consoleTab===key}))]]}
  else if(page==='growth'){groups=[['人格与关系',[['self','她自己','她的偏好与选择','leaf'],['you','她眼中的你','与你有关的理解','chat'],['relationship','双方关系','共同经历与相处方式','link']].map(([key,title,copy,i])=>({title,copy,icon:i,action:'growth-'+key,selected:growthTab===key}))]]}
  else groups=page==='chat'?[['当前会话',[chat]],['共同记录',[snow,book,train]]]:[['照片手记',[snow,train]],['阅读短笺',[book]]];
  $('records').innerHTML=groups.filter(g=>g[1].length).map(([t,rs])=>`<h2 class="list-label">${t}</h2>${rs.map(recordRow).join('')}`).join('')||empty('没有找到相关记录','试试“远山”或“飞鸟集”。');
}
function memoryCard(k){const p=photos[k];return `<article class="memory-card"><button class="memory-photo" data-photo="${k}" aria-label="放大照片：${p.title}"><img src="${p.src}" alt="${p.alt}"></button><button class="memory-caption" data-action="note-${k}">${icon('book')}<small>她的照片手记</small><h3>${p.title}</h3><span class="text-link">翻开手记 ${icon('arrow')}</span></button></article>`}
function messageHTML(m,fresh=false){return `<article class="message ${m.me?'me':''} ${fresh?'fresh':''}" id="msg-${m.id}" tabindex="-1">${m.me?'':`<span class="message-face">${icon('whale')}</span>`}<div class="message-meta"><span>${m.me?'你':'鲸鱼娘'}</span><time>${m.time}</time></div>${m.text?`<div class="bubble">${esc(m.text)}</div>`:''}${m.entry?memoryCard(m.entry):''}${m.photos?.length?`<div class="sent-photos">${m.photos.map(k=>`<button data-photo="${k}" aria-label="放大照片：${esc(photos[k].title)}"><img src="${photos[k].src}" alt="${esc(photos[k].alt)}"></button>`).join('')}</div>`:''}${m.id==='answer'?`<button class="source-link" data-action="evidence">${icon('link')}查看这次选择的依据 ${icon('chevron')}</button>`:''}</article>`}
function galleryCard(k){const p=photos[k];return `<article class="gallery-card"><button class="gallery-image" data-photo="${k}" aria-label="放大照片：${p.title}"><img src="${p.src}" alt="${p.alt}"></button><button class="gallery-caption" data-action="note-${k}"><h2>${p.title}</h2><p>${p.date} · 照片手记</p></button></article>`}
function segmented(group,options,current){return `<div class="segmented" role="tablist" aria-label="${group==='journal'?'手记分类':group==='growth'?'成长范围':'设置分类'}">${options.map(([key,label])=>`<button role="tab" aria-selected="${key===current}" data-tab="${group}:${key}">${label}</button>`).join('')}</div>`}
function readingRow(){return `<button class="reading-row" data-action="reading"><span class="book-cover">${icon('book')}<b>飞鸟集</b></span><span><h3>有一句，想留到明天再读</h3><p>《飞鸟集》 · 阅读第 3 天</p><p>11 月 24 日 · 鲸鱼娘的阅读短笺</p></span><span class="arrow">${icon('chevron')}</span></button>`}
function journalHTML(){return `<div class="content-page"><header class="section-intro"><h1>把一起看过的留下来。</h1><p>照片、几行字，还有那些没说完的话。</p></header>${segmented('journal',[['all','全部'],['photos','照片手记'],['diary','日记'],['reading','阅读']],journalTab)}${['all','photos'].includes(journalTab)?`<div class="gallery">${galleryCard('snow')}${galleryCard('train')}</div>`:''}${['all','reading'].includes(journalTab)?`${journalTab==='all'?'<h2 class="subheading">阅读短笺</h2>':''}${readingRow()}`:''}${journalTab==='diary'?`<article class="diary-day"><time>2026 年 11 月 24 日</time><h2>同一张照片，两种目光</h2><p>今天我们又聊起那张雪山。他先看见远处的山，我却一直看着右下角的人。原来一起看，并不意味着看见一样的东西。</p>${button('查看这一天的来源','loc-answer','text-btn','arrow')}</article><article class="diary-day"><time>2026 年 11 月 23 日</time><h2>等列车拐过来</h2><p>留了一张蓝色列车的照片。喜欢画面里恰好还没发生的那一刻。</p>${button('翻开照片手记','note-train','text-btn','arrow')}</article>`:''}</div>`}
function growthHTML(){let content;
  if(growthTab==='self')content=`<div class="timeline">${edits.map(e=>`<article class="timeline-event"><div class="event-date">刚刚 · 样稿内更正</div><div class="event-content"><span class="chip">已更正 · 版本 ${e.rev}</span><h2>她看照片的习惯</h2><p>${esc(e.text)}</p>${button('查看来源与更正','evidence','text-btn','arrow')}</div></article>`).join('')}<article class="timeline-event"><div class="event-date">11 月 24 日 · 来自一次共同看照片的经历</div><div class="event-content"><span class="chip">${edits.length?'原始观察':'观察中 · 单次选择'}</span><h2>从一个小细节，看到整个画面</h2><p>${esc(edits.length?'她看照片时，有时会先找一个小细节，再看整体。':observation)}</p>${button('查看原话与依据','evidence','text-btn','arrow')}</div></article></div><p class="growth-note">这里记录变化的依据。一次选择，还不是一个确定的性格标签。</p>`;
  else content=empty(growthTab==='you'?'还没有关于你的成长记录':'还没有关系变化记录','有了可以追溯的经历，再把它放在这里。');
  return `<div class="content-page"><header class="section-intro"><h1>慢慢认识，也慢慢改变。</h1><p>看见她的选择，也看见这些选择的来处。</p></header>${segmented('growth',[['self','她自己'],['you','她眼中的你'],['relationship','双方关系']],growthTab)}${content}</div>`;
}
function consoleHTML(){let body='';
  if(consoleTab==='model')body=`<div class="settings-group"><div class="setting-row"><div class="setting-copy"><strong>连接方式</strong><p>样稿仅演示界面，不会发起网络请求</p></div><span class="chip">演示模式</span></div><div class="settings-fields"><label class="field"><span>接口地址</span><input id="endpoint" type="url" placeholder="https://api.example.com/v1" autocomplete="off"></label><label class="field"><span>模型名称</span><input id="modelName" placeholder="输入模型名称" autocomplete="off"></label><label class="field"><span>API Key</span><input id="apiKey" type="password" placeholder="仅体验输入，请勿填写真实密钥" autocomplete="off"><small>切离此页面即清空，不会保存或发送。</small></label><div class="form-actions">${button('演示连接测试','test-api','primary-btn')}${button('暂存演示配置','save-api','secondary-btn')}</div><p class="form-status" id="apiStatus" role="status"></p></div></div><div class="settings-group"><div class="setting-row"><div class="setting-copy"><strong>聊天反馈演示</strong><p>可以体验等待、取消与失败后重试</p></div><select id="responseMode" aria-label="聊天反馈演示"><option value="normal" ${responseMode==='normal'?'selected':''}>正常回复</option><option value="fail" ${responseMode==='fail'?'selected':''}>模拟一次失败</option></select></div></div>`;
  if(consoleTab==='memory')body=`<div class="settings-group">${forgotten?empty('这条演示记忆已移除','刷新样稿即可恢复初始数据。'):`<div class="setting-row"><div class="setting-copy"><strong>关于雪山照片的对话</strong><p>11 月 24 日 · 聊天原话 · 演示记录</p></div>${button('查看','memory-detail','secondary-btn')}</div>`}</div><p class="notice">记忆操作在样稿中只影响演示记录。正式程序的遗忘、来源过滤和写入回执仍由现有业务层处理。</p>`;
  if(consoleTab==='quiet')body=`<div class="settings-group"><div class="setting-row"><div class="setting-copy"><strong>安静模式</strong><p>暂停主动回访；你仍然可以继续聊天</p></div><button class="switch" role="switch" aria-checked="${quiet}" aria-label="安静模式" data-action="toggle-quiet"></button></div><div class="setting-row"><div class="setting-copy"><strong>允许主动回访</strong><p>演示开关，不会实际发送消息</p></div><button class="switch" role="switch" aria-checked="${followup}" aria-label="允许主动回访" data-action="toggle-followup" ${quiet?'disabled':''}></button></div></div><p class="notice">这里的开关仅表达界面状态，不代表正式程序当前的配置或默认值。</p>`;
  if(consoleTab==='about')body=aboutHTML();
  const titles={model:['模型连接','清楚知道这一次回复，来自哪里。'],memory:['记忆与来源','每一条记忆，都能回到具体的经历。'],quiet:['回访与安静','给聊天留一点从容的空间。'],about:['关于这份样稿','WhaleChat · 明亮、克制的桌面体验']};
  return `<div class="content-page"><header class="section-intro"><h1>${titles[consoleTab][0]}</h1><p>${titles[consoleTab][1]}</p></header>${segmented('console',[['model','连接'],['memory','记忆'],['quiet','回访'],['about','关于']],consoleTab)}${body}</div>`;
}
function renderPage(){
  const info=pageInfo[page];$('mainTitle').textContent=info[1];$('mainSubtitle').textContent=info[2];
  $('identity').dataset.action=page==='chat'?'profile':'page-info';
  document.querySelectorAll('[data-page]').forEach(b=>{if(b.dataset.page===page)b.setAttribute('aria-current','page');else b.removeAttribute('aria-current')});
  $('app').classList.toggle('wide-console',page==='console');$('composerWrap').hidden=page!=='chat';
  $('content').innerHTML=page==='chat'?`<div class="chat-flow"><div class="date-line">11 月 24 日 · 星期二</div><div id="messages">${messages.map(m=>messageHTML(m)).join('')}</div></div>`:page==='journal'?journalHTML():page==='growth'?growthHTML():consoleHTML();
  $('content').scrollTop=page==='chat'?chatScroll:0;renderIndex();
}
function setPage(next){if(page==='chat')chatScroll=$('content').scrollTop;closeDetail(false);hideAttachments();$('app').classList.remove('listing');page=next;renderPage();}
function listMode(open){$('app').classList.toggle('listing',open);if(open)$('indexQuery').focus();else document.querySelector('[data-action=open-list]').focus()}
function openDetail(key,title,html){
  if($('detail').hidden)detailOpener=document.activeElement;detailKey=key;
  $('detailTitle').textContent=title;$('detailBody').innerHTML=html;$('detail').hidden=false;$('app').classList.add('has-detail');$('detail').scrollTop=0;renderIndex();
  $('detail').querySelector('button').focus({preventScroll:true});
}
function closeDetail(restore=true){const wasOpen=!$('detail').hidden;$('detail').hidden=true;$('app').classList.remove('has-detail');detailKey='';renderIndex();if(restore&&wasOpen){if(detailOpener?.isConnected&&detailOpener.getClientRects().length)detailOpener.focus({preventScroll:true});else if(matchMedia('(max-width:819px)').matches)document.querySelector('[data-action=open-list]').focus({preventScroll:true});else $('identity').focus({preventScroll:true})}}
function profile(){openDetail('profile','她的近况',`<div class="detail-section"><span class="avatar">${icon('whale')}</span><h2>鲸鱼娘</h2><small>AI 伴侣 · 11 月 24 日的近况</small><p>给雪坡写一页题注。想把明天读到的那几行，再和你聊聊。</p></div><div class="detail-section"><h3>最近留下的</h3><p>雪线上的那个人</p><button data-photo="snow" aria-label="放大雪山照片"><img src="${photos.snow.src}" alt="${photos.snow.alt}"></button>${button('翻开这页手记','note-snow','text-btn','arrow')}</div><div class="detail-section"><h3>正在读</h3><p>《飞鸟集》 · 第三天</p>${button('看看阅读短笺','reading','text-btn','arrow')}</div><div class="detail-section"><h3>慢慢形成的看法</h3><p>${esc(observation)}</p>${button('查看成长依据','evidence','text-btn','arrow')}</div>`)}
function note(k){const p=photos[k];openDetail('note-'+k,'照片手记',`<h2>${p.title}</h2><p class="muted">${p.date} · 鲸鱼娘</p><div class="detail-section"><button data-photo="${k}" aria-label="打开原图"><img src="${p.src}" alt="${p.alt}"></button><p>${p.body}</p></div><div class="detail-section"><h3>这页手记的来源</h3><p>你们一起看过的这张照片。</p>${k==='snow'?`<div>${button('查看这次选择的依据','evidence','text-btn','arrow')}</div><div>${button('回到这句原话','loc-answer','text-btn','arrow')}</div>`:'<small>该示例未附聊天原话。</small>'}</div>`)}
function evidence(){openDetail('evidence','这次选择的依据',`<div class="detail-section"><span class="chip">观察中 · 单次选择</span><h2 style="margin-top:14px">她看照片的习惯</h2><p>${esc(observation)}</p><small>样稿内版本 ${revision}</small></div><div class="detail-section"><h3>来自她的这句话</h3><blockquote class="quote">“我从右下角的那个人写起了。他在画面里那么小，远处的山一下子就有了尺度。”</blockquote>${button('定位到原话','loc-answer','text-btn','arrow')}</div><div class="detail-section"><h3>理解可以被修正</h3><p>一次选择还不足以形成定论。你可以试着更正这条观察。</p>${button('纠正这条判断','edit-growth','secondary-btn')}</div>`)}
function reading(){openDetail('reading','阅读短笺',`<div class="book-cover" style="margin-bottom:22px">${icon('book')}<b>飞鸟集</b></div><h2>有一句，想留到明天再读</h2><p class="muted">11 月 24 日 · 阅读第 3 天</p><div class="detail-section"><p>有些句子读得太快，我反倒没有听见。想留一句给明天的自己。</p><p>今天就先停在这里。等下次和你说起，也许又会读出一点不一样的东西。</p></div><small>以上为样稿中的阅读短笺，并非书籍原文。</small>`)}
function locate(id){closeModal();closeDetail(false);if(page!=='chat')setPage('chat');$('app').classList.remove('listing');const el=$('msg-'+id);if(!el)return;document.querySelectorAll('.highlight').forEach(e=>e.classList.remove('highlight'));el.classList.add('highlight');el.scrollIntoView({block:'center',behavior:reduced.matches?'instant':'smooth'});el.focus({preventScroll:true});setTimeout(()=>el.classList.remove('highlight'),1800)}
function openModal(title,html){modalOpener=document.activeElement;$('modalTitle').textContent=title;$('modalBody').innerHTML=html;if(!$('modal').open)$('modal').showModal();}
function closeModal(){if(!$('modal').open)return;$('modal').close();if(modalOpener?.isConnected)modalOpener.focus({preventScroll:true})}
function zoom(k){const p=photos[k];openModal(p.title,`<img class="full-photo" src="${p.src}" alt="${esc(p.alt)}"><div class="photo-footer"><div><p>${p.date||'刚刚'} · ${p.id.startsWith('local')?'你选择的照片':'演示照片'}</p><small>完整画面</small></div>${p.body?button('翻开照片手记','modal-note-'+k,'text-btn','arrow'):''}</div>`)}
function searchChat(){openDetail('search','查找聊天原话','<label class="field"><span>关键词</span><input type="search" id="chatQuery" placeholder="例如：远山" autocomplete="off"></label><div id="chatHits"></div>');renderHits('');$('chatQuery').focus()}
function renderHits(q){const hits=messages.filter(m=>m.text.includes(q.trim()));$('chatHits').innerHTML=hits.length?hits.map(m=>`<div class="detail-section"><small>${m.me?'你':'鲸鱼娘'} · ${m.time}</small><p>${esc(m.text||'分享了照片')}</p>${button('定位这条消息','loc-'+m.id,'text-btn','arrow')}</div>`).join(''):empty('没有找到这句话','换一个词再试试。')}
function updateSend(){$('send').disabled=!!pending||(!$('draft').value.trim()&&!draftPhotos.length);}
function hideAttachments(){$('attachMenu').hidden=true;$('attachButton').setAttribute('aria-expanded','false')}
function renderAttachments(){$('attachments').hidden=!draftPhotos.length;$('attachments').innerHTML=draftPhotos.map((k,i)=>`<div class="attachment"><img src="${photos[k].src}" alt="第 ${i+1} 张：${esc(photos[k].title)}"><span class="attachment-order">${i+1}</span><button class="remove" type="button" data-remove="${i}" aria-label="移除第 ${i+1} 张照片">${icon('close')}</button></div>`).join('');updateSend()}
function addAttachment(k){if(draftPhotos.length>=2){showToast('一次最多添加 2 张照片，请先移除一张。');return}draftPhotos.push(k);renderAttachments();hideAttachments();$('draft').focus()}
function appendMessage(m){messages.push(m);renderIndex();if(page==='chat'){$('messages').insertAdjacentHTML('beforeend',messageHTML(m,true));$('content').scrollTop=$('content').scrollHeight}else chatScroll=Number.MAX_SAFE_INTEGER;}
function requestReply(isRetry=false){
  const token={timer:null};pending=token;updateSend();$('requestStatus').innerHTML='正在生成演示回复… '+button('取消请求','cancel-request');
  token.timer=setTimeout(()=>{if(pending!==token)return;pending=null;updateSend();if(responseMode==='fail'&&!isRetry){responseMode='normal';$('requestStatus').innerHTML='演示请求失败，你的消息已保留。 '+button('重试','retry');return}
    $('requestStatus').textContent='';appendMessage({id:'local-'+(++seq),me:false,time:'刚刚',text:'我收到啦。也想听听，你当时最先注意到的是什么？（演示回复）'});
  },1800);
}
function send(){const text=$('draft').value.trim();if(pending||(!text&&!draftPhotos.length))return;appendMessage({id:'local-'+(++seq),me:true,time:'刚刚',text,photos:[...draftPhotos]});$('draft').value='';draftPhotos=[];renderAttachments();hideAttachments();requestReply();}
function aboutHTML(){return `<div class="about-logo"><span class="avatar">${icon('whale')}</span><span><strong>WhaleChat</strong><small>一段持续的对话。</small></span></div><p class="notice">这是一份可点击的设计样稿。照片、聊天、手记与成长记录均为演示内容；所有修改只存在于当前页面，刷新后复原。未连接模型、正式存档或 API。</p><div class="settings-group"><div class="setting-row"><div class="setting-copy"><strong>安静的层次</strong><p>雾白内容层、浅薄荷导航与轻盈的操作面板。</p></div></div><div class="setting-row"><div class="setting-copy"><strong>从经历回到原话</strong><p>照片 → 手记 → 依据 → 原话，始终能找到来处。</p></div></div><div class="setting-row"><div class="setting-copy"><strong>为桌面，也为窄窗</strong><p>保留草稿与照片顺序，支持键盘与减少动效。</p></div></div></div><p class="notice">设计参考：<a href="https://developer.apple.com/design/human-interface-guidelines/materials" target="_blank" rel="noopener">Apple 材质与层级</a>、<a href="https://developer.apple.com/design/human-interface-guidelines/layout" target="_blank" rel="noopener">布局指南</a>。保留 WhaleChat 的功能结构与鲸形标志。照片复用原样稿的 COCO 382、71 示例。</p>`}
function handleAction(a){
  if(a==='profile')profile();else if(a==='page-info')showToast(pageInfo[page][2]);
  else if(a==='open-list')listMode(true);else if(a==='close-list')listMode(false);
  else if(a==='close-detail')closeDetail();else if(a==='close-modal')closeModal();
  else if(a==='search-chat')searchChat();else if(a==='evidence')evidence();else if(a==='reading')reading();
  else if(a.startsWith('loc-'))locate(a.slice(4));else if(a.startsWith('note-'))note(a.slice(5));
  else if(a.startsWith('modal-note-')){closeModal();note(a.slice(11))}
  else if(a==='about')openModal('关于这份设计样稿',`<div class="modal-copy">${aboutHTML()}</div>`);
  else if(a==='attachments'){const open=$('attachMenu').hidden;$('attachMenu').hidden=!open;$('attachButton').setAttribute('aria-expanded',String(open));if(open)$('attachMenu').querySelector('button').focus()}
  else if(a==='upload'){$('photoInput').click();hideAttachments()}
  else if(a==='cancel-request'){if(pending)clearTimeout(pending.timer);pending=null;$('requestStatus').textContent='已取消演示回复。';updateSend();$('draft').focus()}
  else if(a==='retry'){if(!pending)requestReply(true)}
  else if(a==='edit-growth'){openDetail('edit','纠正这条判断',`<label class="field"><span>她看照片的习惯</span><textarea id="correction" maxlength="300">${esc(observation)}</textarea><small>只修改样稿，不影响正式人格卡。</small></label><div class="form-actions">${button('保存到样稿','save-growth','primary-btn')}${button('取消','evidence','secondary-btn')}</div><p class="form-status" id="correctionStatus" role="status"></p>`);$('correction').focus()}
  else if(a==='save-growth'){const value=$('correction').value.trim();if(!value){$('correctionStatus').textContent='请先写下更正内容。';$('correction').focus();return}observation=value;revision++;edits.unshift({text:value,rev:revision});if(page==='growth')renderPage();evidence();showToast('已保存到样稿，成长历程中可查看。')}
  else if(a==='test-api'){$('apiKey').value='';$('apiStatus').textContent='演示测试完成：未发起网络请求，真实连接状态未知。'}
  else if(a==='save-api'){$('apiKey').value='';$('apiStatus').textContent='已在当前页面演示暂存反馈；未保存配置或密钥。'}
  else if(a==='toggle-quiet'){quiet=!quiet;renderPage();document.querySelector('[data-action=toggle-quiet]').focus();showToast(quiet?'样稿内已开启安静模式。':'样稿内已关闭安静模式。')}
  else if(a==='toggle-followup'){followup=!followup;renderPage();document.querySelector('[data-action=toggle-followup]').focus();showToast('已更新样稿开关，不会发送回访。')}
  else if(a==='memory-detail')openDetail('memory','记忆与来源',`<span class="chip">演示记忆</span><h2 style="margin-top:13px">关于雪山照片的对话</h2><blockquote class="quote">我先看见的是远山。我们看的真是同一张照片。</blockquote>${button('回到聊天原话','loc-reply','text-btn','arrow')}<div class="detail-section"><h3>这条记录的使用</h3><p>用于理解你们这次看照片的不同视角。</p>${button('从样稿中遗忘','forget','text-btn danger')}</div>`);
  else if(a==='forget')openModal('遗忘这条演示记忆？',`<div class="modal-copy"><p>只移除控制台中的这条演示记忆，聊天原话仍保留。刷新样稿后可恢复。</p><div class="form-actions">${button('取消','close-modal','secondary-btn')}${button('确认遗忘','confirm-forget','primary-btn')}</div></div>`);
  else if(a==='confirm-forget'){forgotten=true;closeModal();closeDetail(false);renderPage();showToast('已移除这条演示记忆。')}
}
document.addEventListener('click',e=>{
  const b=e.target.closest('button');if(!e.target.closest('#composer'))hideAttachments();if(!b||b.disabled)return;
  if(b.dataset.page)return setPage(b.dataset.page);
  if(b.dataset.photo)return zoom(b.dataset.photo);
  if(b.dataset.attach)return addAttachment(b.dataset.attach);
  if(b.dataset.remove!==undefined){draftPhotos.splice(Number(b.dataset.remove),1);renderAttachments();$('draft').focus();return}
  if(b.dataset.tab){const [g,k]=b.dataset.tab.split(':');closeDetail(false);if(g==='journal')journalTab=k;if(g==='growth')growthTab=k;if(g==='console')consoleTab=k;renderPage();document.querySelector(`[data-tab="${g}:${k}"]`).focus();return}
  if(b.dataset.record){const k=b.dataset.record;$('app').classList.remove('listing');if(k==='chat')setPage('chat');else if(k.startsWith('settings-')){consoleTab=k.slice(9);setPage('console')}else if(k.startsWith('growth-')){growthTab=k.slice(7);setPage('growth')}else handleAction(k);return}
  if(b.dataset.action)handleAction(b.dataset.action);
});
document.addEventListener('input',e=>{if(e.target.id==='indexQuery')renderIndex();if(e.target.id==='chatQuery')renderHits(e.target.value);if(e.target.id==='draft')updateSend();});
document.addEventListener('change',e=>{if(e.target.id==='responseMode')responseMode=e.target.value});
$('composer').addEventListener('submit',e=>{e.preventDefault();send()});
document.addEventListener('keydown',e=>{
  const editing=/INPUT|TEXTAREA|SELECT/.test(e.target.tagName);
  if(e.key==='Escape'){if($('modal').open){e.preventDefault();closeModal()}else if(!$('attachMenu').hidden){hideAttachments();$('attachButton').focus()}else if(!$('detail').hidden)closeDetail();else if($('app').classList.contains('listing'))listMode(false);return}
  if(e.target.id==='draft'&&e.key==='Enter'&&!e.shiftKey&&!e.isComposing&&e.keyCode!==229){e.preventDefault();if(!e.repeat)send()}
  if(e.key==='/'&&!editing&&!$('modal').open){e.preventDefault();if(matchMedia('(max-width:819px)').matches)listMode(true);$('indexQuery').focus()}
  if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='f'&&!$('modal').open){e.preventDefault();searchChat()}
  if(e.target.matches('[role=tab]')&&['ArrowLeft','ArrowRight'].includes(e.key)){e.preventDefault();const tabs=[...e.target.parentElement.children],index=tabs.indexOf(e.target);tabs[(index+(e.key==='ArrowRight'?1:-1)+tabs.length)%tabs.length].click()}
});
$('modal').addEventListener('cancel',e=>{e.preventDefault();closeModal()});
$('modal').addEventListener('click',e=>{if(e.target!==$('modal'))return;const r=$('modal').getBoundingClientRect();if(e.clientX<r.left||e.clientX>r.right||e.clientY<r.top||e.clientY>r.bottom)closeModal()});
let uploadQueue=Promise.resolve();
$('photoInput').addEventListener('change',e=>{
  const files=[...e.target.files];e.target.value='';
  uploadQueue=uploadQueue.then(async()=>{for(const file of files){if(draftPhotos.length>=2){showToast('一次最多添加 2 张照片。');break}if(!['image/jpeg','image/png'].includes(file.type)){showToast('请选择 JPEG 或 PNG 图片。');continue}const src=URL.createObjectURL(file);try{const img=new Image();img.src=src;await img.decode();const k='local-photo-'+(++seq);photos[k]={id:k,src,title:file.name,alt:file.name};addAttachment(k)}catch{URL.revokeObjectURL(src);showToast('这张图片无法读取，已保留其他输入。')}}});
});
hydrate();renderPage();updateSend();
