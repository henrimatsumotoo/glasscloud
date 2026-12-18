import * as T from 'three';
import {RoundedBoxGeometry} from './RoundedBoxGeometry.js';

// Units match the app's logical pixels. Rotate in world space before projecting the cards.
const {PI,sin,cos,abs,min,max,pow,exp,floor,round,sqrt}=Math;
const TAU=PI*2, rad=PI/180;
const ink=0x080f1e, white=0xf7faff, blue=0x1166ef, sky=0x52baff, lilac=0xb2aeff, ice=0xc3ebff;
const W=1920,H=1080, focal=1670;
const clamp=x=>max(0,min(1,x));
const mix=(a,b,u)=>a+(b-a)*u;
const ease=x=>clamp(x)**2*(3-2*clamp(x));
const ramp=(t,a,b)=>ease((t-a)/(b-a));
const spring=(t,a,b)=>{
  const x=clamp((t-a)/(b-a))*8;
  return (1-exp(-x)*(1+x))/.99698084;
};
const bump=(t,start,d=.22)=>t<start?ramp(t,start-.113,start):exp(-((t-start)/d)*3);
function hit(t){
  const u=(t+.3)%3;
  return max(...[0,.5625,1.125,1.6875,2.25,3].map(a=>bump(u,a,.52)));
}
function motion(t,keys){
  let val=keys[0][1];
  for(let i=1;i<keys.length;i++){
    if(t<=keys[i][0])return mix(val,keys[i][1],ramp(t,keys[i-1][0],keys[i][0]));
    val=keys[i][1];
  }
  return val;
}
const color=n=>'#'+n.toString(16).padStart(6,'0');
const renderer=new T.WebGLRenderer({canvas:document.querySelector('canvas'),alpha:false,antialias:false,preserveDrawingBuffer:true,powerPreference:'high-performance'});
renderer.setSize(W,H,false);
const scene=new T.Scene(),cam=new T.PerspectiveCamera(Math.atan(H/2/focal)*360/PI,W/H,3,18000);
const sun=new T.DirectionalLight(0xeaf6ff,2.62);
sun.position.set(-350,790,560);
scene.add(sun,new T.HemisphereLight(0xf1fbff,0x8994c1,1.5));
const fill=new T.DirectionalLight(0xb9ceff,1.86);
fill.position.set(530,190,-860);scene.add(fill);
const assets={};
const V=(x,y,z)=>new T.Vector3(x,y,z);
function pose(m,x=0,y=0,z=0,rx=0,ry=0,rz=0,s=1){
 m.position.set(x,y,z);m.rotation.set(rx*rad,ry*rad,rz*rad,'YXZ');
 m.scale.setScalar(max(.0001,s));return m;
}
function rig(parent=scene,...p){
 const g=new T.Group();parent.add(g);return pose(g,...p);
}
function camera(x,y,z,d,yaw,pitch,roll){
 const a=yaw*rad*.67,b=pitch*rad*.68;
 cam.position.set(x+d*sin(a)*cos(b),y+d*sin(b),z+d*cos(a)*cos(b));cam.lookAt(x,y,z);cam.rotateZ(roll*rad*.51);
}
function surface(w,h,draw){
 const c=document.createElement('canvas'); c.width=w;c.height=h;
 const ctx=c.getContext('2d');
 draw(ctx,w,h);
 const tex=new T.CanvasTexture(c);
 tex.colorSpace=T.SRGBColorSpace;tex.anisotropy=8; return tex;
}
function cut(id,x,y,w,h,r=0,extra=null){
 return surface(w*3,h*3,ctx=>{
  ctx.scale(3,3);ctx.beginPath();ctx.roundRect(0,0,w,h,r);ctx.clip();
  ctx.drawImage(assets[id],3*x,3*y,w*3,h*3,0,0,w,h);
  if(extra)extra(ctx);
 });
}
function type(text,w,h,col,face='Impact',bg=null){
 return surface(w,h,(c,w,h)=>{
   if(bg!==null){c.fillStyle=color(bg);c.fillRect(0,0,w,h)}
   c.font='240px '+face;
   const m=c.measureText(text);
   const pad=bg===null?2:h*.14;
   c.fillStyle=color(col);
   c.translate(pad,pad);c.scale((w-2*pad)/(m.actualBoundingBoxLeft+m.actualBoundingBoxRight),(h-2*pad)/(m.actualBoundingBoxAscent+m.actualBoundingBoxDescent));
   c.fillText(text,m.actualBoundingBoxLeft,m.actualBoundingBoxAscent);
 });
}
const cube=new T.BoxGeometry(1,1,1),quad=new T.PlaneGeometry(1,1);
const palette=new Map();
function mat(c,lit=false){
 if(c.isMaterial)return c;
 if(c.isTexture)return new T.MeshBasicMaterial({map:c,alphaTest:.45,alphaToCoverage:true,side:T.DoubleSide});
 const k=c+'/'+lit;
 if(!palette.has(k))palette.set(k,lit?new T.MeshStandardMaterial({color:c,roughness:.58,metalness:.16}):new T.MeshBasicMaterial({color:c}));
 return palette.get(k);
}
function mesh(parent,geo,m,x=0,y=0,z=0){
 const obj=new T.Mesh(geo,m);obj.position.set(x,y,z);parent.add(obj);return obj;
}
function box(p,w,h,d,col,x=0,y=0,z=0,lit=false){
 const o=mesh(p,cube,mat(col,lit),x,y,z);o.scale.set(w,h,d);return o;
}
function plane(p,w,h,tex,x=0,y=0,z=0){
 const m=mesh(p,quad,mat(tex),x,y,z);m.scale.set(w,h,1);return m;
}
function title(p,s,w,h,col,x,y,z,rz=0,face='Impact',bg=null){
 const o=plane(p,w,h,type(s,Math.ceil(w*1.5),Math.ceil(h*1.5),col,face,bg),x,y,z);
 o.rotation.z=rz*rad;return o;
}
function outline(w,h,r){
 const a=w/2,b=h/2,u=min(a,b,r);
 const shape=new T.Shape();
 shape.moveTo(-a+u,-b);shape.lineTo(a-u,-b);shape.absarc(a-u,-b+u,u,-PI/2,0);
 shape.lineTo(a,b-u);shape.absarc(a-u,b-u,u,0,PI/2);
 shape.lineTo(-a+u,b);shape.absarc(-a+u,b-u,u,PI/2,PI);
 shape.lineTo(-a,-b+u);shape.absarc(-a+u,-b+u,u,PI,1.5*PI);
 return shape;
}
function slab(p,w,h,d,r,col){
 const geo=new T.ExtrudeGeometry(outline(w,h,r),{depth:d,bevelEnabled:false,curveSegments:7});
 return mesh(p,geo,mat(col,true),0,0,-d);
}
function tile(p,w,h,d,r,texture,edge=black){
 const o=rig(p);slab(o,w,h,d,r,edge);
 if(texture)plane(o,w,h,texture,0,0,.35);
 return o;
}
function star(p,x,y,z,r,col,arms=5){
 const o=rig(p,x,y,z);
 for(let i=0;i<arms;i++)box(o,2*r,r*.32,6,col).rotation.z=PI*i/arms;
 return o;
}
function arrow(p,x,y,z,w,col,angle=0){
 const o=rig(p,x,y,z,0,0,angle);
 box(o,w,.16*w,5,col,-w*.08,0);
 for(const d of [-1,1])box(o,w*.51,w*.16,5,col,.272*w,w*.125*d,0).rotation.z=-d*.665;
 return o;
}
function bracket(p,x,y,z,w,h,stroke,col){
 const o=rig(p,x,y,z);
 box(o,w,stroke,5,col,0,h/2);
 box(o,stroke,h,5,col,w/2-stroke/2,0);
 return o;
}
function stripes(p,x,y,z,w,h,n,col,angle=0){
 const o=rig(p,x,y,z,0,0,angle);
 for(let i=0;i<n;i++)box(o,w,h/n*.4,3,col,0,h/2-h/n*i);
 return o;
}
function wire(p,pts,r,col){
 const path=new T.CatmullRomCurve3(pts.map(a=>V(...a)));
 const geo=new T.TubeGeometry(path,100,r,12,false);
 mesh(p,geo,mat(col,true));
 return v=>geo.setDrawRange(0,72*floor(clamp(v)*100));
}
function register(p,x,y,z,col){
 const o=rig(p,x,y,z);
 box(o,30,2,3,col);box(o,2,30,3,col);
 return o;
}
function stamp(p,x,y,z,w,col){
 const tex=surface(720,110,(c,w,h)=>{
   c.fillStyle=color(col);
   for(let i=0;i<77;i++)c.fillRect(i*9.4,0,2+(i*23%4+i*i*31%3),h);
 });
 return plane(p,w,w*.155,tex,x,y,z);
}
function timecode(t){
 const sec=floor(t);return floor(sec/60)+':'+String(sec%60).padStart(2,'0');
}
let bands;
function spectrum(p,w,h,col,n=64){
 const o=rig(p);
 const bars=Array.from({length:n},(_,i)=>box(o,w/n*.52,1,.85,col,((i+.5)/n-.5)*w));
 return function(t,x,y,z,weight=1){
   o.position.set(x,y,z);
   const frame=bands[min(bands.length-1,max(0,round(t*60)))];
   bars.forEach((b,i)=>{
     const d=abs(i+.5-n/2)/(n/2);
     b.scale.y=h*(.068+weight*frame[floor(d*32)]*pow(cos(d*PI/2),1.12));
   });
 };
}
function clock(p,w,h,m){
 const tex=surface(2048,126,()=>{});
 tex.generateMipmaps=false;tex.minFilter=T.LinearFilter;
 const o=plane(p,w,h,tex);
 let last=-1;
 return (t,x,y,z,scale=1)=>{
   o.scale.set(w*scale,h*scale,1);o.visible=scale>.001;
   o.position.set(x,y,z);
   const val=t;
   if(last===floor(val*60))return;
   last=floor(val*60);
   const c=tex.image.getContext('2d');
   c.clearRect(0,0,2048,126);
   c.fillStyle='#545456';c.beginPath();c.roundRect(22,13,2004,20,10);c.fill();
   const stop=22+2004*val/126;
   c.fillStyle='#f3f3f3';c.beginPath();c.roundRect(22,13,stop-22,20,10);c.fill();
   c.beginPath();c.arc(stop,23,22,0,TAU);c.fill();
   c.font=(m?'65px':'48px')+' Arial';c.textAlign='left';c.fillStyle='#cecece';c.fillText(timecode(val),16,114);
   c.textAlign='right';c.fillText('−'+timecode(126-val),2032,114);tex.needsUpdate=true;
 };
}
const shots=[];
function shot(start,stop,make){
 const o=rig();const update=make(o);
 shots.push({o,start,stop,update});
}

