// Run from the project root after troll.mjs --generate. Mono spatial game assets.
import {execFileSync} from 'node:child_process';
import {mkdirSync} from 'node:fs';
const out='Assets/Art/Characters/CavernTroll/Audio', hz=44100;
mkdirSync(out,{recursive:true});
function ff(...args){return execFileSync('ffmpeg',['-v','error','-y',...args]);}
function take(name,rate=1){
 const buf=ff('-i','AssetReview/TrollVoice/'+name+'.mp3','-af','aresample=44100,asetrate='+Math.round(hz*rate)+',aresample=44100,highpass=f=37','-ac','1','-f','f32le','-');
 const x=new Float32Array(buf.buffer,buf.byteOffset,buf.length/4);
 const peak=x.reduce((n,v)=>Math.max(n,Math.abs(v)),.001);
 return x.slice(Math.max(0,x.findIndex(v=>Math.abs(v)>.072*peak)-420)).map(v=>v/peak);
}
function mix(name,length,...layers){
 const x=new Float32Array(Math.ceil(hz*length));
 for(let [src,gain,at=0] of layers){
  for(let i=0,k=Math.floor(at*hz);i<src.length&&k<x.length;i++,k++)x[k]+=src[i]*gain;
 }
 let peak=0;
 for(let i=0;i<x.length;i++){
   x[i]=Math.tanh(x[i]*1.6)*Math.min(1,i/96,(x.length-i)/2350);
   peak=Math.max(peak,Math.abs(x[i]));
 }
 execFileSync('ffmpeg',['-v','error','-y','-ar','44100','-ac','1','-f','f32le','-i','-',out+'/'+name+'.wav'],{input:Buffer.from(x.map(v=>v*.815/peak).buffer)});
}
// Pitch drop, short overtone on impact and a diffuse, delayed stone return.
for(let i=0;i<5;i++){
 const body=take('StepC',.88+.052*i),stone=take(i%2?'StepB':'StepA',.94-.048*i);
 const bass=Float32Array.from({length:hz*.57},(_,k)=>{
  let t=k/hz,p=2*Math.PI*((47+i*2)*t+1.5*(1-Math.exp(-45*t)));
  return Math.exp(-9*t)*(Math.sin(p)+.48*Math.sin(1.92*p)+.29*Math.sin(3.22*p));
 });
 mix('Stride'+i,.86,[body,.79],[stone,i%2?.32:.23],[bass,.55,.006],[body,.14,.103],[stone,.044,.165]);
 if(i<2)mix(i?'Slam':'Stomp',1.38,[body,.85],[bass,.62],[stone,.73],[take('Rock',.84),.64,.035],[body,.34,.155],[stone,.18,.233]);
}
for(const name of ['Alert','Idle','Hurt','Death','Throw','Rock']){
 let x=take(name,name==='Rock'?1:.94);
 mix(name,x.length/hz+.16,[x,.84],[take(name,.77),.33,.027],[x,.095,.109]);
}
mix('Attack',.91,[take('Alert',.85),.6],[take('Throw',1.08),.48]);
mix('Heave',1.12,[take('Throw',.86),.68],[take('Alert',1.16),.35,.14]);
mix('Fall',1.52,[take('StepC',.7),.75],[take('Rock',.72),.5,.025],[take('StepA',.68),.66,.143]);



