/* One dialog for the lifetime of the desktop. No cloned controls or per-open listeners. */
(()=>{
  'use strict';
  const work=window.WhaleWorkbench;if(!work)return;
  const overlay=document.createElement('div');overlay.className='command-backdrop';overlay.hidden=true;
  overlay.innerHTML='<section class="command-palette" role="dialog" aria-modal="true" aria-labelledby="commandTitle"><header><h2 id="commandTitle">流光速览</h2><button type="button" class="bare-control command-close" aria-label="关闭速览">Esc</button></header><label class="command-search"><span class="sr-only">搜索页面、书名、手记或成长依据</span><input id="commandInput" type="search" role="combobox" aria-autocomplete="list" aria-expanded="false" aria-controls="commandResults" placeholder="想去哪一页？搜索书名、手记或成长…" autocomplete="off" spellcheck="false"></label><div id="commandResults" role="listbox" aria-label="速览结果"></div><footer><span id="commandCount" role="status" aria-live="polite"></span><span>↑ ↓ 选择　↵ 前往</span></footer></section>';
  document.body.append(overlay);
  const input=overlay.querySelector('input'),list=overlay.querySelector('[role=listbox]'),count=overlay.querySelector('[role=status]'),closeButton=overlay.querySelector('button');
  let previous=null,inerted=[],entries=[],matches=[],active=0,loading=false;
  function select(index){
    active=matches.length?(index+matches.length)%matches.length:0;
    for(const [i,row] of [...list.children].entries())row.setAttribute('aria-selected',String(i===active));
    if(matches.length){input.setAttribute('aria-activedescendant','command-option-'+active);list.children[active]?.scrollIntoView({block:'nearest'});}else input.removeAttribute('aria-activedescendant');
  }
  function render(){
    if(overlay.hidden)return;
    const terms=input.value.trim().toLocaleLowerCase().split(/\s+/).filter(Boolean);
    const filtered=entries.filter(e=>terms.every(t=>(e.category+' '+e.label+' '+e.detail).toLocaleLowerCase().includes(t)));
    matches=filtered.slice(0,100);const fragment=document.createDocumentFragment();
    matches.forEach((entry,i)=>{const row=document.createElement('div');row.className='command-option';row.id='command-option-'+i;row.setAttribute('role','option');row.dataset.index=i;row.dataset.action=entry.action;
      const category=document.createElement('small');category.textContent=entry.category;
      const title=document.createElement('strong');title.textContent=entry.label;
      const detail=document.createElement('span');detail.textContent=entry.detail;row.append(category,title,detail);fragment.append(row);});
    list.replaceChildren(fragment);count.textContent=loading?'正在读取当前账本…':filtered.length?(filtered.length>100?'前 100 / '+filtered.length+' 条，请继续输入':'共 '+filtered.length+' 条'):'没有匹配的页面或记录';select(0);
  }
  function open(){
    if(!overlay.hidden){input.focus();return;}
    previous=document.activeElement;overlay.hidden=false;inerted=[];
    for(const node of document.body.children)if(node!==overlay&&!node.inert){node.inert=true;inerted.push(node);}
    input.value='';input.setAttribute('aria-expanded','true');entries=[];loading=true;render();input.focus();work.request();
  }
  function close(cancel=true){
    if(overlay.hidden)return;
    overlay.hidden=true;input.setAttribute('aria-expanded','false');input.removeAttribute('aria-activedescendant');
    for(const node of inerted)node.inert=false;inerted=[];list.replaceChildren();entries=[];matches=[];
    const focus=previous;previous=null;if(focus?.isConnected&&!focus.inert)focus.focus({preventScroll:true});work.close(cancel);
  }
  function execute(){if(loading||!matches[active])return;const command=matches[active];close(false);work.run(command);}
  input.addEventListener('input',render);
  list.addEventListener('click',e=>{const row=e.target.closest('.command-option');if(row){select(Number(row.dataset.index));execute();}});
  overlay.addEventListener('click',e=>{if(e.target===overlay)close();});closeButton.onclick=()=>close();
  document.addEventListener('keydown',e=>{
    if(e.isComposing)return;
    if((e.ctrlKey||e.metaKey)&&e.key.toLowerCase()==='k'){e.preventDefault();e.stopImmediatePropagation();overlay.hidden?work.open():close();return;}
    if(overlay.hidden)return;
    if(['Escape','ArrowDown','ArrowUp','Enter','Tab'].includes(e.key)){
      e.preventDefault();e.stopImmediatePropagation();
      if(e.key==='Escape')close();else if(e.key==='ArrowDown')select(active+1);else if(e.key==='ArrowUp')select(active-1);
      else if(e.key==='Enter'){if(e.target===closeButton)close();else execute();}
      else (document.activeElement===input?closeButton:input).focus();
    }
  },true);
  document.addEventListener('focusin',e=>{if(!overlay.hidden&&!overlay.contains(e.target))input.focus();});
  window.addEventListener('whale-command-index',()=>{if(overlay.hidden)return;entries=work.commands();loading=false;render();});
  for(const header of document.querySelectorAll('.chat-header,.subview-header')){
    const trigger=document.createElement('button');trigger.type='button';trigger.className='command-trigger bare-control';trigger.textContent='速览';trigger.title='速览 · Ctrl+K';trigger.setAttribute('aria-label','打开速览 Ctrl+K');trigger.setAttribute('aria-keyshortcuts','Control+K Meta+K');trigger.onclick=()=>work.open();
    const key=document.createElement('kbd');key.textContent='Ctrl K';trigger.append(key);
    const search=header.querySelector('#chatFilterToggleBtn,#booksSearchInput');if(search)search.before(trigger);else header.append(trigger);
  }
  window.WhaleCommands={open,close};
})();