// O reflexo se move com a câmera. As divisões das janelas ficam presas à fachada.
const optical=new T.ShaderMaterial({
 vertexShader:`varying vec3 N,P,L;
 void main(){
   vec4 p=modelMatrix*vec4(position,1.);
   P=p.xyz;L=position;
   N=normalize(vec3(vec4(normalMatrix*normal,0.)*viewMatrix));
   gl_Position=projectionMatrix*viewMatrix*p;
 }`,
 fragmentShader:`varying vec3 N,P,L;
 float strip(float x,float width,float feather){return 1.-smoothstep(width,width+feather,abs(x));}
 vec3 studio(vec3 d){
   float a=d.x+.47*d.y+.18*d.z;
   vec3 c=mix(vec3(.003,.012,.065),vec3(.05,.40,.94),smoothstep(-.67,.75,d.y));
   c=mix(c,vec3(.60,.87,1.),strip(a+.44,.025,.23));
   c=mix(c,vec3(.60,.58,1.),strip(a-.82,.02,.21));
   c+=vec3(.39,.81,1.)*(strip(a+.62,.009,.015)+.7*strip(d.y-.51,.04,.23));
   c+=vec3(1.)*strip(a-.26,.035,.035);
   c*=.22+.78*smoothstep(-.1,.14,abs(d.y+.27));
   return c;
 }
 void main(){
   vec3 n=normalize(N),v=normalize(cameraPosition-P);
   vec3 r=reflect(-v,n);
   vec3 refr=refract(-v,n,.69);
   float F=pow(1.-abs(dot(n,v)),3.);
   vec3 sheen=studio(r);
   vec3 c=mix(.67*studio(refr)+vec3(.002,.044,.112),sheen,.42+.55*F);
   float opacity=.91;
   #ifdef FACADE
     float front=step(abs(L.x)/212.5,abs(L.z)/119.);
     float along=mix(L.z,L.x,front);
     float cell=along/mix(47.6,47.22,front)+.5;
     float pane=abs(fract(cell)-.5);
     float seed=fract(sin(floor(cell)*7.17+41.)*17.23);
     float h=(L.y+48.)/96.;
     float ceiling=clamp(h+.32*v.y,0.,1.);
     vec3 interior=mix(vec3(.001,.009,.029),vec3(.009,.058,.18),seed);
     interior+=vec3(.105,.38,.71)*strip(ceiling-.84,.013,.027)*step(.35,seed);
     interior*=.26+.74*smoothstep(.03,.12,abs(fract(cell+.34*v.x+.09)-.5));
     c=mix(interior,sheen,.26+.19*seed+.25*F);
     c+=vec3(.068,.39,.93)*strip(r.x+r.y*.69+.022,.016,.175);
     c*=.50+.56*smoothstep(.0,.36,h);
     c=mix(c,vec3(.006,.02,.04),smoothstep(.448,.48,pane));
     c+=vec3(.68,.87,1.)*strip(pane-.454,.002,.013);
     c+=vec3(.36,.58,.79)*strip(h-.15,.002,.014);
     if(abs(L.y)>46.)c=studio(r)*.73+vec3(.012,.03,.07);
     c+=vec3(.62,.81,1.)*strip(abs(L.y)-45.5,.32,1.6);
     opacity=.986;
   #endif
   c+=F*vec3(.84,.95,1.);
   gl_FragColor=vec4(c,opacity);
 }`,
 transparent:true
});
const facade=optical.clone();
facade.defines={FACADE:1};
facade.transparent=false;
const orbit=new T.TorusGeometry(1,.196,36,112);
function glassRing(p,x,y,z,r){
 const o=rig(p,x,y,z);
 mesh(o,orbit,optical).scale.setScalar(r);return o;
}
const skybox=mesh(scene,new T.PlaneGeometry(2,2),new T.ShaderMaterial({
 uniforms:{time:{value:0},day:{value:0}},
 vertexShader:`varying vec2 v;void main(){v=uv;gl_Position=vec4(position.xy,.9999,1.);}`,
 fragmentShader:`varying vec2 v;uniform float time,day;
 void main(){
    vec2 p=v-.5;
    float a=p.x+.41*p.y+.14*sin(time*.64);
    float broad=exp(-5.*dot(p,p));
    float band=exp(-25.*a*a);
    vec3 dark=vec3(.001,.002,.006)+broad*vec3(.007,.021,.053)+vec3(.013,.034,.067)*band;
    dark+=vec3(.018,.007,.045)*smoothstep(.13,.89,p.x-p.y);
    vec3 light=mix(vec3(.66,.77,.92),vec3(.948,.968,1.),broad+.33*band);
    gl_FragColor=vec4(mix(dark,light,day),1.);
 }`,
 depthWrite:false,depthTest:false
}));
skybox.frustumCulled=false;skybox.renderOrder=-100;
function tower(stage){
 const base=mesh(stage,new RoundedBoxGeometry(1280,32,735,3,14),optical,0,-447,5);
 const plate=new RoundedBoxGeometry(425,96,238,3,7);
 const floors=Array.from({length:8},(_,i)=>{
   const floor=rig(stage);
   mesh(floor,plate,facade);
   const back=i===7?cut('main',22,63,402,54):i===0?cut('main',573,623,445,111):cut('main',13,278+(6-i)*72,425,72,12);
   plane(floor,425,96,back,0,0,-119.5).rotation.y=PI;
   box(floor,424,3,237,ice,0,46,0);
   box(floor,424,2,237,0x10274a,0,-46,0);
   return floor;
 });
 const spin=star(stage,-344,235,-225,206,blue);
 const corner=bracket(stage,236,-9,-240,485,932,42,blue);
 const dart=arrow(stage,-556,18,154,209,sky);
 const fwd=arrow(stage,512,-186,-80,184,ink,-48);
 const text=title(stage,'GLASSCLOUD',1240,230,ink,0,297,-450,-2);
 const rule=stripes(stage,-510,-260,-140,130,155,11,ink);
 const sku=stamp(stage,445,-371,15,226,ink);
 const poles=Array.from({length:11},(_,i)=>box(stage,22,1,39,i%2?ink:blue,315+i*28,-430,120));
 const cord=wire(stage,[[-510,-424,138],[-398,-320,275],[-230,-198,291],[251,-223,240],[477,-56,-94],[380,46,-311],[-166,48,-310]],11,blue);
 return t=>{
   const power=hit(t),up=ramp(t,.12,2.5),turn=ramp(t,2.2,4.16),align=ramp(t,3.85,4.91);
   const push=ramp(t,3.98,4.95);
   camera(0,mix(-39+47*up,-152,push),mix(20,119.5,push),
     motion(t,[[0,2060],[.88,1750],[2.42,1640],[3.91,1760],[4.95,304]])-16*power*(1-push),
     (-35+73*up+8*turn)*(1-push),(24-17*up+6*turn)*(1-push),3*sin(t*1.55)*(1-push));
   base.scale.x=.78+.22*spring(t,0,.86);
   floors.forEach((f,i)=>{
     const intro=spring(t,-.41+i*.204,.33+i*.204);
     const flip=ramp(t,2.14+(7-i)*.182,3.10+(7-i)*.182);
     const walk=sin(i*.83+t*2.5)*(1-align);
     f.visible=intro>.008;
     pose(f,(1-intro)*(i%2?-460:460)+walk*8,mix(-377+i*101+(1-intro)*72+flip*i*5,-368+72*i,align),
       sin(i+t*2)*6*(1-align)+sin(flip*PI)*84,(1-intro)*19,
       -180*flip+walk*4+(1-intro)*47,cos(t*1.66+i*.91)*1.5*(1-align)+(1-intro)*8,intro);
     f.scale.y*=1-.25*align;
   });
   text.position.y=253+29*sin(1.9*t)+850*ramp(t,.68,1.58);
   text.scale.x=1240+52*sin(t*1.4);
   spin.scale.setScalar(spring(t,.71,1.73)*(1+power*.08));spin.rotation.z=-t*.81;
   corner.scale.setScalar(spring(t,.71,1.89));corner.rotation.y=.13*sin(2*t);
   pose(dart,-805+342*spring(t,1.52,2.58),32+38*sin(2*t),174,0,0,-8+4*sin(t*4),spring(t,1.54,2.34)*(1-push));
   fwd.scale.setScalar(spring(t,2.09,2.92));
   rule.rotation.z=.08*sin(t*2);rule.scale.setScalar(spring(t,.31,1.55));
   sku.scale.x=226*spring(t,.54,1.25);
   poles.forEach((o,i)=>{o.scale.y=(47+178*(.56+.41*sin(i*.84+t*5))+39*power)*spring(t,.16+i*.055,1+i*.055);o.position.y=-427+o.scale.y/2});
   cord(ramp(t,1.78,3.24)*(1-ramp(t,3.79,4.64)));
 };
}
function panels(stage){
 const app=rig(stage);
 const spec=[];
 function part(x,y,w,h,r,d,off,extra){
   const block=tile(app,w,h,d,r,cut('main',x,y,w,h,r,extra),0x27344c);
   const rim=slab(block,w+1,h+1,2,r,[sky,blue,lilac,ice][spec.length%4]);rim.position.z=-d-2.5;
   spec.push({block,x:x+w/2-578,y:378-y-h/2,off});
   return block;
 }
 const back=slab(app,1156,756,24,29,0x070707);back.position.z=-25;
 part(0,0,1156,49,17,11,[0,111,-50,9,0,-4]);
 part(13,49,425,229,23,12,[-164,59,59,-14,-19,6]);
 for(let i=0;i<6;i++){
   part(13,278+72*i,425,i===5?105:72,12,12,[-193-26*sin(i*1.8),27-i*26,43+28*i,-14-i*2,16+5*sin(i),4-i*1.6]);
 }
 part(450,49,693,85,22,12,[67,48,30,-6,-22,0]);
 const cover=part(450,134,337,343,24,15,[23,12,188,-7,12,-6]);
 part(787,134,356,343,23,13,[113,14,58,6,-19,3]);
 const rail=part(450,477,693,133,18,12,[107,-39,103,7,-4,3]);
 part(450,610,693,133,22,12,[88,-97,151,9,2,3],c=>{
   c.fillStyle='white';c.fillRect(335,22,7,26);c.fillRect(350,22,7,26);
 });
 const update=spectrum(rail,384,39,0xffffff);
 const timer=clock(rail,618,39,false);
 const a=glassRing(stage,731,312,-269,182);
 const b=star(stage,-823,-241,-440,211,blue,4);
 const index=bracket(stage,-326,-8,-146,1060,914,22,blue);
 const side=arrow(stage,-791,172,12,175,white,-30);
 const next=arrow(stage,724,-268,-43,186,sky,42);
 const bars=stripes(stage,734,-367,-74,179,93,7,ice,-10);
 const cross=register(stage,-717,321,113,white);
 const c=wire(stage,[[-1270,422,0],[-859,285,62],[-648,-114,-420],[-333,-480,-200],[515,-525,-68],[725,-14,-185],[840,66,-12],[1270,12,30]],12,0x698ef6);
 return (u,t)=>{
   const land=ramp(u,.12,1.65),explode=ramp(u,2.54,3.67), fly=ramp(u,4.76,6);
   const size=motion(u,[[0,304],[1.55,1650],[2.34,1605],[3.75,2090],[4.69,1940],[6,206]]);
   const cx=motion(u,[[0,-352.5],[.45,-323],[1.62,0],[3.64,12],[4.58,51],[6,74]]);
   const cy=motion(u,[[0,-152],[.73,20],[1.66,0],[3.21,-36],[4.6,-51],[6,86]]);
   const angle=motion(u,[[0,0],[.72,19],[1.83,-9],[2.55,-4],[3.82,33],[4.84,19],[6,0]]);
   camera(cx,cy,fly*188,size-10*hit(t)*(1-fly)*land,angle,(7*ramp(u,0,.49)-11*land+16*explode)*(1-fly),(6*ramp(u,0,.74)-9*land+7*explode)*(1-fly));
   back.position.z=-25-510*explode;
   back.scale.setScalar(1-ramp(u,2.57,3.19));back.visible=explode<.82;
   spec.forEach(({block,x,y,off},i)=>{
     const [dx,dy,dz,rx,ry,rz]=off;
     const p=ramp(u,2.42+i*.026,3.46+i*.035);
     const f=(i-2)*.052;
     const tilt=i>=2&&i<=7?sin(PI*ramp(u,.02+f,.94+f)):0;
     const effect=block===cover?0:ramp(u,4.62+i*.017,5.84);
     const k=p*.65*(block===cover?1-fly:1);
     pose(block,x+dx*p+effect*x*1.7,y+dy*p+effect*y*1.85,
       dz*p+tilt*67+sin(u*2+i)*p*9*(1-fly)-effect*105,
       rx*k+tilt*17+effect*17,ry*k+tilt*7+effect*21,rz*k+tilt*3+effect*5);
   });
   update(t,0,14,1);timer(t,0,-38,1);
   a.rotation.y=.57+.28*sin(t*1.95);a.rotation.x=.45*cos(t);b.rotation.z=t*.61;
   a.position.y=313+48*sin(u*2);side.position.x=-818+35*sin(u*3)-188*ramp(u,4.35,5.21);
   index.rotation.z=.11*sin(u*1.9);next.rotation.z=.82+.23*sin(u*2);
   c(ramp(u,.58,1.96));
   bars.position.y=-364+38*sin(u*3);cross.rotation.z=t;
 };
}
function discScene(stage){
 const disc=rig(stage),label=rig(disc),record=rig(disc);
 const chrome=new T.ShaderMaterial({
   uniforms:{tick:{value:0}},
   vertexShader:`varying vec2 p;void main(){p=position.xy/403.;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`,
   fragmentShader:`
   varying vec2 p;uniform float tick;
   void main(){
     float r=length(p);float a=atan(p.y,p.x)+.23*sin(tick*1.2);
     float sun=pow(abs(sin(2.*a-.54)),13.);
     float m=.24+.18*cos(a*4.-1.)+.039*cos(a*8.);
     vec3 hue=.5+.5*cos(vec3(0.,2.1,4.2)+a*5.+r*3.+tick);
     vec3 metal=vec3(.62,.81,1.)*m+hue*(.091+sun*.67);
     metal+=vec3(.55,.72,.96)*pow(abs(cos(a+.7)),21.);
     metal=mix(metal,vec3(.85,.96,1.),pow(sun,3.));
     if(r>.976||r<.362)metal=vec3(.5,.68,.97)*(.65+.35*cos(4.*a));
     if(abs(r-.97)<.004||abs(r-.917)<.002||abs(r-.35)<.005)metal*=.18;
     if(abs(r-.965)<.0015||r>.996)metal+=.56;
     gl_FragColor=vec4(metal*(.93+.061*sin(950.*r)+.031*cos(372.*r)),1.);
   }`
 });
 mesh(record,new T.RingGeometry(132,403,176),chrome);
 const cover=cut('main',493,168,272,272,136);
 plane(label,272,272,cover,0,0,1);
 const textRing=surface(900,900,(c,w,h)=>{
   c.translate(450,450);c.font='bold 48px Consolas';c.fillStyle='#d2edff';c.textAlign='center';
   const text='GLASSCLOUD   •   APÓLICES + GUKESH [read desc]   •   ';
   for(const ch of text){c.fillText(ch,0,-365);c.rotate(TAU/text.length)}
 });
 const ring=plane(record,270,270,textRing,0,0,2);
 const type=rig(stage,-464,0,-60);
 title(type,'APÓLICES',695,175,white,0,129,0);
 title(type,'+ GUKESH',696,153,sky,0,-59,0);
 title(type,'[read desc]',230,36,ice,-230,-184,0,0,'Consolas');
 title(type,'ELKAY ALTERNATIVE',516,41,white,-51,-278,0,0,'Consolas');
 stamp(type,-220,265,0,246,white);
 const burst=star(stage,773,276,-201,267,blue);
 const a=arrow(stage,-892,-269,-153,175,lilac,29);
 const path=wire(stage,[[-1320,393,-192],[-833,413,-242],[-133,383,-237],[80,-182,-180],[323,-398,-148],[788,-320,-110],[1255,236,-100]],11,blue);
 return (u,t)=>{
   const open=ramp(u,0,1.23),exit=ramp(u,2.18,3);
   camera(0,0,0,motion(u,[[0,207],[1.26,1770],[2.18,1710],[3,529]])-10*hit(t)*open,
     (10*open-9*exit),-6*open+4*exit,4*open-9*exit);
   pose(disc,405*open*(1-exit),-8*open*(1-exit),0,-5*open,8*open*(1-exit),0);
   label.rotation.z=-.42*open;
   record.rotation.z=-u*1.33;
   ring.scale.setScalar(270*ramp(u,.15,.65));
   chrome.uniforms.tick.value=u;
   type.position.x=-1220+778*open-725*exit;
   type.rotation.z=.032*sin(2.9*u);
   burst.rotation.z=-u*.8;
   a.position.x=-969+22*sin(t*3);
   path(ramp(u,.3,1.8));
 };
}

