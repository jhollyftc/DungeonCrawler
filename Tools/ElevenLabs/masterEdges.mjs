// Render short overlays for the combat mixer from the game's own recordings.
import {decode,save,finish,layer,sound,rate,tau,rand} from './soundDesign.mjs';
const {sin,exp,min,max}=Math;
const spell=n=>decode('Assets/Resources/Feedback/Spells/'+n+'.wav');
const fx=n=>decode('Assets/Audio/SoundFiles/'+n+'.wav');
const lash=fx('CreatureLibrary/Slime_Lash_2'), tear=fx('CombatGore/Tear3');
const ice=spell('WinterbellHit'), air=spell('WinterbellCast');
const sets=[
 ['Ember',spell('SunspireCast'),1.46,spell('SunspireHit'),1.33,69],
 ['Rime',air,1.32,ice,1.48,580],
 ['Volt',spell('StormcallCast'),1.48,spell('StormcallHit'),1.5,122],
 ['Tithe',tear,.82,fx('CombatGore/Pierce1'),.79,88],
 ['Venom',air,.89,fx('CreatureLibrary/Slime_Hit_1'),1.33,313],
 ['Fang',lash,1.48,tear,1.46,657],
 ['Thorn',spell('BriarheartCast'),1.31,spell('BriarheartHit'),1.34,132]
];
for(const [name,sweep,speed,contact,pitch,freq] of sets){
 for(const hit of [false,true]){
  let low=0;
  const a=sound(hit?.94:.66,t=>{
   low+=.064*(rand()-low);
   const tail=exp(-t*(hit?7:12)),attack=min(1,t*(hit?320:27));
   let v=low*.6;
   if(name==='Tithe')v+=.39*sin(tau*freq*t*(hit?.65+t*.92:1.4-t))+.17*sin(tau*freq*t*2.03);
   if(name==='Rime')v+=.21*sin(tau*freq*t)+.12*sin(tau*freq*t*1.51);
   if(name==='Volt')v+=.36*sin(tau*freq*t+1.4*sin(tau*73*t))*(.7+.3*sin(tau*54*t));
   if(name==='Fang'||name==='Venom')v+=.39*rand()*min(1,8*t)*(.7+.3*sin(175*t));
   if(hit)v+=.33*sin(tau*(59*t+.92*(1-exp(-36*t))));
   return v*tail*attack;
  });
  layer(a,hit?contact:sweep,0,hit?pitch:speed,.85);
  if(name==='Venom'||name==='Fang'){
   layer(a,hit?air:tear,.035,name==='Fang'?1.6:1,.43);
   for(let j=0;j<16;j++){
    let k=Math.floor(rate*(.08+.16*(1+rand()))),f=650+415*rand();
    for(let i=0;i<2600;i++)a[k+i]+=.13*sin(tau*f*i/rate*(1+i/1750))*exp(-i/560);
   }
  }
  if(name==='Tithe')layer(a,air.slice().reverse(),0,1.8,.43,.53);
  if(name==='Volt')layer(a,sweep,.114,1.91,.51);
  if(name==='Ember')layer(a,air,0,1.1,.36);
  for(let j=0;j<a.length;j++)a[j]*=exp(-max(0,j/rate-(hit?.22:.11))*6);
  finish(a);
  save(name+(hit?'Hit':'Swing'),a,hit?.208:.168,'Edges');
 }
}
