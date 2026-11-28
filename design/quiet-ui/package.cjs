const fs=require('fs'),path=require('path');
const read=f=>fs.readFileSync(path.join(__dirname,f),'utf8');
let html=read('index.html').replace('<link rel="stylesheet" href="style.css">',()=>'<style>\n'+read('style.css')+'\n</style>').replace('<script src="app.js"></script>',()=>'<script>\n'+read('app.js')+'\n</script>');
for(const name of ['snow','train'])html=html.replaceAll('assets/'+name+'.jpg','data:image/jpeg;base64,'+fs.readFileSync(path.join(__dirname,'assets',name+'.jpg')).toString('base64'));
const target=path.resolve(__dirname,'../../WhaleChat-极简UI样稿.html');fs.writeFileSync(target,html);console.log(target);
