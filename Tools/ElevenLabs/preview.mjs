import {readFileSync, writeFileSync, existsSync} from 'node:fs';
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
process.chdir(fileURLToPath(new URL('../../',import.meta.url)));
const names = readFileSync('Tools/ElevenLabs/cues.txt','utf8').trim().split(/\r?\n/).map(l=>l.split('|')[0]);
const root='Logs/CreatureTakes/';
const files=names.map(n=>n+'.mp3').concat(['Ogre_Attack_6.wav','Ogre_Attack_7.wav','Ogre_Attack_8.wav']).filter(f=>existsSync(root+f));
const picks='Goblin_Taunt_1 Goblin_Alert_2 Slime_Step_1 Slime_Alert_3 Slime_Lash_1 Skeleton_Alert_1 Skeleton_Step_2 Armed_Attack_1 Guard_Block_2 Guard_Parry_3 Skeleton_Death_1 Ogre_Taunt_2 Ogre_Attack_6 Ogre_Slam_1 Ogre_Death_2 Vine_Attack_1 Kobold_Alert_2'.split(' ');
const args=['-v','error','-y'];
const chain=[];
for(const [i,name] of picks.entries()){
  args.push('-i','Assets/Audio/SoundFiles/CreatureLibrary/'+name+'.wav');
  chain.push('['+i+':a]apad=pad_dur=0.38[c'+i+']');
}
chain.push(picks.map((_,i)=>'[c'+i+']').join('')+'concat=n='+picks.length+':v=0:a=1[out]');
const result=spawnSync('ffmpeg',[...args,'-filter_complex',chain.join(';'),'-map','[out]','-b:a','192k','Logs/Dungeon-Sound-Preview.mp3'],{stdio:'inherit'});
if(result.status!==0)process.exit(1);
writeFileSync(root+'index.html',`<!doctype html><html lang=en><meta charset=utf-8><meta name=viewport content="width=device-width,initial-scale=1"><title>Dungeon Crawler • Sound archive</title>
<style>body{background:#13191d;color:#e7e1d2;max-width:920px;margin:auto;padding:0 20px;font:16px/1.5 system-ui}header{position:sticky;top:0;background:#13191d;padding:22px 0 16px}h1{font:34px Georgia;margin:6px 0}small{color:#daa860;letter-spacing:2px}input,select,button{padding:10px;background:#222c31;border:1px solid #425051;color:inherit;border-radius:5px;font:inherit}input{width:48%}audio{width:100%;margin-top:12px}main{display:grid;grid-template-columns:repeat(auto-fit,minmax(206px,1fr));gap:6px}button{text-align:left;cursor:pointer}button:hover,button.active{background:#704822;color:white}#now{color:#ffca84}</style>
<header><small>DUNGEON CRAWLER &nbsp; / &nbsp; ORIGINAL TAKES</small><h1>Sound archive</h1><input placeholder="Search sounds" aria-label="Search sounds" id=q> <select id=group aria-label="Group"><option value="">All groups</option></select> <span id=total></span>
<audio controls id=player></audio><div id=now>Select a take to listen</div></header><main></main>
<script>const files=${JSON.stringify(files)},q=document.querySelector('input'),group=document.querySelector('select'),main=document.querySelector('main'),player=document.querySelector('audio');player.volume=.45;
for(const g of [...new Set(files.map(f=>f.split('_')[0]))].sort())group.add(new Option(g,g));
function render(){main.replaceChildren();for(const f of files){const title=f.split('.')[0].replaceAll('_',' ');if(!title.toLowerCase().includes(q.value.toLowerCase())||group.value&&!f.startsWith(group.value+'_'))continue;
const b=document.createElement('button');b.textContent=title;b.onclick=()=>{main.querySelector('.active')?.classList.remove('active');b.classList.add('active');document.querySelector('#now').textContent=title;player.src=f;player.play()};main.append(b)}document.querySelector('#total').textContent=main.children.length+' clips'}q.oninput=group.onchange=render;render()</script></html>`);
console.log(files.length,'files indexed');