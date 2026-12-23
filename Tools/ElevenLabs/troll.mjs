import {ElevenLabsClient} from '@elevenlabs/elevenlabs-js';
import {mkdir,writeFile} from 'node:fs/promises';
import {existsSync} from 'node:fs';
const client=new ElevenLabsClient(),out=new URL('../../AssetReview/TrollVoice/',import.meta.url);
const cues={
 StepA:[1.05,"One thunderous bare foot of a gigantic cave troll lands hard on limestone. Immediate short meaty impact, deep bass whump, small gravel cracks, brief cavern resonance."],
 StepB:[1.1,"Single immense heavy bare heel slams wet cave rock, sharp stone crunch followed by a deep seismic thud, brief falling grit."],
 StepC:[1.05,"One heavy giant footfall on a rocky floor, hard onset, visceral low drum-like boom and pebbles scattering, tight decay."],
 Idle:[2.1,"Massive pale troll breathing through its crooked nose, wet inhale, rolling gravelly throat resonance, slow snorting exhale."],
 Alert:[1.85,"A cavern troll discovers prey. Explosive deep gravelly roar like a huge bull crossed with a crocodile, descending into guttural snarling."],
 Attack:[.95,"One brutal guttural exertion bark as a huge cave troll swings a fist, raspy bellow with a deep rattling chest."],
 Throw:[1.25,"A gigantic cavern troll straining to heave a boulder overhead, low guttural rising growl bursting into a short ferocious grunt."],
 Hurt:[.82,"Single pained growl of a deep voiced monstrous troll jolted by a blow. Snarling sharp exhale with a gravelly bass throat."],
 Death:[2.45,"A huge underground troll expires, anguished bellow descending in pitch into a choking guttural rumbling final breath."],
 Rock:[1.25,"A boulder ripped from a limestone floor. Sharp stone fracture, rough grinding scrape, loose gravel tumbling."]
};
async function run(){
 const s=await client.user.subscription.get({maxRetries:0});
 let budget=Math.min(150,Math.floor((s.characterLimit-s.characterCount)/3));console.log('Budget',budget);
 if(!process.argv.includes('--generate'))return;
 await mkdir(out,{recursive:true});
 for(const [name,[durationSeconds,prompt]] of Object.entries(cues)){
  const path=new URL(name+'.mp3',out);
  if(existsSync(path))continue;
  if(Math.ceil(durationSeconds*10)>budget)break;
  const {data,rawResponse}=await client.textToSoundEffects.convert({text:prompt+' One isolated fantasy game sound effect, no speech, no music, no background.',durationSeconds,modelId:'eleven_text_to_sound_v3',loop:false},{maxRetries:0}).withRawResponse();
  const cost=Number(rawResponse.headers.get('character-cost'))||Math.ceil(durationSeconds*10);
  await writeFile(path,new Uint8Array(await new Response(data).arrayBuffer()),{flag:'wx'});
  console.log(name,cost);budget-=cost;
 }
}
run().catch(e=>{console.error('Generation failed',e.statusCode||e.code,e.body?.detail?.status);process.exitCode=1});

