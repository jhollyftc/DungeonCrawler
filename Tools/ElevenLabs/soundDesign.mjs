import {execFileSync} from 'node:child_process';
import {mkdirSync} from 'node:fs';
import {fileURLToPath} from 'node:url';
const path=name=>fileURLToPath(new URL('../../'+name,import.meta.url));

const rate=48000, tau=2*Math.PI, {sin,exp,abs,min,max}=Math;
let seed=491;
const rand=()=>((seed=Math.imul(seed,1664525)+1013904223>>>0)/2147483648-1);
function decode(file){
 const b=execFileSync('ffmpeg',['-v','error','-i',path(file),'-ac','1','-ar',String(rate),'-f','f32le','-']);
 return new Float32Array(b.buffer,b.byteOffset,b.length/4);
}
function save(name,a,level,folder='Spells'){
 const dest=path('Assets/Resources/Feedback/'+folder+'/');
 mkdirSync(dest,{recursive:true});
 let peak=0,sum=0,window=0;
 for(let i=0;i<a.length;i++){
   sum+=a[i]**2-(a[i-9600]||0)**2;
   window=max(window,sum);
 }
 const gain=level/Math.sqrt(window/9600);
 for(let i=0;i<a.length;i++){
   a[i]=.91*Math.tanh(a[i]*gain/.91);
   peak=max(peak,abs(a[i]));
 }
 console.log(name,peak.toFixed(2));
 execFileSync('ffmpeg',['-y','-v','error','-f','f32le','-ar',String(rate),'-ac','1','-i','-','-c:a','pcm_s16le',dest+name+'.wav'],{input:a});
}
function sound(seconds,fn){
 return Float32Array.from({length:rate*seconds},(_,i)=>fn(i/rate,i));
}
function layer(a,b,start,pitch,level,cut=0){
 let peak=0;
 for(const x of b)peak=max(peak,abs(x));
 for(let i=Math.floor(start*rate);i<a.length;i++){
   const k=(i-start*rate)*pitch+cut*rate,j=Math.floor(k);
   if(j>=0&&j+1<b.length)a[i]+=level/peak*(b[j]+(k-j)*(b[j+1]-b[j]));
 }
}
function finish(a){
 // Short stone reflections and tapered endpoints.
 for(const [delay,gain] of [[2323,.133],[3559,-.112],[5713,.091],[9209,.064],[13517,-.044]])
   for(let i=delay;i<a.length;i++)a[i]+=a[i-delay]*gain;
 for(let i=0;i<a.length;i++)a[i]*=min(1,i/95,(a.length-i)/6000);
}
export {decode,save,finish,layer,sound,rate,tau,rand};
