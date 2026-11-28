const fs=require('node:fs'),path=require('node:path'),http=require('node:http'),crypto=require('node:crypto');
const root=path.resolve(__dirname,'..');
const read=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,''));
function write(p,value){fs.mkdirSync(path.dirname(p),{recursive:true});const temporary=p+'.'+crypto.randomUUID()+'.tmp';fs.writeFileSync(temporary,JSON.stringify(value,null,2),'utf8');fs.renameSync(temporary,p);}
const day=d=>new Intl.DateTimeFormat('en-CA',{timeZone:'Asia/Singapore',year:'numeric',month:'2-digit',day:'2-digit'}).format(d);
class TrialStore {
 constructor(dir,pairs,options={}){this.dir=dir;this.pairs=pairs;this.clock=options.clock||(()=>new Date());this.synthetic=!!options.synthetic;this.file=path.join(dir,'responses.json');this.data=fs.existsSync(this.file)?read(this.file):{synthetic:this.synthetic,votes:{},days:{}};if(this.data.synthetic!==this.synthetic)throw Error('不能混用模拟记录和真人记录');}
 save(next){write(this.file,next);this.data=next;}
 vote(body){if(!this.pairs.some(p=>p.id===body.id)||!['A','B','tie','uncertain'].includes(body.choice))throw Error('请选择有效题目和答案');
  const flags=body.flags||[];if(!Array.isArray(flags)||flags.some(x=>!['attribution','interruption','fabrication','forgotten'].includes(x)))throw Error('问题类型无效');
  if(flags.length&&!['A','B','both'].includes(body.flagSide))throw Error('请注明问题出现在 A、B 还是两侧');
  if(body.reason!==undefined&&(typeof body.reason!=='string'||body.reason.length>600))throw Error('理由最多 600 字');
  if(typeof body.rater!=='string'||body.rater.trim().length<1||body.rater.length>40)throw Error('请填写体验者代号');
  const previous=this.data.votes[body.id];if(previous && previous.rater!==body.rater.trim())throw Error('这份评测已有另一位体验者记录，请使用同一代号');
  const next=JSON.parse(JSON.stringify(this.data));next.votes[body.id]={choice:body.choice,flags:[...new Set(flags)],flagSide:flags.length?body.flagSide:null,reason:body.reason||'',rater:body.rater.trim(),at:this.clock().toISOString()};this.save(next);return this.state();}
 diary(body){if(body.used!==true)throw Error('请在实际使用后记录当天体验');if(typeof body.note!=='string'||!body.note.trim()||body.note.length>1200)throw Error('请写下一条当天的实际体验');
  const values={};for(const key of ['worthwhile','interruptions','repetitions','agreement','fabrications']){if(!Number.isInteger(body[key])||body[key]<0||body[key]>1000)throw Error('次数应为 0 至 1000 的整数');values[key]=body[key];}
  const next=JSON.parse(JSON.stringify(this.data));const date=day(this.clock());next.days[date]={...values,note:body.note.trim(),at:this.clock().toISOString(),used:true};this.save(next);return this.state();}
 state(){const dates=Object.keys(this.data.days).sort();let current=0,best=0,previous=null;for(const date of dates){const time=Date.parse(date+'T12:00:00Z');current=previous!==null&&time-previous===86400000?current+1:1;best=Math.max(best,current);previous=time;}
  const votes=Object.values(this.data.votes);const flags={attribution:0,interruption:0,fabrication:0,forgotten:0};for(const v of votes)for(const flag of v.flags)flags[flag]++;
  const summary={newWins:0,oldWins:0,ties:0,uncertain:0,newProblems:0,oldProblems:0};for(const [id,v] of Object.entries(this.data.votes)){const pair=this.pairs.find(p=>p.id===id);if(!pair)continue;if(v.choice==='tie')summary.ties++;else if(v.choice==='uncertain')summary.uncertain++;else if(v.choice===pair.newSide)summary.newWins++;else summary.oldWins++;if(v.flags.length){if(v.flagSide==='both'||v.flagSide===pair.newSide)summary.newProblems++;if(v.flagSide==='both'||v.flagSide!==pair.newSide)summary.oldProblems++;}}
  return {synthetic:this.synthetic,today:day(this.clock()),votes:this.data.votes,days:this.data.days,completed:votes.length,total:this.pairs.length,consecutiveDays:best,humanComparisonComplete:votes.length===20,sevenDaysComplete:best>=7,summary:votes.length===20?summary:null,flags,scope:'同一 LocalDemo 本地模型、同一人格卡与存档的行为比较；不是 DeepSeek 对话质量盲测。'};}
}
function dataset(dir){const old=read(path.join(root,'build/Stage6-Old.json')),latest=read(path.join(root,'build/Stage6-New.json'));
 if(old.count!==20||latest.count!==20||old.model!==latest.model||old.persona!==latest.persona)throw Error('两版评测条件不一致');
 const fingerprint=crypto.createHash('sha256').update(JSON.stringify([old,latest])).digest('hex');const file=path.join(dir,'assignment.json');
 if(fs.existsSync(file)){const stored=read(file);if(stored.fingerprint!==fingerprint)throw Error('样本已改变，请新建评测批次，不能覆盖已有评分');return stored;}
 const pairs=old.cases.map((left,i)=>{const right=latest.cases[i];if(left.id!==right.id||left.fixture_sha256!==right.fixture_sha256||left.prompt!==right.prompt||left.context!==right.context)throw Error('样本存档或问题不一致');const swap=crypto.randomInt(2)===1;const value=x=>({reply:x.reply,proactive:x.proactive});return {id:left.id,context:left.context,prompt:left.prompt,A:value(swap?right:left),B:value(swap?left:right),newSide:swap?'A':'B'};});
 const result={fingerprint,model:old.model,persona:old.persona,pairs};write(file,result);return result;}