// Os dois layouts têm a mesma borda. Durante a dobra, o texto mantém a proporção.
function compactPlayer(p){
 const material=new T.ShaderMaterial({
   uniforms:{
     mini:{value:cut('mini',0,0,504,320,40)},
     island:{value:cut('island',0,0,302,68,34)},
     fold:{value:0}
   },
   vertexShader:`varying vec2 v;void main(){v=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}`,
   fragmentShader:`varying vec2 v;uniform sampler2D mini,island;uniform float fold;
   void main(){
     vec2 small=vec2(906.,204.),big=vec2(1008.,640.);
     vec2 size=mix(big,small,fold);
     vec2 p=(v-.5)*size;
     float radius=mix(82.,102.,fold);
     vec2 q=abs(p)-size*.5+radius;
     float d=length(max(q,vec2(0.)))+min(max(q.x,q.y),0.)-radius;
     if(d>0.)discard;
     vec3 a=texture2D(mini,.5+(p+vec2(0.,132.*fold))/big).rgb;
     a*=mix(1.-smoothstep(0.,.21,fold),1.,smoothstep(-28.,18.,p.y));
     vec3 b=texture2D(island,.5+(p-vec2(0.,72.*(1.-fold)))/small).rgb;
     vec3 c=a*(1.-smoothstep(.18,.455,fold))+b*smoothstep(.455,.70,fold);
     gl_FragColor=vec4(c+vec3(.26,.47,.75)*smoothstep(-2.,0.,d),1.);
   }`
 });
 const front=plane(p,1008,640,material);
 return f=>{
   material.uniforms.fold.value=f;
   front.scale.set(mix(1008,906,f),mix(640,204,f),1);
   return front.scale.y;
 };
}
function visualizer(stage){
 const bars=Array.from({length:64},(_,i)=>{
   const unit=rig(stage);
   const bar=box(unit,13,1,64,0x7cc9fe,0,0,0,true);
   const front=box(unit,13,1,2,0xffffff,0,0,33);
   const bottom=box(unit,13,1,3,i%2?sky:blue,0,0,-33);
   return {unit,bar,front,bottom};
 });
 const rail=tile(stage,1420,272,33,44,cut('main',450,477,693,133,23),blue);
 const buttons=tile(stage,1420,272,27,44,cut('main',450,610,693,133,22,c=>{
   c.fillStyle='white';c.fillRect(335,22,7,26);c.fillRect(350,22,7,26);
 }),0x27272a);
 const timer=clock(rail,1267,80,false);
 const word=title(stage,'FREQUÊNCIA',1500,189,0xf4f2ec,0,450,-230);
 const next=arrow(stage,736,-83,45,220,lilac,155);
 const knot=star(stage,-835,276,38,165,sky,5);
 const rec=bracket(stage,8,0,-252,1740,909,21,blue);

 return (u,t)=>{
   const land=ramp(u,.63,2.34);
   camera(0,100-110*land,0,motion(u,[[0,923],[1.13,1550],[2.46,1890],[3,1750]]),-51+63*land,21-20*land,-14+18*land);
   const levels=bands[round(t*60)];
   bars.forEach(({unit,bar,front,bottom},i)=>{
     const d=abs(i-31.5)/32;
     const stagger=ramp(u,.65+.21*d,1.72+.21*d);
     const extra=1-stagger;
     const height=mix(689,89,stagger)*(.087+levels[floor(d*32)]*pow(cos(d*PI*.5),1.02));
     pose(unit,(i-31.5)*mix(24,12.25,stagger),mix(79,139,stagger)+91*sin(i*.163+u*3)*extra,extra*145*cos(i*.185+u*3)+4,
       extra*23*sin(i*.19+u*4),extra*23*cos(i*.35),0);
     bar.scale.y=front.scale.y=bottom.scale.y=height;
     bar.scale.x=front.scale.x=bottom.scale.x=mix(13,6.1,stagger);
   });
   const a=spring(u,1.26,2.49),b=spring(u,1.39,2.62);
   pose(rail,0,-722+837*a,-83+82*a,52*(1-a),-36*(1-a),-12*(1-a));
   pose(buttons,84*(1-b),-868+680*b,-130+142*b,-33*(1-b),22*(1-b),7*(1-b));
   timer(t,0,-77,2);
   word.position.y=753-371*land;
   knot.rotation.z=u*2;knot.position.y=345-189*land;
   next.position.z=77+43*sin(t*5);rec.rotation.z=u*.06;
 };
}
function girder(parent,x,y,z,length,width,n,rotation=0){
 const o=rig(parent,x,y,z,0,0,rotation);
 for(const s of [-1,1]){
   for(const d of [-1,1])box(o,13,length,13,sky,d*width/2,0,s*width/2,true);
   for(let i=0;i<n;i++){
     const cy=length*((i+.5)/n-.5),h=length/n;
     const brace=box(o,8,Math.hypot(width,h),8,blue,0,cy,s*width/2,true);
     brace.rotation.z=(i%2===0?-1:1)*Math.atan(width/h);
     const side=box(o,8,Math.hypot(width,h),8,blue,s*width/2,cy,0,true);
     side.rotation.x=(i%2?1:-1)*Math.atan(width/h);
     box(o,width,7,7,sky,0,cy+h/2,s*width/2,true);
   }
 }
 return o;
}
function hoist(stage){
 girder(stage,577,-105,-255,1270,145,10);
 girder(stage,127,427,-255,2160,89,18,90);
 const mini=rig(stage);
 const card=compactPlayer(mini);
 const timer=clock(mini,890,74,true);
 const lines=[-1,1].map(i=>box(stage,4,1,4,white));
 const sun=star(stage,-549,219,-246,279,blue);
 const b=bracket(stage,-313,-93,-424,1036,721,83,sky);
 const fl=arrow(stage,547,-213,170,211,lilac,134);
 const accent=glassRing(stage,323,60,-475,261);
 const bar=stamp(stage,-654,-358,45,190,white);
 const hint=title(stage,'CTRL + M',391,86,ink,0,-436,50,-1,'Consolas',ice);
 const hint2=title(stage,'CTRL + I',371,80,white,0,-245,72,1,'Consolas',blue);
 const stroke=stripes(stage,-657,-40,41,100,161,12,white);
 const cable=wire(stage,[[-1210,-273,-45],[-819,32,76],[-736,-243,-126],[-81,-466,-372],[472,290,-336],[840,354,-250]],12,blue);

 return (u,t)=>{
   const land=spring(u,-.29,1.44),fold=ramp(u,2.55,3.56),go=ramp(u,4.79,5.76);
   const drift=sin(u*2.3)*(1-go);
   camera(-92+59*land-39*go,23*drift*(1-go)-13*go,0,motion(u,[[0,1560],[.79,2100],[1.74,1920],[2.62,1740],[3.19,1870],[4.39,1565],[5.03,1540],[5.86,1000]])-20*hit(t),
      motion(u,[[0,-44],[1.45,-20],[2.6,10],[3.56,30],[4.94,-8],[6,0]]),7*cos(u*1.42)*(1-go),-7+8*land+4*fold-5*go);
   const scale=1-.022*sin(fold*PI);
   pose(mini,-72+sin(u*2.36)*37*(1-go),699*(1-land)-56+43*fold+16*drift,0,4*sin(u*2.26)*(1-go),-6*drift,7*(1-land)+2*sin(2.51*u)*(1-go),scale);
   const height=card(fold);
   timer(t,0,-91-84*fold,1,1-ramp(fold,0,.34));
   mini.updateMatrixWorld(true);
   for(const [i,line] of lines.entries()){
     const side=2*i-1;
     const end=mini.localToWorld(V(side*351,height*.49,-10));
     const start=V(side*355-99,423,-255);
     line.position.copy(end).lerp(start,.5);line.scale.y=end.distanceTo(start);
     line.quaternion.setFromUnitVectors(V(0,1,0),start.sub(end).normalize());
   }
   hint.visible=fold<.35;hint.scale.y=86*max(.0001,1-ramp(fold,0,.35))*spring(u,.37,1.16);
   hint.position.x=mini.position.x;
   hint2.visible=fold>.48;hint2.scale.y=80*max(.0001,ramp(fold,.48,.98))*(1-.25*go);hint2.position.x=mini.position.x;
   sun.rotation.z=-u*1.21;accent.rotation.y=.67+.52*sin(u*1.1);accent.rotation.x=.52*cos(u);
   stroke.rotation.z=sin(u*2)*.43;fl.position.y=-211+drift*23;
   cable(ramp(u,.43,2.38));b.rotation.z=-.13*cos(u);bar.rotation.z=.09*drift;
 };
}
function end(stage){
 const lock=rig(stage);
 const chars=Array.from('GLASSCLOUD',(s,i)=>title(lock,s,i===1||i===6?98:131,237,white,0,0,0));
 const bar=box(lock,1377,13,3,white,0,-158,0);
 const credit=title(lock,'ELKAY ALTERNATIVE  /  APÓLICES + GUKESH [read desc]',922,34,white,-181,-204,0,0,'Consolas');
 const line=box(lock,1440,116,16,blue,0,-86,-22);
 const burst=star(lock,663,151,-42,216,blue,6);
 const dart=arrow(lock,-692,-189,39,197,lilac,38);
 const logo=new T.Texture(assets.logo);
 logo.colorSpace=T.SRGBColorSpace;logo.needsUpdate=true;
 const cloud=plane(lock,274,205,logo,-572,214,36);
 const code=stamp(lock,581,-209,5,212,white);
 register(stage,-828,400,-36,white);register(stage,828,-400,-36,white);
 return (u,t)=>{
   const fit=ramp(u,0,.94);
   camera(0,0,0,1665-162*(1-fit)+53*sin(u*1.44),-8*(1-fit),5*(1-fit),4*(1-fit));
   pose(lock,0,0,0,0,0,1.2*sin(u*1.07)+1);
   let x=-680;
   chars.forEach((o,i)=>{
     const s=spring(u,-.10+i*.044,.71+i*.044);
     const w=o.scale.x;
     o.position.set(x+w/2,(1-s)*112*(i%2?1:-1),(1-s)*211);x+=w+13;
     o.rotation.x=(1-s)*.62;
   });
   line.scale.x=1440*spring(u,.41,1.47);bar.scale.x=1377*spring(u,.55,1.52);
   burst.scale.setScalar(spring(u,.42,1.39));burst.rotation.z=-u*1.1;
   dart.scale.setScalar(spring(u,.58,1.39));dart.position.x=-724+18*sin(u*5);
   const h=spring(u,.63,1.43);
   credit.scale.y=h*34;code.scale.y=33*h;
   cloud.scale.set(274*h,205*h,1);cloud.rotation.z=.15*cos(u*3);
 };
}
const target=()=>new T.WebGLRenderTarget(W,H,{samples:4,colorSpace:T.SRGBColorSpace});
const buffers=Array.from({length:3},target);
const from=target(),to=target(),eye=new T.OrthographicCamera(-1,1,1,-1,0,1);
const vertexShader=`varying vec2 v;void main(){v=uv;gl_Position=vec4(position.xy,0.,1.);}`;
const blendScene=new T.Scene();
const blend=new T.ShaderMaterial({
 uniforms:{oldFrame:{value:from.texture},newFrame:{value:to.texture},pos:{value:0},mode:{value:0}},
 vertexShader,
 fragmentShader:`varying vec2 v;
 uniform sampler2D oldFrame,newFrame;uniform float pos,mode;
 void main(){
    vec2 offset=v-.5;
    float radius=length(offset*vec2(1.7778,1.));
    float phase=sin(3.14159*pos);
    float edge=mode<.5 ? radius+0.09-1.21*pos : v.y+.17*v.x+.1-1.39*pos;
    vec2 direction=mode<.5?offset:vec2(.09,.34);
    float lens=phase*exp(-33.*edge*edge);
    vec3 before=texture2D(oldFrame,v-direction*.36*lens).rgb;
    vec3 after=texture2D(newFrame,v+direction*.18*lens).rgb;
    vec3 c=mix(before,after,1.-smoothstep(-.075,.075,edge));
    c+=vec3(.019,.09,.21)*lens+vec3(.58,.86,1.)*phase*exp(-6000.*edge*edge);
    if(mode>1.5){
      vec2 p=vec2(abs(offset.x)*1.77778,offset.y);
      p.x=max(p.x-.54,0.);
      float d=length(p)-mix(.09,.69,pos);
      float reveal=1.-smoothstep(-.021,.021,d);
      vec3 glass=vec3(.001,.004,.014)+vec3(.02,.09,.18)*exp(-24.*abs(d));
      vec3 inside=mix(glass,texture2D(newFrame,v).rgb,smoothstep(.35,.98,pos));
      c=mix(texture2D(oldFrame,v).rgb,inside,reveal*smoothstep(0.,.12,pos));
      c+=vec3(.36,.73,1.)*phase*exp(-50000.*d*d);
    }
    gl_FragColor=vec4(c,1.);
 }`,
 depthTest:false,depthWrite:false
});
const screen=new T.PlaneGeometry(2,2);
mesh(blendScene,screen,blend);
const post=new T.Scene();
const finish=new T.ShaderMaterial({
 uniforms:{a:{value:null},b:{value:null},c:{value:null},tick:{value:0}},
 vertexShader,
 fragmentShader:`varying vec2 v;
 uniform sampler2D a,b,c;uniform float tick;
 void main(){
   vec3 rgb=(texture2D(a,v).rgb+texture2D(b,v).rgb+texture2D(c,v).rgb)/3.;
   float grain=fract(52.9829189*fract(dot(gl_FragCoord.xy+vec2(tick*11.001,tick),vec2(.06711056,.00583715))))-.5;
   vec3 outc=sRGBTransferOETF(vec4(rgb,1.)).rgb;
   outc+=grain*(.019+.012*outc.g);
   gl_FragColor=vec4(outc,1.);
 }`,
 depthTest:false,depthWrite:false
});
mesh(post,screen,finish);
function draw(index,t,output){
 const shot=shots[index];
 for(const s of shots)s.o.visible=s===shot;
 shot.update(index===4?t-shot.start:max(0,min(shot.stop-shot.start,t-shot.start)),t);
 renderer.setRenderTarget(output);
 renderer.render(scene,cam);
}
function render(t,output){
 skybox.material.uniforms.time.value=t;
 skybox.material.uniforms.day.value=1-ramp(t,3.89,5.24);
 // As duas primeiras passagens compartilham o enquadramento do último quadro.
 for(let i=3;i<shots.length;i++){
   const delta=t-shots[i].start;
   if(abs(delta)<.325){
     draw(i-1,t,from);draw(i,t,to);
     blend.uniforms.pos.value=ramp(delta,-.325,.325);
     blend.uniforms.mode.value=i-3;
     renderer.setRenderTarget(output);renderer.render(blendScene,eye);
     return;
   }
 }
 draw(shots.findIndex(s=>t<s.stop),t,output);
}
window.ready=(async()=>{
 await Promise.all(['main','mini','island','logo'].map(async name=>{
   const img=new Image();img.src='/'+name+'.png';await img.decode();assets[name]=img;
 }));
 bands=await(await fetch('/levels.json')).json();
 if(bands.length!==1552||bands.some(row=>row.length!==32))throw Error('Espectro fora da grade de 60 fps');
 shot(0,4.95,tower);shot(4.95,10.95,panels);shot(10.95,13.95,discScene);
 shot(13.95,16.95,visualizer);shot(16.95,22.95,hoist);shot(22.95,26,end);
 window.seek=(t,preview=false)=>{
   const samples=preview?1:3;
   for(let i=0;i<samples;i++)render(t+(i+.5)/samples/100,buffers[i]);
   ['a','b','c'].forEach((key,i)=>finish.uniforms[key].value=buffers[i%samples].texture);
   finish.uniforms.tick.value=floor(t*60);
   renderer.setRenderTarget(null);renderer.render(post,eye);
 };
 return bands.length;
})();
