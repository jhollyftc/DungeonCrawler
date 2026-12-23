import {ElevenLabsClient} from '@elevenlabs/elevenlabs-js';
import {mkdir,writeFile} from 'node:fs/promises';
import {existsSync} from 'node:fs';
const client=new ElevenLabsClient();
const out=new URL('../../AssetReview/SpellAudio/Takes/',import.meta.url);
const cues={
 Briarheart:[2.2,'Dark fantasy nature spell detonates. Deep woody slam, huge thorn roots ripping through rocky earth with rapid crunchy wood fractures and leafy rustle settling.'],
 Moonstring:[1.7,'Ethereal spectral arrow strikes. Tight piercing metallic thwack followed by shimmering high singing crystal harmonics evaporating into silence.'],
 Stormcall:[2.4,'A single savage bolt of lightning strikes at very close range, violent electric snap and branching arcing sparks, then thunderous bass rolling away into a stone hall.'],
 Sunspire:[2.3,'A powerful fireball explodes in a stone vault. Punchy deep concussive blast, rolling flame roar, then diminishing crackling embers.'],
 Winterbell:[2.3,'Massive spears of solid ice burst out of the frozen ground. Deep forceful crunch with multiple sharp glacier fractures cascading into delicate falling ice splinters.'],
 Root:[1.1,'Fast twisting thorny vine violently lashes out, taut wood creaks then whips through air with a snap and rustling leaves.'],
 String:[1,'Single powerful longbow string twang releasing one arrow with a very fast whistling air rush past the ear.'],
 Arc:[1.15,'Short high voltage arc jumps between two electrodes. Aggressive sharp ripping electrical zap, sizzling spark tail.'],
 Flare:[1.2,'Short explosive ignition and fast rushing jet of roaring fire shooting past the ear.'],
 Rime:[1.25,'Fast sweeping blast of freezing air, brittle chimes of ice crystals trailing away.']
};
async function run(){
 await mkdir(out,{recursive:true});
 const balance=async()=>{const s=await client.user.subscription.get({maxRetries:0});return s.characterLimit-s.characterCount};
 const start=await balance();
 let spent=0;
 for(const [name,[durationSeconds,prompt]] of Object.entries(cues)){
  const path=new URL(name+'.mp3',out);
  if(existsSync(path))continue;
  if(!(start-spent>=10500&&spent<=218))break;
  const {data,rawResponse}=await client.textToSoundEffects.convert({text:prompt+' Single isolated game sound effect, immediate onset, close dry recording. No music, voice or background.',durationSeconds,modelId:'eleven_text_to_sound_v3',loop:false},{maxRetries:0}).withRawResponse();
  const cost=Number(rawResponse.headers.get('character-cost'));
  await writeFile(path,new Uint8Array(await new Response(data).arrayBuffer()),{flag:'wx'});
  console.log(name,cost);
  if(!(cost>0&&cost<=30))break;
  spent+=cost;
 }
 console.log('Remaining',await balance());
}
run().catch(e=>{console.log('Generation failed',e.statusCode);process.exitCode=1});
