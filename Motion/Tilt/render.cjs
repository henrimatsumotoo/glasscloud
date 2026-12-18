const fs=require('node:fs'),path=require('node:path');
const {spawn}=require('node:child_process');
const {once}=require('node:events');
const {chromium}=require('playwright');
process.chdir(__dirname);
const ffmpeg=process.env.FFMPEG||path.resolve('../node_modules/@ffmpeg-installer/win32-x64/ffmpeg.exe');
const dir='../../artifacts/Cristal/';
const out=dir+'GlassCloud-Cristal-Fila.mp4';
async function run(){
  const browser=await chromium.launch({channel:process.env.CHANNEL||'msedge',headless:true,args:['--ignore-gpu-blocklist','--disable-background-timer-throttling']});
  try{
    const page=await browser.newPage({viewport:{width:1920,height:1080}});
    const errors=[];
    page.on('pageerror',e=>{errors.push(e);console.error(e)});
    page.on('console',m=>{if(m.type()==='error'){errors.push(m.text());console.error(m.text())}});
    await page.route('**/*',route=>{
      const name=new URL(route.request().url()).pathname.slice(1);
      if(!name)return route.fulfill({contentType:'text/html',body:'<canvas></canvas><script type="importmap">{"imports":{"three":"/three.module.js"}}</script><script type="module" src="/stage.js"></script>'});
      if(['three.module.js','three.core.js'].includes(name))return route.fulfill({path:'../node_modules/three/build/'+name});
      if(name==='RoundedBoxGeometry.js')return route.fulfill({path:'../node_modules/three/examples/jsm/geometries/RoundedBoxGeometry.js'});
      if(name==='stage.js')return route.fulfill({path:name});
      if(name==='logo.png')return route.fulfill({path:'../../GlassCloud/Assets/GlassCloud.png'});
      if(name==='levels.json')return route.fulfill({path:dir+name});
      if(['main.png','mini.png','island.png'].includes(name))return route.fulfill({path:'assets/'+name});
      return route.abort();
    });
    await page.goto('http://tilt.test/');
    const count=await page.evaluate(()=>window.ready);
    if(!count)throw Error('Falha ao carregar as cenas');
    const frame=async t=>Buffer.from(await page.evaluate(t=>{
      seek(t);
      return document.querySelector('canvas').toDataURL('image/jpeg',.97).split(',')[1];
    },t),'base64');
    if(process.argv[2]!=='video'){
      const times=process.argv.slice(2).map(Number);
      const sheet=await page.evaluate(times=>{
        if(!times.length)times.push(0,.55,1.8,2.61,3.5,4.4,4.8,5.34,6.68,7.9,8.63,9.4,10,10.67,11.2,12.5,13.52,13.96,14.74,15.88,16.47,17.2,17.9,19.28,19.87,20.5,21.8,22.55,22.81,23.32,24,25.8);
        const a=document.createElement('canvas');a.width=1600;a.height=Math.ceil(times.length/4)*225;
        const ctx=a.getContext('2d',{willReadFrequently:true});ctx.imageSmoothingQuality='high';
        times.forEach((t,i)=>{
          seek(t,true);ctx.drawImage(document.querySelector('canvas'),i%4*400,Math.floor(i/4)*225,400,225);
        });
        return a.toDataURL('image/jpeg',.94).split(',')[1];
      },times);
      fs.writeFileSync(dir+'sheet.jpg',Buffer.from(sheet,'base64'));
      if(times.length<=4)for(const t of times)fs.writeFileSync(dir+t+'.jpg',await frame(t));
      if(errors.length)throw Error('Falha na prévia');
      return;
    }
    fs.writeFileSync(dir+'Capa-Cristal-Fila.jpg',await frame(9.05));
    if(errors.length)throw Error('Falha na capa');
    const encoder=spawn(ffmpeg,['-hide_banner','-y','-loglevel','error','-f','image2pipe','-framerate','60',
      '-vcodec','mjpeg','-i','pipe:0','-i',dir+'song.wav','-vf','scale=in_range=full:out_range=tv:in_color_matrix=bt601:out_color_matrix=bt709,format=yuv420p',
      '-c:v','libx264','-threads','5','-preset','fast','-crf','16','-g','120','-colorspace','bt709','-color_trc','bt709','-color_primaries','bt709',
      '-c:a','aac','-b:a','256k','-movflags','+faststart','-metadata','title=GlassCloud • Cristal',out],
      {windowsHide:true,stdio:['pipe','inherit','inherit']});
    const done=once(encoder,'exit');
    const startTime=Date.now();
    try{
      for(let n=0;n<count;n++){
        const data=await frame(n/60);
        if(errors.length||data.length<2048)throw Error('Falha no quadro '+n);
        if(!encoder.stdin.write(data))await once(encoder.stdin,'drain');
        if(n%180===179) console.log((n+1)/60+'s / '+(count/60).toFixed(2)+'s, '+Math.round((Date.now()-startTime)/1000)+'s elapsed');
      }
    }finally{encoder.stdin.end()}
    if((await done)[0]!==0)throw Error('Falha no FFmpeg');
  }finally{await browser.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1});
