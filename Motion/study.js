// Coordinates are in local design units. Rebuild the entire scene at any song time.
const canvas=document.querySelector('canvas'), ctx=canvas.getContext('2d',{alpha:false});
const tau=2*Math.PI, black='#080808', white='#fff', gray='#a2a2a2', paper='#eeeee9';
const clamp=x=>Math.min(1,Math.max(0,x));
const smooth=x=>clamp(x)**2*(3-2*clamp(x));
function spring(x,speed=1) {
  if(x<=0)return 0;
  if(x*speed>=1)return 1;
  let u=x*speed*11;
  return 1-Math.exp(-u)*(Math.cos(.55*u)+Math.sin(.55*u)/.55);
}
// Timestamp in beats, width, height, radius, camera magnification, light surface.
const shapes=[
 [0,228,76,38,3.3,0],[1,82,82,41,5.2,0],[2,86,86,43,5.4,0],
 [3,287,66,33,3.48,0],[4,504,320,41,2.35,0],[8,504,320,41,2.58,0],
 [10,504,320,41,2.36,0],[11,392,78,39,2.94,0],
 [15,148,82,41,4.9,0],[16,148,82,41,4.9,1],
 [17,384,74,37,2.9,0],[19,434,268,32,2.65,0],
 [21,434,268,32,2.82,0],[22,129,72,22,5.15,0],
 [23,416,204,30,2.73,0],[25,416,204,30,2.76,0],[26,300,80,40,3.25,0],[27,228,76,38,3.3,0]
];
function surface(b){
 let values=shapes[0].slice(1);
 for(let i=1;i<shapes.length;i++){
   for(let j=0;j<values.length;j++)
     values[j]+=(shapes[i][j+1]-shapes[i-1][j+1])*spring(b-shapes[i][0],j===3?.62:1);
 }
 return values;
}
function rect(x,y,w,h,r,c){
 if(w<=0||h<=0)return;
 ctx.fillStyle=c;ctx.beginPath();ctx.roundRect(x,y,w,h,Math.max(0,Math.min(w/2,h/2,r)));ctx.fill();
}
function circle(x,y,r,c){ctx.beginPath();ctx.arc(x,y,r,0,tau);ctx.fillStyle=c;ctx.fill()}
function text(s,x,y,size,weight=500,c=white,align='left'){
 ctx.textBaseline='middle';ctx.font=weight+' '+size+'px Geist';ctx.fillStyle=c;
 ctx.textAlign=align;ctx.letterSpacing=(-size*.032)+'px';ctx.fillText(s,x,y);
}
function line(points,c=white,w=2){
 ctx.beginPath();for(let i=0;i<points.length;i+=2)ctx.lineTo(points[i],points[i+1]);
 ctx.lineJoin='round';ctx.lineCap='round';ctx.strokeStyle=c;ctx.lineWidth=w;ctx.stroke()
}
function check(x,y,a=1,c=white){
 const p=clamp(a*3),q=clamp((a-.32)*1.5);
 line([x-15,y,x-15+10*p,y+10*p,x-15+10*p+21*q,y+10*p-22*q],c,4.5)
}
function art(x,y,size){
 ctx.save();ctx.beginPath();ctx.roundRect(x,y,size,size,size*.17);ctx.clip();
 rect(x,y,size,size,0,'#ff5e79');
 for(const [u,v,c] of [[.57,1.1,'#6445eb'],[.12,.12,'#ffb560']]){
   const g=ctx.createRadialGradient(x+u*size,y+v*size,0,x+u*size,y+v*size,.8*size);
   g.addColorStop(0,c);g.addColorStop(1,c+'00');rect(x,y,size,size,0,g)
 }
 ctx.restore()
}
function play(x,y,pause){
 ctx.save();ctx.translate(x,y);ctx.fillStyle=white;
 // Each half of a triangle widens into a separate pause bar.
 for(let i=0;i<2;i++){
   const a=[[-9,-12,2,-6,2,6,-9,12],[2,-6,13,0,13,0,2,6]][i];
   const z=[[-11,-13,-4,-13,-4,13,-11,13],[4,-13,11,-13,11,13,4,13]][i];
   let v=a.map((n,j)=>n+(z[j]-n)*pause);
   ctx.beginPath();for(let k=0;k<8;k+=2)ctx.lineTo(v[k],v[k+1]);ctx.closePath();ctx.fill()
 }
 ctx.restore()
}
function skip(x,y,d){
 ctx.save();ctx.translate(x,y);ctx.scale(d,1);
 for(let i=-11;i<=0;i+=11){ctx.beginPath();ctx.moveTo(i,-10);ctx.lineTo(i+11,0);ctx.lineTo(i,10);ctx.fillStyle=white;ctx.fill()}
 rect(10,-10,2.5,20,1,white);ctx.restore()
}
function wave(b,x,y){
 for(let i=0;i<5;i++){let h=5+Math.abs(Math.sin(b*4+i*1.7))*17;rect(x+5*i,y-h/2,2.6,h,1.3,white)}
}
const route=[[0,53,12],[.42,53,12],[1,9,4],[2,28,23],[2.55,44,20],[3,27,9],[4,42,4],
 [4.43,45,48],[5,0,108],[6,1,109],[7,0,108],[8,-105,30],[8.24,-105,30],[9,59,30],[9.9,118,30],
 [10,118,30],[11,163,32],[11.55,27,4],[12,-31,0],[13,122,0],[13.45,138,0],[14,184,0],
 [14.55,165,18],[15,26,9],[16,-33,0],[16.44,32,0],[17,55,13],[18,124,2],[19,128,3],
 [19.55,33,79],[20,-150,76],[21,76,-18],[21.5,78,-14],[22,29,14],[22.5,50,22],[23,-99,-65],
 [24,42,-31],[25,82,2],[26,88,15],[27,53,12],[28,53,12]];
