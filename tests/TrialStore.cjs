const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),os=require('node:os');
const {TrialStore,day}=require('../tools/trial-server.cjs');
const dir=fs.mkdtempSync(path.join(os.tmpdir(),'whale-trial-'));let date=new Date('2026-11-23T02:00:00Z');
const pairs=Array.from({length:20},(_,i)=>({id:'case-'+i}));const store=new TrialStore(dir,pairs,{clock:()=>date,synthetic:true});let passed=0;
function check(f,label){f();console.log('PASS: '+label);passed++;}
check(()=>assert.equal(store.state().completed,0),'empty trial does not invent votes');
check(()=>assert.equal(store.state().sevenDaysComplete,false),'empty diary does not claim seven-day use');
check(()=>assert.throws(()=>store.vote({id:'case-0',choice:'A',rater:''})),'anonymous comparison still needs a human rater code');
check(()=>assert.throws(()=>store.vote({id:'missing',choice:'A',rater:'test'})),'unknown case cannot inflate count');
check(()=>assert.throws(()=>store.vote({id:'case-0',choice:'new',rater:'test'})),'version-labelled vote is rejected');
for(let i=0;i<20;i++)store.vote({id:'case-'+i,choice:i%2?'tie':'A',flags:i===1?['fabrication']:[],flagSide:'both',rater:'synthetic-test'});
check(()=>assert.equal(store.state().humanComparisonComplete,true),'twenty distinct test votes satisfy only comparison gate');
store.vote({id:'case-0',choice:'uncertain',rater:'synthetic-test'});
check(()=>assert.equal(store.state().completed,20),'repeat submission updates one answer without adding a vote');
check(()=>assert.equal(store.state().flags.fabrication,1),'problem categories are counted');
check(()=>assert.throws(()=>store.vote({id:'case-0',choice:'A',rater:'other'})),'another rater cannot silently overwrite an answer');
const entry={used:true,note:'Synthetic fixture, not human experience',worthwhile:1,interruptions:0,repetitions:0,agreement:0,fabrications:0};
check(()=>assert.throws(()=>store.diary({...entry,used:false})),'unused day cannot be recorded as experience');
check(()=>assert.throws(()=>store.diary({...entry,worthwhile:-1})),'negative metric is rejected');
store.diary({...entry,date:'2099-01-01'});store.diary(entry);
check(()=>assert.deepEqual(Object.keys(store.state().days),['2026-11-23']),'server time wins over supplied dates and same-day retries');
for(let i=1;i<=6;i++){date=new Date(Date.parse('2026-11-23T02:00:00Z')+i*86400000);store.diary(entry);}
check(()=>assert.equal(store.state().consecutiveDays,7),'seven consecutive synthetic dates exercise the gate');
check(()=>assert.equal(store.state().synthetic,true),'test results remain marked synthetic');
const reopened=new TrialStore(dir,pairs,{clock:()=>date,synthetic:true});
check(()=>assert.equal(reopened.state().completed,20),'votes and dates survive reopening');
check(()=>assert.throws(()=>new TrialStore(dir,pairs)),'synthetic records cannot become real trial records');
check(()=>assert.equal(day(new Date('2026-11-22T16:00:00Z')),'2026-11-23'),'natural-day boundary uses Singapore time');
console.log('Total '+passed);
