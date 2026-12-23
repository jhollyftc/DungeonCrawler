import {ElevenLabsClient} from '@elevenlabs/elevenlabs-js';
import {mkdir,writeFile} from 'node:fs/promises';
import {existsSync} from 'node:fs';
const client=new ElevenLabsClient();
const out=new URL('../../AssetReview/ShadeVoice/',import.meta.url);
const cues={
  Murmur:[2.2,"Intimate paranormal whispering, two disembodied ancient voices whispering rapid unintelligible forbidden syllables in overlapping layers, almost voiceless, crisp breathy consonants, male and female. Swells then vanishes. Terrifying and subtle."],
  Cry:[1.3,"A shadow wraith attacks. One sudden piercing ghostly shriek, a terrified banshee howl layered with a lower spectral voice, surges immediately then plunges in pitch and evaporates into a breath. Chilling, inhuman, airy."],
  Secrets:[2.3,"Terrifying ASMR supernatural whispering in the ear. A hoarse dead man whispers an urgent secret in an unrecognizable language with hissing fricatives and a second tiny whisper. Conspiratorial breath and syllables."],
  Wail:[1.45,"An eerie high spectral cry of a lost soul lunging, sharp onset, two ghostly voices in close dissonance, chilling quavering open vowel collapsing rapidly into raspy wind. One short attack scream."],
  Breath:[2.2,"Whispers of the dead. A ghost woman softly and rapidly whispering an unintelligible curse with a chilling strained breath. Sibilant barely voiced overlapping whispers growing closer. Dark, sinister, intimate."],
  Rend:[1.25,"Short violent hollow phantom shriek, sudden piercing inhaled scream with haunting double pitched vocal harmonics, chilling otherworldly voice dissolving into cold air. Immediate onset."]
};
async function run(){
 await mkdir(out,{recursive:true});
 const balance=async()=>{const s=await client.user.subscription.get({maxRetries:0});return s.characterLimit-s.characterCount};
 const start=await balance();
 let spent=0;
 for(const [name,[durationSeconds,prompt]] of Object.entries(cues)){
  const path=new URL(name+'.mp3',out);
  if(existsSync(path))continue;
  if(spent+Math.ceil(durationSeconds*10)>Math.min(120,start/3))break;
  const {data,rawResponse}=await client.textToSoundEffects.convert({text:prompt+' Isolated vocal sound effect. No music, no background, no English words.',durationSeconds,modelId:'eleven_text_to_sound_v3',loop:false},{maxRetries:0}).withRawResponse();
  const cost=Number(rawResponse.headers.get('character-cost'));
  await writeFile(path,new Uint8Array(await new Response(data).arrayBuffer()),{flag:'wx'});
  console.log(name,cost);
  if(!(cost>0&&cost<=30))break;
  spent+=cost;
 }
 console.log('Reported generation cost',spent);
}
run().catch(e=>{console.log('Generation failed',e.statusCode,e.cause?.code,e.code);process.exitCode=1});
