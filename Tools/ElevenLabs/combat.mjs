import { ElevenLabsClient } from '@elevenlabs/elevenlabs-js';
import { mkdir, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';

const client = new ElevenLabsClient();
const output = new URL('../../AssetReview/Gore/Takes/', import.meta.url);
const prompts = {
  Cut: ['A single sword slashing through raw meat. Sharp fast slicing rip with a short wet spray of droplets. Punchy dark fantasy melee foley',1.1],
  Chop: ['Heavy steel cleaver hitting a thick slab of flesh. A single deep dense thunk with a loud wet fibrous tearing crunch and short blood spatter',1.25],
  Rupture: ['Single brutal finishing blow, deep muscular thwack followed immediately by a thick wet rupture and a handful of sticky droplets pattering onto stone. Weighty visceral creature impact',1.55],
  Spatter: ['A short fan of thick blood hits a stone floor in a rapid cluster of distinct little wet splats. Close realistic liquid foley with a few small trailing drops, no water stream',1.15],
  Pierce: ['A single fast arrowhead punching deep into raw flesh. Compact sharp snap then a dense wet squelch. No bow or flight sound',.95],
  Tear: ['Close visceral gore foley. Short forceful slice through wet sinewy flesh, sticky shredding fibers, compressed meaty punch at the attack followed by a short liquid splat',1.25],
};
async function run(){
  const count=Number(process.argv[2]);
  if (!Number.isInteger(count)||count<1||count>5) throw Error('Invalid count');
  const balance=async()=>{
    const s=await client.user.subscription.get({maxRetries:0});
    const n=s.characterLimit-s.characterCount;
    if(!Number.isSafeInteger(n)||n<20000||n>30000||s.tier!=='starter') throw Error('Check balance');
    console.log('Remaining',n);
    return n;
  };
  let available=Math.min(600,(await balance())-20000);
  await mkdir(output,{recursive:true});
  for (let i=1;i<=count;i++) for (const [kind,[description,seconds]] of Object.entries(prompts)){
    const url=new URL(kind+i+'.mp3',output);
    if(existsSync(url))continue;
    const reserve=Math.ceil(seconds*10);
    if(available<Math.max(50,reserve))return;
    const {data,rawResponse}=await client.textToSoundEffects.convert({
      text:description+'. One isolated event, instant onset, dry close mic, no voice, music, ambience or metallic ring.',
      durationSeconds:seconds,modelId:'eleven_text_to_sound_v3',loop:false
    },{maxRetries:0}).withRawResponse();
    const charge=Number(rawResponse.headers.get('character-cost'));
    const bytes=new Uint8Array(await new Response(data).arrayBuffer());
    if(bytes.length)await writeFile(url,bytes,{flag:'wx'});
    console.log(kind+i,charge);
    if(!(charge>0 && charge<=reserve && bytes.length))throw Error('Check charge');
    available-=charge;
  }
  await balance();
}
run().catch(error=>{console.error('Stopped',error.statusCode??error.name);process.exitCode=1;});