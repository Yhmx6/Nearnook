// Offline Ark protocol replay. No API keys, video generation or network access.
import assert from 'node:assert/strict';
import {mkdtemp,readFile,writeFile,rm} from 'node:fs/promises';
import {tmpdir} from 'node:os';
import path from 'node:path';
import {generate} from '../tools/seedance-wallpaper.mjs';
const directory=await mkdtemp(path.join(tmpdir(),'whale-ark-'));
try{
  for(const [scene,stem,word] of [['day','coast-day','细浪'],['dawn','mountain-dawn','雪峰'],['dusk','coast-dusk','暮色'],['night','coast-night','灯塔']]){
    let phase=0,submitted=0;const media=Buffer.from('000000146674797069736f6d0000000069736f6d','hex');
    const request=async(url,opts)=>{
      if(String(url)==='https://media.example/movie.mp4'){
        assert.equal(opts.headers,undefined);return new Response(media);
      }
      assert.equal(opts.headers.Authorization,'Bearer fixture');
      if(opts.method==='POST'){
        submitted++;assert.equal(url,'https://ark.cn-beijing.volces.com/api/v3/contents/generations/tasks');
        const b=JSON.parse(opts.body);assert.equal(b.resolution,'1080p');assert.equal(b.duration,5);assert.equal(b.ratio,'16:9');
        assert.ok(b.content[0].text.includes(word));assert.equal(b.content[1].role,'first_frame');
        if(scene!=='day'){assert.equal(b.content[2].role,'last_frame');assert.deepEqual(b.content[1].image_url,b.content[2].image_url);}else assert.equal(b.content.length,2);
        const actual=await readFile(new URL('../design/glass/wallpapers/'+stem+'.jpg',import.meta.url));
        assert.equal(b.content[1].image_url.url,'data:image/jpeg;base64,'+actual.toString('base64'));
        return Response.json({id:'fixture'});
      }
      assert.ok(url.endsWith('/tasks/fixture'));
      const status=['queued','running','succeeded'][phase++];
      return Response.json({status,content:{video_url:'https://media.example/movie.mp4'}});
    };
    const result=await generate({scene,key:'fixture',model:'offline','first-only':scene==='day'},{request,pollMs:0,log:()=>{},directory});
    assert.equal(submitted,1);assert.equal(phase,3);assert.deepEqual(await readFile(result),media);assert.ok((await readFile(path.join(directory,'catalog.js'),'utf8')).includes(stem+'.mp4'));
    await writeFile(result,'old video');
    await assert.rejects(generate({scene,key:'fixture',resume:'fixture'},{directory,request:async(url,opts)=>{assert.equal(opts.method,undefined);return Response.json({status:'failed'});}}),/failed/);
    assert.equal(await readFile(result,'utf8'),'old video');
  }
  console.log('四张底片的请求、轮询、下载、目录更新、续查与失败保护均通过（离线桩）。');
}finally{await rm(directory,{recursive:true,force:true});}
