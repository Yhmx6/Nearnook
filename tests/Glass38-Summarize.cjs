const fs=require('fs'),path=require('path'),crypto=require('crypto');
const root=path.resolve(__dirname,'..'),ev=process.argv[2]||path.join(root,'build/v38');
const read=p=>JSON.parse(fs.readFileSync(path.join(ev,p),'utf8').replace(/^\uFEFF/,''));
const sha=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
// Windows PowerShell 5.1 redirection writes UTF-16LE; Set-Content uses UTF-8.
// Decode the recorded bytes before checking the unchanged build gates.
const readLog=p=>{const b=fs.readFileSync(p);return b[0]===0xff&&b[1]===0xfe?b.subarray(2).toString('utf16le'):b.toString('utf8').replace(/^\uFEFF/,'');};
const walk=dir=>fs.readdirSync(dir,{withFileTypes:true}).flatMap(f=>f.isDirectory()?walk(path.join(dir,f.name)):[path.join(dir,f.name)]);
const r=read('results.json');r.passed=false;delete r.aggregationError;
try {
 for(const [key,file] of Object.entries({prior:'t/p/results.json',sync:'t/s/sync-clients.json',visual:'t/v/visual-contracts.json',bookshelf:'t/b/bookshelf-checks.json',bookshelfRestart:'t/b/bookshelf-restart.json',mobile:'t/b/mobile-checks.json',sky:'t/k/memory-sky.json',command:'t/c/command-checks.json',commandRestart:'t/c/command-restart.json',commandNative:'t/c/command-native.json',sweep:'sweep.json',holdoutV1:'t/Stage2-MusicHoldout.json',holdoutV2:'t/Stage2-HoldoutV2.json',holdoutV3:'t/Stage2-HoldoutV3.json',photoInteractions:'photo-interaction-contracts.json',photoIsolated:'photo-isolated.json',photoProvenance:'photo-fixture-provenance.json',handwriting:'t/h/handwriting-checks.json',placement:'t/h/native-placement.json'}))r[key]=read(file);
 for(const [name,code] of Object.entries(r.prior.suites))if(name!=='PriorRegression')r.suites[name]=code;
 for(const s of r.sweep.suites)r.suites[s.suite]=s.exit;
 r.contrast=[...r.prior.contrast];
 for(const file of fs.readdirSync(path.join(ev,'t/b')).filter(f=>/^(shelf|reader|mobile).*contrast\.json$/.test(f))){const c=read('t/b/'+file);r.contrast.push({scene:file,runs:c.runs,minimum:c.minimum,failures:c.failures.length});}
 r.contrast.push(...r.command.contrasts.map(c=>({scene:'palette-'+c.tone,runs:c.runs,minimum:c.minimum,failures:c.failures.length})));
 r.contrast.push(...r.handwriting.contrasts.map(c=>({scene:'handwriting-'+c.tone,runs:c.runs,minimum:c.minimum,failures:c.failures.length})));
 r.nativeContrast=[...r.prior.nativeLabelSamples];
 for(const f of fs.readdirSync(path.join(ev,'t/k/screens')).filter(f=>f.endsWith('-native-ink.json')))r.nativeContrast.push(...read('t/k/screens/'+f));
 const src=path.join(root,'design/glass'),dst=path.join(root,'bin/Release/net8.0-windows/design/glass');
 r.assets=walk(src).map(f=>{const p=path.relative(src,f),d=path.join(dst,p);return {path:p,sha256:sha(f),synced:fs.existsSync(d)&&sha(d)===sha(f)};});
 r.assetsSynced=r.assets.every(a=>a.synced)&&walk(dst).length===r.assets.length;
 const captureSources=new Map();
 for(const dir of ['t/p/prior','t/k/screens','t/b/screens','t/c/screens'])for(const file of fs.readdirSync(path.join(ev,dir)).filter(f=>(dir==='t/p/prior'?/^0[1-9]-.*\.png$/:/^1[0-6]-.*\.png$/).test(f))){fs.copyFileSync(path.join(ev,dir,file),path.join(ev,'screens',file.replace('-v30','')));captureSources.set(file.replace('-v30',''),path.join(dir,file));}
 fs.copyFileSync(path.join(ev,'t/h/screens/13-coreading-handwriting.png'),path.join(ev,'screens/13-coreading-comment.png'));
 for(const file of ['17-handwritten-shelf.png','18-in-window-mobile-preview.png'])fs.copyFileSync(path.join(ev,'t/h/screens',file),path.join(ev,'screens',file));
 captureSources.set('13-coreading-comment.png','t/h/screens/13-coreading-handwriting.png');
 for(const file of ['17-handwritten-shelf.png','18-in-window-mobile-preview.png'])captureSources.set(file,'t/h/screens/'+file);
 r.captureFreshness=[...captureSources].map(([file,source])=>({file,source,capturedAt:fs.statSync(path.join(ev,source)).mtime.toISOString(),fresh:fs.statSync(path.join(ev,source)).mtimeMs>=Date.parse(r.date)}));
 r.screenshots=fs.readdirSync(path.join(ev,'screens')).filter(f=>f.endsWith('.png')).sort();
 r.eighteenScenes=Array.from({length:18},(_,i)=>String(i+1).padStart(2,'0')).every(p=>r.screenshots.some(f=>f.startsWith(p+'-')));
 r.freeze={sha256:sha(path.join(root,'build/Stage2-Freeze.json')),files:JSON.parse(fs.readFileSync(path.join(root,'build/Stage2-Freeze.json'),'utf8').replace(/^\uFEFF/,'')).length};
 const frozen=read('freeze-proof.json');
 r.freeze.unchangedSinceFreeze=r.freeze.sha256===frozen.manifestSha256.toLowerCase();
 r.freeze.lineageVerified=frozen.parentManifestSha256.toLowerCase()===sha(path.join(ev,'Stage2-Freeze-v37.json'));
 r.geometry=read('t/h/geometry-checks.json');
 r.mobileGeometry=read('t/b/mobile-geometry.json');
 r.nativeCorners=read('t/h/native-corners.json');
 r.fontCoverage=read('font-coverage.json');
 r.fontContinuity=read('t/h/glyph-continuity.json');
 r.previewLayout=read('t/h/preview-layout.json');
 r.nativeFont=read('t/h/native-font.json');
 r.builds=['build.log','fixture.log'].map(file=>{const log=readLog(path.join(ev,file));return {file,passed:/0 个警告/.test(log)&&/0 个错误/.test(log)&&!/[1-9]\d* 个(?:警告|错误)/.test(log)};});
 r.fonts=read('font-checks.json').map(f=>{const file=path.basename(f.file),p=path.join(src,'fonts',file);return {file,sha256:sha(p),verified:sha(p)===f.sha256&&fs.readFileSync(p).readUInt32BE(0)===0x10000};});
 const cp=require('child_process'),xamls=walk(path.join(root,'src/UI')).filter(p=>p.endsWith('.xaml'));
 const contracts=text=>[...text.matchAll(/\b(?:x:)?Name="([^"]+)"|AutomationProperties\.[\w]+="[^"]*"/g)].map(m=>m[0]).sort();
 r.nativeContracts={names:0,automationProperties:0,unchanged:true};
 for(const file of xamls){const current=fs.readFileSync(file,'utf8'),relative=path.relative(root,file).replaceAll('\\','/'),prior=cp.execFileSync('git',['show','HEAD:'+relative],{cwd:root,encoding:'utf8'});r.nativeContracts.names+=[...current.matchAll(/\b(?:x:)?Name="/g)].length;r.nativeContracts.automationProperties+=[...current.matchAll(/AutomationProperties\.[\w]+="/g)].length;r.nativeContracts.unchanged&&=JSON.stringify(contracts(current))===JSON.stringify(contracts(prior));}
 r.holdoutProtocol={regression:['V1','V2','V3'],freshHoldout:null,currentScores:[r.holdoutV1.passed,r.holdoutV2.passed,r.holdoutV3.passed],note:'UI-only authorized re-freeze. OwnTaste production and V1/V2/V3 tests are unchanged from v36; no new unseen claim.'};
 r.photoProvenance.originalsUnchanged=r.photoProvenance.originalHashes.every(x=>sha(x.file)===x.sha256);
 r.photoModesPassed=r.photoProvenance.originalsUnchanged&&r.photoInteractions.passed&&r.photoInteractions.rawSafeAbstention&&r.photoInteractions.modes.raw.exit===1&&['more-words','allow-pick'].every(k=>r.photoInteractions.modes[k].exit===0&&r.photoInteractions.modes[k].passed===8&&r.photoInteractions.modes[k].total===8)&&r.suites.RealScenesReplay===0&&r.photoIsolated.captures==='Isolated'&&r.photoIsolated.results.length===8&&r.photoIsolated.results.every(x=>x.success);
 r.repositorySuiteCount=r.sweep.suites.length;r.totalSuiteEntries=Object.keys(r.suites).length;r.repositoryPassLines=r.sweep.passLines;
 r.boundaries=['V1, V2 and V3 are regression cases in this UI milestone, not new unseen evidence.','The raw missing-cue replay subprocess intentionally exits 1; its enclosing safety contract verifies ask-resume on two photos and exits 0.','Local Qwen is verified; no live cloud model or physical peripheral claim.','PASS line count excludes checks reported only in structured JSON or totals.'];
 const valid=['prior','sync','visual','bookshelf','bookshelfRestart','mobile','sky','command','commandRestart','commandNative','sweep','handwriting','placement'].every(k=>r[k].passed===true);
 r.passed=valid&&Object.values(r.suites).every(code=>code===0)&&!r.sweep.beforeFreeze&&r.holdoutV1.passed===12&&r.holdoutV2.passed===12&&r.holdoutV3.passed===12&&r.photoModesPassed&&r.repositorySuiteCount===60&&new Set(r.sweep.suites.map(s=>s.suite)).size===60&&r.freeze.files===94&&r.freeze.unchangedSinceFreeze&&r.freeze.lineageVerified&&r.handwriting.contrasts.every(c=>c.minimum>=5)&&r.assetsSynced&&r.eighteenScenes&&r.prior.layoutChecks===49&&r.contrast.every(c=>c.runs>0&&c.minimum>=4.5&&!c.failures)&&r.nativeContrast.every(c=>c.minimum>=4.5);
 const b=r.placement.physicalBounds,w=r.placement.physicalWorkArea;
 r.physicalPlacementVerified=r.placement.coordinateSpace==='PerMonitorV2 physical pixels'&&b.left>=w.left&&b.top>=w.top&&b.right<=w.right&&b.bottom<=w.bottom;
 r.monitorProbe=read('mixed-dpi-check.json');
 r.physicalPlacementVerified&&=r.monitorProbe.passed&&r.monitorProbe.checks.length===5&&r.monitorProbe.checks.every(c=>c.left>=w.left&&c.top>=w.top&&c.right<=w.right&&c.bottom<=w.bottom);
 r.repositoryProcess=read('full-sweep-exit.json');
 r.passed&&=r.repositoryProcess.exit===0&&r.fontCoverage.noSystemSansFallback&&r.fontCoverage.missing.length===0&&r.mobileGeometry.passed&&r.mobileGeometry.contrasts.length===4&&r.mobileGeometry.contrasts.every(c=>c.minimum>=5&&!c.failures.length);
 r.passed&&=r.nativeCorners.osBuild>=22000?r.nativeCorners.dwmResult===0&&r.nativeCorners.preference===2:r.nativeCorners.dwmResult===-2147024809;
 r.passed&&=r.builds.every(b=>b.passed)&&r.fonts.every(f=>f.verified)&&r.nativeContracts.unchanged&&r.nativeContracts.names===282&&r.nativeContracts.automationProperties===7&&r.geometry.passed&&r.physicalPlacementVerified;
 r.passed&&=r.fontContinuity.fonts.length===1&&/Jason|清松/.test(r.fontContinuity.fonts[0].familyName)&&r.fontContinuity.fonts[0].isCustomFont&&r.previewLayout.passed&&r.mobileGeometry.scrollBounds.length===12&&r.mobileGeometry.scrollBounds.every(b=>b.listBottom<=b.composerTop&&b.composerBottom<=b.viewport&&b.pageHeight<=b.viewport);
 r.passed&&=r.nativeFont.passed&&r.nativeFont.sha256.toLowerCase()===r.fonts.find(f=>f.file==='JasonHandwriting2.ttf').sha256;
 r.passed&&=r.captureFreshness.length===18&&r.captureFreshness.every(c=>c.fresh);
}catch(e){r.passed=false;r.aggregationError=e.stack;console.error(e.message);}
fs.writeFileSync(path.join(ev,'results.json'),JSON.stringify(r,null,2));
console.log(JSON.stringify({passed:r.passed,repositorySuites:r.repositorySuiteCount,suiteEntries:r.totalSuiteEntries,passLines:r.repositoryPassLines,assets:r.assets?.length,screens:r.screenshots?.length}));
process.exitCode=r.passed?0:1;
