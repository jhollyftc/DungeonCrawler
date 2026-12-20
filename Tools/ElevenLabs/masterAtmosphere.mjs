// Run from the project root after atmosphere.mjs. Keep originals out of Assets.
import {execFileSync,spawnSync} from 'node:child_process';
import {mkdirSync} from 'node:fs';
const dest='Assets/Resources/DungeonAtmosphere';
mkdirSync(dest,{recursive:true});
const takes='AssetReview/HauntAudio/Takes/';
const archive='Logs/CreatureTakes/';
function render(name,file,fx,target=-23,channels=1){
 const args=['-hide_banner','-i',file,'-ac',String(channels),'-ar','44100'];
 const stats=spawnSync('ffmpeg',[...args,'-af',fx+',volumedetect','-f','null','-'],{encoding:'utf8'}).stderr;
 const rms=Number(stats.match(/mean_volume: ([\d.-]+)/)?.[1]), peak=Number(stats.match(/max_volume: ([\d.-]+)/)?.[1]);
 const gain=Math.min(target-rms,-3-peak);
 if(!Number.isFinite(gain))throw Error(file);
 execFileSync('ffmpeg',[...args,'-loglevel','error','-y','-af',fx+',volume='+gain+'dB','-c:a','pcm_s16le',dest+'/'+name+'.wav']);
 console.log(name, (rms+gain).toFixed(1), (peak+gain).toFixed(1));
}
for (const [name,fx] of Object.entries({
 Wisp:'highpass=f=160,lowpass=f=5500,afade=t=in:d=0.32,afade=t=out:st=3.7:d=0.86',
 Passing:'highpass=f=85,lowpass=f=3300,afade=t=in:d=0.16,afade=t=out:st=1.44:d=0.43',
 Skull:'highpass=f=95,lowpass=f=3200,afade=t=in:d=0.18,afade=t=out:st=3.1:d=0.55,adelay=420:all=1',
 Sigil:'highpass=f=200,lowpass=f=3900,afade=t=in:d=0.26,afade=t=out:st=3.1:d=0.59',
 BehindStone:'highpass=f=60,lowpass=f=570,lowpass=f=850,afade=t=in:d=0.34,afade=t=out:st=3:d=0.7',
 Unseen:'highpass=f=87,lowpass=f=1800,afade=t=in:d=0.04,afade=t=out:st=3.6:d=0.62'
}))render(name,takes+name+'.mp3',fx);
for(const name of ['Throne','Exit','Crypt']){
 const file=archive+'Bed_'+name+'.mp3';
 const length=Number(execFileSync('ffprobe',['-v','error','-show_entries','format=duration','-of','csv=p=0',file]));
 render(name,file,'highpass=f=49,lowpass=f=4700,afade=t=in:d=0.24,afade=t=out:st='+(length-.38)+':d=0.30',-30,2);
}
