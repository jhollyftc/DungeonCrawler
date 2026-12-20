# Dungeon Crawler sound library

The Unity player plays local assets. Only the offline Node tool needs an ElevenLabs key. Keep the project root .env private. Never place it inside Assets or StreamingAssets.

## Listening and source files

Extract Dungeon-Sound-Archive.zip and open index.html in a browser. The 359 MP3s are the originals from the SDK. The three WAVs are separate grunts cut from an earlier browser take. The archive contains 42 multi-take reels and 32 ambience loops. Preview playback starts at reduced volume. These originals have wider level differences than the Unity imports.

The working source directory is Logs/CreatureTakes. Restore it from the archive before rebuilding if Unity logs have been cleaned up. Keep a copy of the zip outside Logs.

## Runtime

- CreatureAudio connects alert, idle, taunt and stagger cues to perception, combat and poise. The goblin retains its existing attack, hurt, death and footstep systems. Its taunt slots use Goblin_Challenge_1 and Goblin_Challenge_2, cut from Reel_Goblin_Barks at 9.23 and 6.82 seconds. Leave the original Goblin_Taunt clips and Golbin_yell_01 and _02 out of the combat banks to avoid the cartoon laughs.
- The Ogre retains its authored walking footsteps. The attack bank omits Ogre_Attack_1 and Ogre_Attack_5 after listening tests. Hook, slam, stomp and the last fall impact have their own sounds. Skeletons follow the leading foot. Slime steps follow the body pulse.
- The shared SurfaceLibrary has separate guard clips, mixer routing and volume for blocks and parries. Both guard controls are at 1.0. They scale the material gain before the Combat fader at -5.5 dB. Each shield clip includes a short pitched metal strike. Other positioned surface hits remain on Physics.
- The library, pit, prison, sewer and shrine profiles have a separate room layer. The shared barracks profile also covers seven other room types. Keep fire out of its room layer so crackle comes only from nearby active torches. The other ambient beds and variation reels are available for future assignments.
- Check the balance from the player camera with several nearby enemies. Compare a successful parry, a held block and a normal hit. Tune the guard levels before moving the entire Combat fader.

## Local tools

Use Node 22 or newer, FFmpeg and PowerShell from the project root. Install dependencies with `npm ci --prefix Tools/ElevenLabs`. Use `npm --prefix Tools/ElevenLabs run balance` for a read-only balance check.

Each line in cues.txt contains a unique filename stem, duration in seconds and description separated by pipes. Generation spends credits. For a new cue, add it to the list and run `npm --prefix Tools/ElevenLabs run generate -- Cue_Name_1`. Existing MP3s in the source directory are skipped. Do not run the full queue in a checkout missing its originals. Cost estimates in the script reflect this session's SFX v3 price.

Run `./Tools/ElevenLabs/MasterSounds.ps1` to prepare missing game WAVs. Use -RemixGuard only to deliberately replace the ten shield WAVs. The script trims leading silence from one-shots, filters sub-bass, meters the clip and applies gain with a peak ceiling. Keep ambience stereo. The spreadsheet-style diagnostic log is Logs/SoundLevels.csv and contains source measurements before gain and limiting. Rebuild the browser index and preview with `node Tools/ElevenLabs/preview.mjs`.

Assign new clips using the prefab, SurfaceLibrary or AudioProfile inspector. Generating a file does not change existing Unity assignments.

## Phase 8 atmospheric cues

The game loads the nine WAV files in `Assets/Resources/DungeonAtmosphere`. AmbientDirector controls the distant and spectral volume sliders. The room layer uses Throne, Exit and Crypt for the throne room, exit and sacred rooms. DungeonHaunt positions the spectral voice and fades it when the sighting ends. These cues use the ambient mixer and do not alert enemies.

To rebuild these WAV files locally, restore Bed_Throne, Bed_Exit and Bed_Crypt from the original MP3 archive to `Logs/CreatureTakes`. Keep the six new MP3s in `AssetReview/HauntAudio/Takes`. Run `node Tools/ElevenLabs/masterAtmosphere.mjs` from the project root. It overwrites the nine mastered WAV files without making an API call.

Only run `node --env-file=.env Tools/ElevenLabs/atmosphere.mjs` to generate missing takes. That command spends ElevenLabs credits. Existing takes are skipped. The original six responses reported a combined 224 credits.