function pointer(b){
 const i=route.findIndex(t=>t[0]>b),l=route[i-1],r=route[i];
 return [1,2].map(j=>l[j]+(r[j]-l[j])*smooth((b-l[0])/(r[0]-l[0])));
}
const clicks=[1,3,4,5,6,7,8,11,12,15,16,17,18,19,22,23,25,27];
const fmt=t=>Math.floor(t/60)+':'+String(Math.floor(t%60)).padStart(2,'0');
function seek(seconds){
 const b=((seconds%14)+14)%14*2;
 const [mx,my]=pointer(b);
 let [w,h,r,zoom,invert]=surface(b);
 const drag=b>=8&&b<10||b>=12&&b<14;
 const hit=clicks.reduce((v,n)=>v+spring(b-n,2)-spring(b-n-.15,1.6),0);
 const beyond=b<12?0:b<14?Math.max(0,mx-145):39*(1-spring(b-14));
 w+=beyond*.78;
 const fill=Math.round(8+247*clamp(invert));
 ctx.setTransform(1,0,0,1,0,0);ctx.fillStyle=paper;ctx.fillRect(0,0,1440,1440);
 ctx.save();ctx.translate(720,720);ctx.scale(zoom,zoom);ctx.save();
 ctx.scale(1-.026*hit,1-.026*hit);
 ctx.shadowColor='rgba(20,14,10,.18)';ctx.shadowBlur=16*zoom;ctx.shadowOffsetY=11*zoom;
 rect(-w/2,-h/2,w,h,r,'rgb('+[fill,fill,fill].join(',')+')');
 ctx.shadowColor='transparent';ctx.shadowBlur=0;ctx.shadowOffsetY=0;
 function layer(start,end,draw){
   let a=smooth((b-start-.07)/.28)*(1-smooth((b-end+.12)/.19));
   if(!a)return;
   ctx.save();ctx.globalAlpha=a;
   if(a<.999)ctx.filter='blur('+((1-a)*3*zoom)+'px)';
   draw();ctx.restore()
 }
 function button(){wave(b<1?Math.max(0,b-.12):Math.min(0,b-27.88),-82,0);text('GlassCloud',-44,1,25,650)}
 layer(-1,1,button);layer(27,29,button);
 layer(1,2,()=>{ctx.beginPath();ctx.arc(0,0,20,b*7,b*7+4.6);ctx.strokeStyle=white;ctx.lineWidth=5;ctx.lineCap='round';ctx.stroke()});
 layer(2,3,()=>check(0,0,(b-2)*2.3));
 layer(3,4,()=>{art(-131,-21,42);text('GlassCloud',-75,1,17,620);wave(b,94,0)});
 layer(4,11,()=>{
   art(-222,-129,115);text('motion study 02',-88,-88,24,650);text('made in code',-88,-57,19,450,gray);
   let f=b<8?(40+b-4)/166:b<10?clamp((mx+222)/444):340/444+(b-10)/332;
   let x=-222+444*f;
   rect(-222,27,444,6,3,'#292929');rect(-222,27,444*f,6,3,white);
   circle(x,30,5+3*(spring(b-8)-spring(b-10)),white);
   text(fmt(166*f),-222,60,15,450,gray);text('−'+fmt(166*(1-f)),222,60,15,450,gray,'right');
   play(0,109,spring(b-5,1.3)-spring(b-6,1.3)+spring(b-7,1.3));skip(-95,109,-1);skip(95,109,1)
 });
 layer(11,15,()=>{
   let v=b<12?.45:b>=14?1:clamp((mx+175)/320),len=320+beyond*.72;
   let x=-175-beyond*.36;
   rect(x,-3,len,6,3,'#404040');rect(x,-3,v*len,6,3,white);circle(x+v*len,0,8,white);
   text(Math.round(100*v)+'',179+beyond*.35,1,13,650,white,'right')
 });
 layer(15,19,()=>{
   const t=spring(b-17),left=spring(b-17,1.05),tail=spring(b-17,.76);
   const l=-65+66*spring(b-16,.72)-184*left+244*spring(b-18,.72);
   const right=-1+66*spring(b-16,1.07)-126*tail+244*spring(b-18,1.07);
   const c=Math.round(255-247*clamp(invert)),half=32-4*t;
   rect(l,-half,right-l,2*half,half,'rgb('+[c,c,c].join(',')+')');
   if(b<17.23)return;
   ctx.globalAlpha*=smooth((b-17.23)*5);
   ['Fila','Salvas','Atividade'].forEach((s,i)=>text(s,122*(i-1),1,16,620,
     122*(i-1)>l&&122*(i-1)<right?black:white,'center'))
 });
 layer(19,22,()=>{
   text('Tempo ouvindo',-185,-93,19,600);text('7 dias',184,-93,15,480,gray,'right');
   const vals=[.22,.47,.32,.83,.51,.97,.72];
   const amount=clamp((b-19.2)/1.5);
   for(let i=0;i<7;i++){
     const x=-168+i*56,ht=136*vals[i]*spring((amount-i*.09)*1.9);
     rect(x-13,78-ht,26,ht,10,i===4?white:'#646464');
     text('DSTQQSS'[i],x,100,13,500,gray,'center')
   }
   const tip=smooth((b-20.84)*4);
   if(tip>0){ctx.globalAlpha*=tip;rect(22,-44,68,36,12,white);text('42 min',56,-25,14,620,black,'center')}
 });
 layer(22,23,()=>{text('⌘',-40,0,31,500);text('K',7,1,30,620)});
 layer(23,26,()=>{
   const query='Pausa'.slice(0,[23,23.35,23.7,24,24.3].filter(t=>b>=t).length);
   circle(-172,-66,8,black);ctx.beginPath();ctx.arc(-172,-66,8,0,tau);ctx.strokeStyle=gray;ctx.lineWidth=2;ctx.stroke();line([-166,-60,-159,-53],gray);
   text(query,-140,-63,21,550);rect(-137+ctx.measureText(query).width,-74,2,22,1,white);
   rect(-188,-33,376,1,0,'#363636');
   rect(-194,-19,388,50,15,b>=25?white:'#262626');text('Pausar reprodução',-174,7,17,560,b>=25?black:white);
   text('↵',157,6,20,450,b>=25?black:white);
   if(query.length<3)text('Próxima faixa',-174,60,17,460,gray)
 });
 layer(26,27,()=>{check(-112,0,1);text('Música pausada',-75,1,21,600)});
 ctx.restore();
 ctx.translate(mx,my);
 const cursorScale=1-.14*hit-(drag?.08:0);ctx.scale(cursorScale,cursorScale);
 ctx.shadowColor='#0005';ctx.shadowBlur=3*zoom;ctx.shadowOffsetY=2*zoom;
 ctx.beginPath();ctx.moveTo(0,0);ctx.lineTo(6,29);ctx.lineTo(11,20);ctx.lineTo(18,31);
 ctx.lineTo(23,28);ctx.lineTo(16,17);ctx.lineTo(26,16);ctx.closePath();
 ctx.fillStyle='#090909';ctx.strokeStyle=white;ctx.lineWidth=1.7;ctx.lineJoin='round';ctx.fill();ctx.stroke();ctx.restore();
}
window.seek=seek;
const song=document.querySelector('audio');
window.ready=document.fonts.load('550 24px Geist').then(()=>{
 const origin=performance.now();
 function tick(now){seek(song.paused?(now-origin)/1000:song.currentTime);requestAnimationFrame(tick)}
 seek(0);
 if(!location.search.includes('render')){
   requestAnimationFrame(tick);
   canvas.onclick=()=>{if(song.paused){song.currentTime=((performance.now()-origin)/1000)%14;song.play()}else song.muted=!song.muted};
 }
});