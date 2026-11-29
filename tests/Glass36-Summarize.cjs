const fs=require('fs'),path=require('path'),crypto=require('crypto');
const root=path.resolve(__dirname,'..'),ev=process.argv[2]||path.join(root,'build/v36');
const read=p=>JSON.parse(fs.readFileSync(path.join(ev,p),'utf8').replace(/^\uFEFF/,''));
const sha=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
const walk=dir=>fs.readdirSync(dir,{withFileTypes:true}).flatMap(f=>f.isDirectory()?walk(path.join(dir,f.name)):[path.join(dir,f.name)]);
const r=read('results.json');r.passed=false;
try {
 for(const [key,file] of Object.entries({prior:'t/p/results.json',sync:'t/s/sync-clients.json',visual:'t/v/visual-contracts.json',bookshelf:'t/b/bookshelf-checks.json',bookshelfRestart:'t/b/bookshelf-restart.json',mobile:'t/b/mobile-checks.json',sky:'t/k/memory-sky.json',command:'t/c/command-checks.json',commandRestart:'t/c/command-restart.json',commandNative:'t/c/command-native.json',sweep:'sweep.json',holdoutV1:'t/Stage2-MusicHoldout.json',holdoutV2:'t/Stage2-HoldoutV2.json',holdoutV3:'t/Stage2-HoldoutV3.json',photoInteractions:'photo-interaction-contracts.json',photoIsolated:'photo-isolated.json',photoProvenance:'photo-fixture-provenance.json'}))r[key]=read(file);
 Object.assign(r.suites,r.prior.suites);
 for(const s of r.sweep.suites)r.suites[s.suite]=s.exit;
 r.contrast=[...r.prior.contrast];
 for(const file of fs.readdirSync(path.join(ev,'t/b')).filter(f=>/^(shelf|reader|mobile).*contrast\.json$/.test(f))){const c=read('t/b/'+file);r.contrast.push({scene:file,runs:c.runs,minimum:c.minimum,failures:c.failures.length});}
 r.contrast.push(...r.command.contrasts.map(c=>({scene:'palette-'+c.tone,runs:c.runs,minimum:c.minimum,failures:c.failures.length})));
 r.nativeContrast=[...r.prior.nativeLabelSamples];
 for(const f of fs.readdirSync(path.join(ev,'t/k/screens')).filter(f=>f.endsWith('-native-ink.json')))r.nativeContrast.push(...read('t/k/screens/'+f));
 const src=path.join(root,'design/glass'),dst=path.join(root,'bin/Release/net8.0-windows/design/glass');
 r.assets=walk(src).map(f=>{const p=path.relative(src,f),d=path.join(dst,p);return {path:p,sha256:sha(f),synced:fs.existsSync(d)&&sha(d)===sha(f)};});
 r.assetsSynced=r.assets.every(a=>a.synced)&&walk(dst).length===r.assets.length;
 for(const dir of ['t/p/prior','t/k/screens','t/b/screens','t/c/screens'])for(const file of fs.readdirSync(path.join(ev,dir)).filter(f=>(dir==='t/p/prior'?/^0[1-9]-.*\.png$/:/^1[0-6]-.*\.png$/).test(f))){fs.copyFileSync(path.join(ev,dir,file),path.join(ev,'screens',file.replace('-v30','')));}
 r.screenshots=fs.readdirSync(path.join(ev,'screens')).filter(f=>f.endsWith('.png')).sort();
 r.sixteenScenes=Array.from({length:16},(_,i)=>String(i+1).padStart(2,'0')).every(p=>r.screenshots.some(f=>f.startsWith(p+'-')));
 r.freeze={sha256:sha(path.join(root,'build/Stage2-Freeze.json')),files:JSON.parse(fs.readFileSync(path.join(root,'build/Stage2-Freeze.json'),'utf8').replace(/^\uFEFF/,'')).length};
 const frozen=read('freeze-iteration2.json'),parent=read('freeze-proof.json'),authored=read('holdout-v3-authored.json');
 r.freeze.authoredAfterFreeze=authored.authoredAt>frozen.frozenAt&&frozen.v3DidNotExist===true;
 r.freeze.unchangedSinceFreeze=r.freeze.sha256===frozen.manifestSha256.toLowerCase()&&r.freeze.sha256===authored.manifestSha256.toLowerCase();
 r.freeze.lineageVerified=frozen.parentManifestSha256.toLowerCase()===parent.manifestSha256.toLowerCase();
 r.freeze.holdoutTestUnchanged=sha(path.join(root,'tests/OwnTasteHoldoutV3.ps1'))===authored.testSha256.toLowerCase();
 r.holdoutProtocol={regression:['V1','V2'],freshHoldout:'V3',previousV2Score:11,currentScores:[r.holdoutV1.passed,r.holdoutV2.passed,r.holdoutV3.passed],lineage:'iteration1/ and freeze-iteration2.json'};
 const v2Body=p=>fs.readFileSync(p,'utf8').split(/\r?\n/).slice(2).join('\n');
 r.holdoutProtocol.v2BodyUnchanged=v2Body(path.join(root,'tests/OwnTasteHoldoutV2.ps1'))===v2Body(path.join(ev,'iteration1/OwnTasteHoldoutV2.ps1'));
 r.photoProvenance.originalsUnchanged=r.photoProvenance.originalHashes.every(x=>sha(x.file)===x.sha256);
 r.photoModesPassed=r.photoProvenance.originalsUnchanged&&r.photoInteractions.passed&&r.photoInteractions.rawSafeAbstention&&r.photoInteractions.modes.raw.exit===1&&['more-words','allow-pick'].every(k=>r.photoInteractions.modes[k].exit===0&&r.photoInteractions.modes[k].passed===8&&r.photoInteractions.modes[k].total===8)&&r.suites.RealScenesReplay===0&&r.photoIsolated.captures==='Isolated'&&r.photoIsolated.results.length===8&&r.photoIsolated.results.every(x=>x.success);
 r.repositorySuiteCount=r.sweep.suites.length;r.totalSuiteEntries=Object.keys(r.suites).length;r.repositoryPassLines=r.sweep.passLines;
 r.boundaries=['V1 and V2 are promoted regression cases, not unseen evidence.','V3 was authored after freeze iteration 2; this is an internal holdout, not an external blind evaluation.','The raw missing-cue replay subprocess intentionally exits 1; its enclosing safety contract verifies ask-resume on two photos and exits 0.','Local Qwen is verified; no live cloud model or physical peripheral claim.','PASS line count excludes checks reported only in structured JSON or totals.'];
 const valid=['prior','sync','visual','bookshelf','bookshelfRestart','mobile','sky','command','commandRestart','commandNative','sweep'].every(k=>r[k].passed===true);
 r.passed=valid&&Object.values(r.suites).every(code=>code===0)&&!r.sweep.beforeFreeze&&r.holdoutV1.passed===12&&r.holdoutV2.passed===12&&r.holdoutV3.passed===12&&r.holdoutProtocol.v2BodyUnchanged&&r.photoModesPassed&&r.repositorySuiteCount===58&&new Set(r.sweep.suites.map(s=>s.suite)).size===58&&r.freeze.files===92&&r.freeze.authoredAfterFreeze&&r.freeze.unchangedSinceFreeze&&r.freeze.lineageVerified&&r.freeze.holdoutTestUnchanged&&r.assetsSynced&&r.sixteenScenes&&r.prior.layoutChecks===49&&r.contrast.every(c=>c.runs>0&&c.minimum>=4.5&&!c.failures)&&r.nativeContrast.every(c=>c.minimum>=4.5);
}catch(e){r.aggregationError=e.stack;console.error(e.message);}
fs.writeFileSync(path.join(ev,'results.json'),JSON.stringify(r,null,2));
console.log(JSON.stringify({passed:r.passed,repositorySuites:r.repositorySuiteCount,suiteEntries:r.totalSuiteEntries,passLines:r.repositoryPassLines,assets:r.assets?.length,screens:r.screenshots?.length}));
process.exitCode=r.passed?0:1;
