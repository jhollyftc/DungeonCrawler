import {ElevenLabsClient} from '@elevenlabs/elevenlabs-js';
import {mkdir,writeFile} from 'node:fs/promises';
import {existsSync} from 'node:fs';
const client=new ElevenLabsClient();
const out=new URL('../../AssetReview/HauntAudio/Takes/',import.meta.url);
const cues={
 Wisp:[4.7,'Tiny ghost light floating past in a crypt, breath blowing across a delicate glass rim, soft shimmering high harmonics drifting upwards, dissolves into a low sigh of cold air. Intimate, restrained, eerie.'],
 Passing:[1.95,'A swift shadow glides by in a stone passage. Soft rustle of a long heavy burial shroud with a low hollow airy exhale that passes very quickly and vanishes.'],
 Sigil:[3.8,'Ancient engraved seal awakens: a delicate vitreous resonance, little ceramic grains drawn inward, single hushed perfectly clear bell-like harmonic at two seconds then dies into air.'],
 Skull:[3.75,'An ancient skull exhales over glowing embers, a deep rasping airy inward breath, a few faint little cinder ticks, fades to silence. Ominous, subtle, intimate.'],
 BehindStone:[3.8,'Something shifts beyond a thick stone wall. Muted low masonry grinding briefly, then a distant hollow thump and a few loose grains falling. Muffled and far away.'],
 Unseen:[4.3,'Three slow distant uneven footsteps of leather boots on gritty stone in a large vaulted hall, slowing to a stop. Each footfall distinct, realistic and distant, with a long hollow echo.']
};
async function run(){
 await mkdir(out,{recursive:true});
 const balance=async()=>{const s=await client.user.subscription.get({maxRetries:0});return s.characterLimit-s.characterCount};
 const start=await balance();
 console.log('Starting balance',start);
 let spent=0;
 for(const [name,[durationSeconds,prompt]] of Object.entries(cues)){
  const path=new URL(name+'.mp3',out);
  if(existsSync(path))continue;
  if(spent+Math.ceil(durationSeconds*10)>Math.min(250,start/3))break;
  const {data,rawResponse}=await client.textToSoundEffects.convert({text:prompt+' One isolated sound effect. No music, dialogue, screams or other background.',durationSeconds,modelId:'eleven_text_to_sound_v3',loop:false},{maxRetries:0}).withRawResponse();
  const cost=Number(rawResponse.headers.get('character-cost'));
  await writeFile(path,new Uint8Array(await new Response(data).arrayBuffer()),{flag:'wx'});
  console.log(name,cost);
  if(!(cost>0&&cost<=55))break;
  spent+=cost;
 }
 console.log('Remaining',await balance());
}
run().catch(e=>{console.log('Generation failed',e.statusCode,e.cause?.code);process.exitCode=1});
