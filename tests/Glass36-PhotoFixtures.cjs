// Build isolated replay inputs from existing observations. Never edit the capture.
const fs=require('fs'),path=require('path'),crypto=require('crypto'),assert=require('assert/strict');
const root=path.resolve(__dirname,'..'),ev=path.resolve(process.argv[2]||path.join(root,'build/v36')),work=path.resolve(process.argv[3]||path.join(ev,'t/r'));
assert.ok(['v36','v37','v38'].some(v=>ev===path.join(root,'build',v)));assert.ok(work.startsWith(path.join(ev,'t')+path.sep));
const read=p=>JSON.parse(fs.readFileSync(p,'utf8').replace(/^\uFEFF/,''));
const sha=p=>crypto.createHash('sha256').update(fs.readFileSync(p)).digest('hex');
const digest=b=>crypto.createHash('sha256').update(b).digest('hex');
const source=path.join(root,'build/RealScenes-Capture-Release.json'),capture=read(source);
const originals=[source,path.join(root,'tests/RealScenes-deck.tsv'),path.join(root,'tests/RealScenes-clarifications.tsv')];
const snapshots=capture.captures.map(c=>{
 const file=path.resolve(c.path);assert.ok(file.startsWith(path.join(root,'build')+path.sep));originals.push(file);
 const rows=read(file),photo=c.photos.find(p=>p.id===605);assert.ok(photo);
 const [id,slot,key]=photo.key.split(':');assert.equal(+slot,photo.slot);
 const row=rows.find(m=>m.MessageId===id);assert.ok(row);
 assert.equal(row.PhotoDescriptions[+slot],photo.description);assert.deepEqual(row.PhotoCues[+slot],photo.cues);
 return {c,file,rows,photo,row,key,slot:+slot,preview:digest(Buffer.from(row.PhotoPreviews[+slot],'base64'))};
});
assert.equal(snapshots.length,2);assert.deepEqual(snapshots.map(x=>x.c.order).sort(),[0,1]);
assert.equal(new Set(snapshots.map(x=>x.photo.sha256)).size,1);assert.equal(new Set(snapshots.map(x=>x.preview)).size,1);assert.equal(new Set(snapshots.map(x=>x.key)).size,1);
const originalHashes=originals.map(file=>({file,sha256:sha(file)}));
const cues=[...new Set(snapshots.flatMap(x=>x.photo.cues))].sort();assert.ok(cues.includes('蓝碟'));
const raw=structuredClone(capture),isolated=structuredClone(capture),provenance=[];
fs.mkdirSync(path.join(work,'build'),{recursive:true});
for(const s of snapshots){
 const before=JSON.stringify(s.rows),old=[...s.row.PhotoCues[s.slot]];
 const rawPath=path.join(work,'build','photo-raw-'+s.c.order+'.json');fs.copyFileSync(s.file,rawPath);
 raw.captures.find(c=>c.order===s.c.order).path=rawPath;assert.equal(sha(rawPath),sha(s.file));
 s.row.PhotoCues[s.slot]=cues;
 const mergedPath=path.join(work,'build','photo-isolated-'+s.c.order+'.json');fs.writeFileSync(mergedPath,JSON.stringify(s.rows));
 s.row.PhotoCues[s.slot]=old;assert.equal(JSON.stringify(s.rows),before);
 const out=isolated.captures.find(c=>c.order===s.c.order);out.path=mergedPath;out.photos.find(p=>p.id===605).cues=cues;
 provenance.push({order:s.c.order,message:s.row.MessageId,slot:s.slot,sha256:s.photo.sha256,previewSha256:s.preview,before:old,after:cues,added:cues.filter(c=>!old.includes(c)),sources:snapshots.map(x=>({order:x.c.order,sha256:x.photo.sha256,cues:x.photo.cues}))});
}
fs.writeFileSync(path.join(work,'build/RealScenes-Capture-Release.json'),JSON.stringify(raw,null,2));
for(const file of [path.join(work,'build/RealScenes-Capture-Isolated.json'),path.join(ev,'RealScenes-Capture-Isolated.json')])fs.writeFileSync(file,JSON.stringify(isolated,null,2));
for(const x of originalHashes)assert.equal(sha(x.file),x.sha256);
fs.writeFileSync(path.join(ev,'photo-fixture-provenance.json'),JSON.stringify({passed:true,originalsUnchanged:true,originalHashes,mergedOnly:'PhotoCues of identical photo 605; source descriptions, images and dialogue are unchanged',provenance},null,2));
console.log('PASS isolated same-SHA observed cues; original captures and TSV files unchanged');
