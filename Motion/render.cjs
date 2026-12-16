const fs=require('fs'), path=require('path'), {pathToFileURL}=require('url');
const {spawn,execFileSync}=require('child_process');
const {chromium}=require('playwright');
const {once}=require('events');
process.chdir(__dirname);
const ffmpeg=process.env.FFMPEG||path.resolve('node_modules/@ffmpeg-installer/win32-x64/ffmpeg.exe');
const read=name=>fs.readFileSync(name,'utf8');
const b64=name=>fs.readFileSync(name).toString('base64');
const font='node_modules/@fontsource-variable/geist/';
function build(){
 execFileSync(ffmpeg,['-loglevel','error','-y','-i','score.wav','-b:a','192k','score.mp3']);
 fs.writeFileSync('GlassCloud.html',`<!doctype html><html lang="pt-BR"><meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1"><title>GlassCloud · Motion study 02</title>
<!-- ${read(font+'LICENSE')} -->
<style>@font-face{font-family:Geist;font-weight:100 900;src:url(data:font/woff2;base64,${b64(font+'files/geist-latin-wght-normal.woff2')})}
body{margin:0;background:#eeeee9;display:grid;place-items:center;height:100dvh}canvas{width:min(100vw,100dvh);cursor:none}</style>
<canvas width="1440" height="1440" aria-label="GlassCloud. Clique para ouvir a trilha."></canvas>
<audio loop src="data:audio/mpeg;base64,${b64('score.mp3')}"></audio>
<script>${read('study.js')}</script></html>`);
}
async function run(){
 build();
 const browser=await chromium.launch({channel:process.env.CHANNEL||'msedge',headless:true,args:['--disable-background-timer-throttling']});
 try{
 const page=await browser.newPage({viewport:{width:1440,height:1440}});
 page.on('pageerror',err=>console.error(err));
 await page.goto(pathToFileURL(path.resolve('GlassCloud.html')).href+'?render');await page.evaluate(()=>window.ready);
 const frame=async t=>Buffer.from(await page.evaluate(t=>{seek(t);return document.querySelector('canvas').toDataURL().split(',')[1]},t),'base64');
 if(!((await frame(0)).equals(await frame(14))))throw Error('Loop mismatch');
 if(process.argv[2]!=='video'){
 const sheet=await page.evaluate(()=>{
   const dest=document.createElement('canvas');dest.width=1120;dest.height=1960;
   for(let i=0;i<28;i++){
     seek((i+.42)/2);
     dest.getContext('2d').drawImage(document.querySelector('canvas'),280*(i%4),280*Math.floor(i/4),280,280)
   }
   return dest.toDataURL().split(',')[1]
 });
 fs.writeFileSync('beats.png',Buffer.from(sheet,'base64'));return
 }
 const encoder=spawn(ffmpeg,['-y','-loglevel','error','-f','image2pipe','-framerate','240','-vcodec','png','-i','pipe:0','-i','score.wav',
 '-vf',"format=yuv444p,tmix=frames=4:weights='1 1 1 1',select='eq(mod(n,4),3)',settb=1/60,setpts=N,format=yuv420p",'-r','60','-af','atrim=end_sample=670720',
 '-c:v','libx264','-threads','5','-preset','veryfast','-qp','15','-g','839','-sc_threshold','0','-bf','0','-c:a','aac','-b:a','256k','-movflags','+faststart','GlassCloud.mp4'],
 {windowsHide:true,stdio:['pipe','inherit','inherit']});
 const done=once(encoder,'exit');const start=Date.now();
 for(let n=0;n<3364;n++){
   const data=await frame(n>=3356||n<4?0:n/240);
   if(!encoder.stdin.write(data))await once(encoder.stdin,'drain');
   if(n%240===0)console.log(n/240,'seconds rendered in',(Date.now()-start)/1000);
 }
 encoder.stdin.end();if((await done)[0]!==0)throw Error('encode');
 }finally{await browser.close()}
}
run().catch(e=>{console.error(e);process.exitCode=1});