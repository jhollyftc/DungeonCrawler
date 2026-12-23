// Render short mono samples for Unity. Run with Node from the project root.
const fs=require("fs"),rate=44100,TAU=2*Math.PI;
let seed=61573;
function noise(){seed=(Math.imul(1664525,seed)+1013904223)>>>0;return seed/2147483648-1}
function wav(name,duration,fn){
 const n=Math.round(rate*duration),buf=Buffer.alloc(44+2*n);
 buf.write("RIFF");buf.writeUInt32LE(buf.length-8,4);buf.write("WAVEfmt ",8);
 buf.writeUInt32LE(16,16);buf.writeUInt16LE(1,20);buf.writeUInt16LE(1,22);
 buf.writeUInt32LE(rate,24);buf.writeUInt32LE(rate*2,28);buf.writeUInt16LE(2,32);
 buf.writeUInt16LE(16,34);buf.write("data",36);buf.writeUInt32LE(n*2,40);
 for(let i=0;i<n;i++)buf.writeInt16LE(Math.round(27500*Math.tanh(fn(i/rate))*Math.min(1,(n-i)/500)),44+i*2);
 fs.writeFileSync("Assets/Resources/StoneToad/"+name+".wav",buf)
}
const {sin,exp,pow}=Math;
let phase=0,rattle=0,slow=0,air=0;
wav("Croak",.79,t=>{
 slow+=.004*(noise()-slow);air+=.17*(noise()-air);
 const f=76+33*sin(5.3*t)+slow*65+4*sin(47*t);
 phase+=TAU*f/rate;rattle+=TAU*(32-19*t+slow*23)/rate;
 const pulse=.26+.74*pow(.5+.5*sin(rattle),2);
 const swell=Math.min(1,t*14)*Math.min(1,(.79-t)*4);
 let voice=0;
 for(let h=1;h<=14;h++){
 const hz=f*h;
 voice+=sin(phase*h+.14*h*h)*(.38/h+.37*exp(-(((hz-355+88*t)/95)**2))+.13*exp(-(((hz-810+270*t)/130)**2)));
 }
 return swell*pulse*(voice+.39*air);
});
let low=0;
wav("Land",.41,t=>{
 const n=noise();air+=.28*(n-air);low+=.028*(n-low);
 return Math.min(1,t*350)*(.95*sin(410*t+7*(1-exp(-70*t)))*exp(-21*t)+4*low*exp(-12*t)+air*.79*exp(-14*t)+.22*sin(1600*t+3810*t*t)*exp(-20*t));
});
air=low=0;
wav("Snap",.36,t=>{
 const n=noise();air+=.38*(n-air);low+=.065*(air-low);
 const flick=exp(-((t-.066)**2)/.0017),u=Math.max(t-.115,0);
 return flick*(air*.57+low*1.6+sin(880*t+5100*t*t)*.13)+
  Math.min(u*700,1)*exp(-u*23)*(low*3.1+.62*sin(490*u+13*(1-exp(-93*u)))+air*.67);
});
air=low=0;
wav("Chomp",.44,t=>{
 const n=noise();air+=.43*(n-air);low+=.043*(air-low);
 const thud=sin(345*t+11*(1-exp(-127*t)))*exp(-17*t);
 const crack=(air*2+low*2.7)*exp(-32*t);
 const wet=sin(955*t+36*(1-exp(-51*t)))*exp(-18*t);
 const u=Math.max(0,t-.041);
 return Math.min(1,850*t)*(thud+crack+.34*wet)+Math.min(1,500*u)*(low*3+air*.83)*exp(-19*u);
});
