const fs=require('fs'),path=require('path'),assert=require('assert/strict');
module.exports=async({port,evidence})=>{
 const tabs=await(await fetch('http://127.0.0.1:'+port+'/json/list')).json(),target=tabs.find(t=>/^http:\/\/127\.0\.0\.1:\d+\/companion/.test(t.url));assert(target,'actual in-window companion WebView');
 const ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((r,j)=>{ws.onopen=r;ws.onerror=j});
 try{
  const value=await new Promise((r,j)=>{const timer=setTimeout(()=>j(Error('preview layout timeout')),15000);ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.id===1){clearTimeout(timer);m.error||m.result.exceptionDetails?j(Error(JSON.stringify(m))):r(m.result.result.value)}};ws.send(JSON.stringify({id:1,method:'Runtime.evaluate',params:{returnByValue:true,awaitPromise:true,expression:`(async()=>{await document.fonts.ready;const list=document.querySelector('#messages'),form=document.querySelector('#compose'),rows=[];for(const end of [false,true]){list.scrollTop=end?list.scrollHeight:0;const l=list.getBoundingClientRect(),f=form.getBoundingClientRect();rows.push({end,listBottom:l.bottom,composerTop:f.top,composerBottom:f.bottom,height:innerHeight,overflow:getComputedStyle(list).overflowY,pageHeight:document.documentElement.scrollHeight})}return rows})()`}}));});
  assert(value.length===2&&value.every(b=>b.listBottom<=b.composerTop&&b.composerBottom<=b.height&&b.pageHeight<=b.height&&b.overflow==='auto'),JSON.stringify(value));
  fs.writeFileSync(path.join(evidence,'preview-layout.json'),JSON.stringify({passed:true,checks:value},null,2));console.log('PASS actual in-window mobile scrollport ends above composer');
 }finally{ws.close()}
};
