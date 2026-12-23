// Offline spell sound design. Run with node after spells.mjs. Requires ffmpeg on PATH.
import {decode,save,finish,layer,sound,rate,tau,rand} from './soundDesign.mjs';
const {sin,exp,min}=Math;
const read=name=>decode('AssetReview/SpellAudio/Takes/'+name+'.mp3');
const voices=[
 ['Briarheart','Root',82,[1,1.49,2,3,4.03],.14,.1,.84,.28],
 ['Moonstring','String',146,[1,2,3.01,4,6.01],.049,.08,.83,.10],
 ['Stormcall','Arc',60,[1,2,3.02,5,8],.02,0,.82,.34],
 ['Sunspire','Flare',72,[1,1.5,2,2.01,3],.024,.014,.94,.37],
 ['Winterbell','Rime',196,[1,1.5,2.01,3.02,5.08],0,.08,.89,.24]
];
for(const [i,[name,attack,root,tones,trim,lead,pitch,weight]] of voices.entries()){
 const release=read(attack),impact=read(name);
 // Every partial and modulation completes an integer number of cycles over 3s.
 let low=0,mid=0;
 const charge=sound(3,t=>{
   const p=t*tau/3;
   low+=.024*(rand()-low);
   mid+=.32*(rand()-mid);
   const wobble=sin((i===2?43:7)*p+.6*sin(4*p));
   const air=low*(i===3?1.7:.58)+mid*(i===2?.15:.047);
   return air*(.74+.26*wobble)*min(1,t*30,(3-t)*30)+[.42,.38,.53,.26,.15][i]*tones.reduce((v,h,j)=>
     v+(.19/(1+j*.55))*(.76+.24*sin((j+3)*p+j))*sin(Math.round(root*h*3)*p+j+.64*wobble+.72*sin(p*(j+2))),0);
 });
 // A periodic overlap keeps the texture seamless on long holds.
 const texture=read(['Briarheart','Rime','Arc','Sunspire','Winterbell'][i]);
 for(let j=0;j<6;j++){
   const lobe=new Float32Array(rate);
   layer(lobe,texture,0,.44+.12*rand(),[.24,.12,.08,.26,.21][i],[.41,.14,.08,.29,.08][i]);
   for(let k=0;k<rate;k++)charge[(k+j*rate/2)%charge.length]+=lobe[k]*sin(Math.PI*k/rate)**2;
 }
 save(name+'Charge',charge,.123);
 const shot=sound(1.22,t=>{
   const bend=root*(1.08*t+.023*(1-exp(-t*50)));
   return [.04,.12,.07,.08,.11][i]*(.28*sin(tau*bend)+.11*sin(tau*bend*1.51)+.095*sin(tau*2*bend))*exp(-t*8);
 });
 if(i===0){
   layer(shot,release,0,.8,.87,.24);
   layer(shot,read('Rime'),.012,.55,.47,.10);
 } else layer(shot,release,0,pitch,.92,lead);
 if(i===2)layer(shot,release,.091,1.33,.45,.07);
 if(i===1)layer(shot,read('Rime'),.026,1.34,.26,.09);
 finish(shot);
 save(name+'Cast',shot,i===4?.24:.193);
 const hit=sound(2.55,t=>{
   const p=tau*((i===1?82:48+i*3)*t+1.17*(1-exp(-t*38)));
   const sub=weight*(sin(p)+.34*sin(2*p))*exp(-t*5.2);
   let tail=0;
   for(let j=0;j<tones.length;j++){
     const u=t-.028*j;
     if(u>0)tail+=sin(tau*root*tones[j]*u*(i===4?2:1))*(1-exp(-u*44))*exp(-u*(2.7+j*.24));
   }
   return sub+tail*[.037,.052,.017,.019,.065][i];
 });
 layer(hit,impact,0,i===1?.63:.96,1,trim);
 if(i===0)layer(hit,impact,.105,1.53,.32,.31);
 if(i===1){
   let smooth=0;
   for(let j=0;j<hit.length;j++){
     smooth+=.17*(hit[j]-smooth);
     hit[j]=smooth*Math.exp(-j/rate*1.25);
   }
 }
 if(i===4)layer(hit,impact,.114,1.53,.52,.092);
 if(i===2)layer(hit,release,.16,1.19,.42);
 finish(hit);
 save(name+'Hit',hit,.24);
}
