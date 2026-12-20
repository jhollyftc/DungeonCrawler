import {ElevenLabsClient} from '@elevenlabs/elevenlabs-js';
import {mkdir,writeFile} from 'node:fs/promises';
import {existsSync} from 'node:fs';
const client=new ElevenLabsClient();
const out=new URL('../../AssetReview/FlaskToss/Takes/',import.meta.url);
const cues={
 Smash:[1.45,'A small empty glass perfume bottle hits a hard stone floor and instantly shatters with a bright crack and several tiny glass splinters tinkling away.'],
 Snap:[1.35,'One small fragile glass vial smashing on a flagstone, sharp brittle pop into a shower of delicate skittering glass shards.'],
 Break:[1.6,'Single empty round apothecary glass bottle dropped onto slate. Hollow clink and immediate crisp glass break, small fragments bouncing on rock.'],
 Flick:[.6,'Very short soft airy swish of a small object tossed past the ear. Light quick thin whoosh.'],
 Toss:[.65,'Quick light wrist flick throwing a little object away. Short flutter of leather sleeve with a little passing air.'],
 Clink:[.8,'Two tiny glass potion vials tap together once in a leather bag. Quiet clear glass chink.'],
 Belt:[1,'A leather pouch opening quickly, little metal buckle clicks and a small glass bottle slides out.'],
 Cork:[.65,'A small tight cork being yanked from a narrow glass vial with one short bright hollow pop.'],
 Spill:[1.4,'Small splash of liquid spilled onto a stone floor, quick scattering drops.'],
 Shards:[1.6,'Tiny broken glass fragments scattering and skipping across a hard tile floor like a short cascade of bright delicate tinkles. No initial crash.']
};
async function run(){
 await mkdir(out,{recursive:true});
 const balance=async()=>{const s=await client.user.subscription.get({maxRetries:0});return s.characterLimit-s.characterCount};
 const start=await balance();
 let spent=0;
 for(const [name,[durationSeconds,prompt]] of Object.entries(cues)){
  const path=new URL(name+'.mp3',out);
  if(existsSync(path))continue;
  if(!(start-spent>=10500&&spent<=200))break;
  const {data,rawResponse}=await client.textToSoundEffects.convert({text:prompt+' Single isolated game foley event, immediate onset, close dry recording. No music, voice or background.',durationSeconds,modelId:'eleven_text_to_sound_v3',loop:false},{maxRetries:0}).withRawResponse();
  const cost=Number(rawResponse.headers.get('character-cost'));
  await writeFile(path,new Uint8Array(await new Response(data).arrayBuffer()),{flag:'wx'});
  console.log(name,cost);
  if(!(cost>0&&cost<=30))break;
  spent+=cost;
 }
 console.log('Remaining',await balance());
}
run().catch(e=>{console.log('Generation failed',e.statusCode);process.exitCode=1});