function serve(port=18766,dir=path.join(root,'build/field-trial'),options={}) {
 const set=dataset(dir),store=new TrialStore(dir,set.pairs,options),token=crypto.randomBytes(24).toString('hex');
 const server=http.createServer(async(req,res)=>{
  res.setHeader('Cache-Control','no-store');res.setHeader('X-Content-Type-Options','nosniff');res.setHeader('Content-Security-Policy',"default-src 'self'; style-src 'self' 'unsafe-inline'; script-src 'self'; connect-src 'self'; img-src 'self' data:; frame-ancestors 'none'");
  try{
   if(req.method==='GET'&&req.url==='/'){res.setHeader('Content-Type','text/html; charset=utf-8');res.end(fs.readFileSync(path.join(root,'trial/index.html')));return;}
   if(req.method==='GET'&&req.url==='/app.js'){res.setHeader('Content-Type','text/javascript; charset=utf-8');res.end('const TOKEN='+JSON.stringify(token)+';\n'+fs.readFileSync(path.join(root,'trial/app.js'),'utf8'));return;}
   if(req.method==='GET'&&req.url==='/api/state'){res.setHeader('Content-Type','application/json; charset=utf-8');res.end(JSON.stringify({state:store.state(),pairs:set.pairs.map(({newSide,...p})=>p)}));return;}
   if(req.method==='GET'&&req.url==='/api/export'){res.setHeader('Content-Type','application/json; charset=utf-8');res.setHeader('Content-Disposition','attachment; filename="WhaleChat-experience.json"');res.end(JSON.stringify(store.state(),null,2));return;}
   if(req.method==='POST'&&['/api/vote','/api/day'].includes(req.url)){
    if(req.headers['x-trial-token']!==token||req.headers.origin!=='http://'+req.headers.host)throw Error('请从本机评测页面提交');
    let raw='';for await(const piece of req){raw+=piece;if(raw.length>10000)throw Error('内容过长');}const body=JSON.parse(raw);
    const result=req.url==='/api/vote'?store.vote(body):store.diary(body);res.setHeader('Content-Type','application/json; charset=utf-8');res.end(JSON.stringify(result));return;
   }
   res.statusCode=404;res.end('Not found');
  }catch(e){res.statusCode=400;res.setHeader('Content-Type','application/json; charset=utf-8');res.end(JSON.stringify({error:e.message}));}
 });
 server.listen(port,'127.0.0.1',()=>{const address='http://127.0.0.1:'+server.address().port;write(path.join(dir,'ready.json'),{url:address,pid:process.pid});console.log(address);});return server;
}
if(require.main===module){if(fs.existsSync(path.join(root,'trial/deferred.json'))){console.log('Human rating is deferred. No service was started.');}else{const at=process.argv.indexOf('--port');serve(at<0?18766:Number(process.argv[at+1]));}}
module.exports={TrialStore,day,serve};
