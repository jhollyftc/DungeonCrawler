// Offline mastering. Inputs are the selected ElevenLabs takes under AssetReview/Gore.
import { execFileSync } from 'node:child_process';
import { mkdirSync } from 'node:fs';
const src='AssetReview/Gore/Takes/';
const output='Assets/Audio/SoundFiles/CombatGore/';
mkdirSync(output,{recursive:true});
const run=(...args)=>execFileSync('ffmpeg',['-loglevel','error','-y',...args]);
const offsets={Tear:[.208,.064,.101,.15],Chop:[.02,.055,.039,.048],Rupture:[.126,.026,.05,.021],Pierce:[.022,.045,.022,.018]};
const level={Tear:-21,Chop:-19.8,Rupture:-19.2,Pierce:-21};
import {spawnSync} from 'node:child_process';
function meter(file){
 const str=spawnSync('ffmpeg',['-hide_banner','-nostats','-i',file,'-af','apad=pad_dur=0.4,ebur128=peak=true:framelog=verbose','-f','null','-']).stderr.toString();
 return [+str.match(/I:\s+([-\d.]+) LUFS/)[1],+str.match(/Peak:\s+([-\d.]+) dBFS/)[1]];
}
for(const [kind,starts] of Object.entries(offsets))for(let j=0;j<4;j++){
 const file=kind+(j+1);
 const out=output+file+'.wav', base='AssetReview/Gore/'+file+'.wav';
 const delay=kind==='Rupture'?246:kind==='Pierce'?137:189;
 const layers=['-i',src+file+'.mp3','-i',src+'Spatter'+(1+(j+1)%4)+'.mp3'];
 const filter='[0:a]atrim=start='+starts[j]+',asetpts=PTS-STARTPTS,afade=in:d=0.004[a];[1:a]atrim=start=0.09,asetpts=PTS-STARTPTS,afade=in:d=0.02,volume='+(kind==='Pierce'?'.22':'.48')+',adelay='+delay+':all=1[b];[a][b]amix=inputs=2:normalize=0,highpass=f=55,areverse,silenceremove=start_periods=1:start_duration=0.01:start_threshold=-52dB:start_silence=0.04,afade=in:d=0.042,areverse';
 run(...layers,'-filter_complex',filter,'-ac','1','-ar','44100','-c:a','pcm_f32le',base);
 let gain=level[kind]-meter(base)[0];
 for(let i=0;i<2;i++){
    run('-i',base,'-af','volume='+gain+'dB,alimiter=limit=.59:attack=2:release=48:level=0:latency=1','-c:a','pcm_s16le',out);
    gain+=level[kind]-meter(out)[0];
 }
 console.log(file,...meter(out));
}