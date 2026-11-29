const fs=require('fs'),path=require('path'),{execFileSync}=require('child_process'),assert=require('assert/strict');
const root=path.resolve(__dirname,'..'),out=process.env.WHALECHAT_TEST_ROOT||path.join(root,'build/v31-glass-workbench');
let names=0,automation=0;const files=[];
for(const file of fs.readdirSync(path.join(root,'src/UI')).filter(f=>f.endsWith('.xaml'))){const p='src/UI/'+file,current=fs.readFileSync(path.join(root,p),'utf8'),old=execFileSync('git',['show','HEAD:'+p],{cwd:root,encoding:'utf8'});assert.equal(current.replace(/\r\n/g,'\n'),old.replace(/\r\n/g,'\n'),p);names+=[...current.matchAll(/\b(?:x:)?Name="/g)].length;automation+=[...current.matchAll(/AutomationProperties\./g)].length;files.push(p);}
fs.writeFileSync(path.join(out,'native-contracts.json'),JSON.stringify({passed:true,files,names,automation},null,2));console.log('PASS unchanged XAML '+files.length+' files, '+names+' Names, '+automation+' UIA properties');
