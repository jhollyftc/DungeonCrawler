import { ElevenLabsClient } from '@elevenlabs/elevenlabs-js';
import { readFile, mkdir, writeFile } from 'node:fs/promises';
import { existsSync } from 'node:fs';

const output = new URL('../../Logs/CreatureTakes/', import.meta.url);
const client = new ElevenLabsClient();
async function run() {
  const [mode, ...requested] = process.argv.slice(2);
  const rows = (await readFile(new URL('cues.txt', import.meta.url), 'utf8'))
    .trim().split(/\r?\n/).map(row => row.split('|'));
  const cues = new Map(rows.map(([name, seconds, text]) => [name, { text, seconds: Number(seconds) }]));
  const names = requested[0] === '--queue' ? [...cues.keys()] : requested;
  if (cues.size !== rows.length || names.some(name => !cues.has(name) || !/^\w+$/.test(name)))
    throw Error('Invalid cue list');
  const balance = async () => {
    const s = await client.user.subscription.get();
    const left = s.characterLimit - s.characterCount;
    if (mode === 'generate' && (s.tier !== 'starter' || left > 18332 || s.nextCharacterCountResetUnix*1000 <= Date.now()))
      throw Error('Check subscription');
    if (!Number.isSafeInteger(left)) throw Error('Balance unavailable');
    console.log(s.tier, left, 'credits remaining');
    return left;
  };
  const limit = requested[0] === '--queue' ? Number(requested[1]) : Infinity;
  if (!(limit > 0)) throw Error('Queue requires a credit limit');
  let left = Math.min(limit, await balance());
  if (mode !== 'generate') return;
  await mkdir(output, {recursive:true});
  const queue = [...new Set(names)];
  let stopped = false, completed = 0;
  async function worker() {
  while (queue.length && !stopped) {
    const name = queue.shift();
    const path = new URL(name + '.mp3', output);
    if (existsSync(path)) continue;
    const {text, seconds} = cues.get(name);
    const reserve = Math.ceil(seconds * 10);
    if (!(seconds >= .5 && seconds <= 30) || left < reserve) continue;
    left -= reserve;
    const loop = name.startsWith('Bed_');
    const {data:audio,rawResponse} = await client.textToSoundEffects.convert({
      text: name.startsWith('Reel_') ? text : text + (loop ? '. Seamless ambience, restrained dynamics, no music.'
        : '. Single isolated event, immediate onset, natural decay. Dry close mic. No music or dialogue.'),
      durationSeconds: seconds, loop, modelId: 'eleven_text_to_sound_v3'
    }, {maxRetries:0}).withRawResponse();
    const data = new Uint8Array(await new Response(audio).arrayBuffer());
    if (!data.length) throw Error('Empty audio');
    await writeFile(path, data, {flag:'wx'});
    const charge = Number(rawResponse.headers.get('character-cost'));
    console.log('Saved', name, charge, 'reserved balance', left);
    if (!charge || charge > reserve) { stopped = true; throw Error('Price check required'); }
    if (++completed % 12 === 0) left = Math.min(await balance(), left);
  }
  }
  await Promise.all([worker(),worker()].map(p=>p.catch(error=>{stopped=true;throw error;})));
  await balance();
}
run().catch(error => {
  console.error('ElevenLabs audio tool stopped.', error.statusCode ?? error.code ?? error.name);
  process.exitCode = 1;
});
