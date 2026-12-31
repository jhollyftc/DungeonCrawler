# The Answering Knock

Painted films · [Who Answers for the Dead?](Brothers/README.md) · [The King’s Grief](Vigil/Painted/README.md) · [The Reversed Rite](ReversedRite/README.md) · [My Little Brother](MyLittleBrother/README.md) · [Beyond the Gate of Dawn](Dawn/README.md) · [Campaign placement](../../CUTSCENE_PLAN.md)

Open the .blend files here in Blender 5.1. Save hand-edited copies under different names before running the generators. All paths below are relative to the project root.

## Characters and props

- **ThomasEcho.blend** projects the portrait onto curved meshes. Keep Face and Knuckle named exactly as shown. Face includes the neck down to the collar so the jaw and throat turn together. Unity places the pivots inside the neck and elbow. Seven shape keys animate the eyelids, gaze, brows, cheeks and jaw. Use the argument `-- thomas` with Moss.py to rebuild Tom alone.
- **Veil.shader** maps the portrait’s luminance to spectral blue with a silver Fresnel highlight. The strongest movement is in the hair and clothing. Masks in the coordinates of Thomas.png protect the eyes, mouth, throat and knuckles. Keep the second UV layer named Veil for the soft edges of the projection.
- **Wisps.shader** animates 26 smoke trails around the figure. Eight rise from the hem, ten wrap around the torso and eight peel away at the shoulders. Each has a different lifetime and picks a new path on rebirth. The particle path determines the curl. Noise changes the density and bends the view of the cell behind the rear trails. A depth check keeps nearer bars sharp. The front trails thin out at his face.
- **AdaEcho.blend** holds Ada’s full-length portrait on curved surfaces. Her face and throat move together. Her seven expression shapes are sculpted for her own features. The braid follows the turn at the nape and the fist pivots at the elbow. Run Moss.py with `-- ada` to rebuild her on her own. Like Tom she is designed for a limited viewing angle. A walking performance or a full turnaround would need a character rig and new views.
- **OrraBalance.prefab** uses the supplied wooden pedestal and brass scales. Run StoryFurnishings.py with `-- <GLB folder> orra`, then OrraBalanceBuilder.Bake in Unity. The mesh keeps the original UVs and normals. The beam rotates at the blue stone while both pans stay upright. Wax seat locates the removable impression on the pedestal. The older AssayPost and Pans studies remain in StoryProps.blend for reference.
- **WardenRegister.prefab** replaces the original DutyStation study. The upper landing and the Warden's desk share the supplied register model. The two glowing rows at the duty station match the red and ivory plaques on its key rail. At Tom's cell they appear one above the other on the left side of his arch.
- **StoryFurnishings.py** imports `Warden's register.glb` and `Rose of the Forgotten.glb` from one folder. Pass that folder after Blender's `--` argument, then run `WardenRegisterBuilder.Bake` in Unity. The window is centered on the apse, with separate lighting for the panes and frame. Preserve the FBX and material metadata for the Sanctuary layout preview.
- [Ada’s recording sheet](AdaMoss_ElevenLabs.txt) separates the proposed early lines from the approved memory and reunion.
- [Elias Venn’s recording sheet](EliasVenn_ElevenLabs.txt) lists his ElevenLabs voice ID and the takes for [My Little Brother](MyLittleBrother/README.md).
- **StoryProps.blend** groups the smaller pieces by encounter, with the bolt on its shutter, bowls at the hatch, pans and wax on the stand. The original loose chain and tin cup in this study have been retired from the encounter.
- **ChainedPrisoner.blend** contains the seated prisoner. The origin is at the foot of the wall under the back plane of the bracket. To rebuild from the original GLB, run Blender with `--python ArtSource/Moss/ChainedPrisoner.py -- "C:/Users/jonat/Downloads/Skeleton Chained.glb"`, then run `MerritBuilder.Bake` in Unity. Edit the start and finish of the slide in `Assets/Resources/Moss/Merrit.prefab` using Cup and Within reach. The cup uses the existing prison pottery mesh and material.
- **Moss.py** regenerates the character and desk sources and the original prop studies. Its inputs are Thomas.png and Ada.png in Assets/Resources/Moss. Packed copies are available in the source files.

```powershell
& 'C:/Program Files/Blender 5.1/blender.exe' --background --factory-startup --python-exit-code 1 --python ArtSource/Moss/Moss.py -- models
& 'C:/Program Files/Blender 5.1/blender.exe' --background --factory-startup --python-exit-code 1 --python ArtSource/Moss/Props.py -- source
```

## Ada at the wall

**Phase 9E.** [Evening Bread](../../AssetReview/Moss/EveningBread.mp4) shows the in-game scene in Test Dungeon. Use Depth 4, seed 13037 and Shift+F2 to rehearse it. Rebuild just the bowls, station, crossed inscriptions and parchment with Blender 5.1 and `--background --factory-startup --python-exit-code 1 --python ArtSource/Moss/Moss.py -- rations`. The inscription uses Georgia Bold and Italic on Windows. The model carries the lettering as mesh faces.

Run `DepthReviewBuild.Run` in batch mode with `-depthReview -storyReview -adaWallReview` for the selector, attention, interruption, interaction and seven-layout checks. Use `-depthReview -travelReview -adaWallReview` for the separate fourth-landing save, reverse discovery order and Continue. The normal campaign stops at Depth 3.

The [Unity preview](../../AssetReview/Moss/AdaAtTheWall.mp4) stages Ada’s future encounter in a prison doorway on an isolated test save. Her first appearance is reserved for Depths 4–6. Tom is disabled during the capture and no story flag is awarded.

Run DungeonGen.StoryChecks.Play as below with `-depthReview -storyReview -adaReview` in the Editor. It records 24 fps and stereo sound in Logs/StoryReview/Ada. The two knocks, first call, rules, count, final number and offer to start over are timed in AdaAtTheWall. The speaker uses normal playback speed. The Count take ends at nine. The pause before Ten is deliberate. The alternate Listen take is available for an offscreen call.

Use `python ArtSource/Moss/AdaVoice.py <original MP3 folder>` to rebuild the 23 takes, [audition reel](../../AssetReview/Moss/AdaVoice.wav) and [WAV archive](../../AssetReview/Moss/Ada_Moss_Voice_Mix.zip). Requires NumPy, SciPy and FFmpeg with Rubber Band. The [take list](Ada/Takes.md) gives the pitch lift for each line. The WAVs preserve the original timing, soften sibilants between 6 and 9 kHz and use light compression without a high-pass filter. Keep playback pitch at 1. AdaAtTheWall adds reverb on a separate source so the dry voice drives her jaw and the knocks stay clear. Only the six early cues go into Resources. The promise and reunion remain in ArtSource for their own scenes.

## Tom’s sound

On Depth 1, Tom prefers an existing cell that adds the fewest steps to the Sanctuary route. He can call from five connected tiles away and finish the call out to seven. His two knocks and quiet “Ada?” lead into the louder “Ada! Can you hear me?” After a longer pause he repeats the pair. The direction in the caption is relative to the listener when the call begins. A nearby alert can delay his story while the calls continue. Taking damage still interrupts the encounter.

Only wisps and knock marks appear until the player looks toward him. The first clear look through the bars starts **VeilGather** and a quiet **VeilDrift** loop at his chest. A glance away does not retrigger the entrance. Once his figure has formed, he needs 1.1 seconds of continuous attention before he can speak. He finishes any call in progress first. The loop ducks under the knocks and speech. Finishing the exchange plays **VeilDepart** once as Tom fades. Interruptions fade out quietly.

The three mono 48 kHz clips in `Assets/Resources/Moss` use PCM to preserve the loop seam. Run `ArtSource/Moss/VeilSound.py` from the project root with the two stereo source WAVs in `AssetReview/Moss/Originals` as arguments, the 12-second breath first and the 13-second glass sound second. The 18-second loop uses overlapping air sounds with a reverb tail that wraps across the seam. The script also produces [a short isolated preview](../../AssetReview/Moss/TomSpirit.wav).

## Dialogue and knocks

See the [printable script](TomMoss_Recording.pdf) or the [editable recording sheet](TomMoss_Recording.md) for direction and the separate ending pickup. The jaw follows voice intensity when a take is available. Silent playback keeps the breath and expressions.

Tom’s selected voice ID and tagged lines are in the [ElevenLabs session sheet](TomMoss_ElevenLabs.txt). Lachie was the audition reference. Use the selected voice for both the prison scenes and the reunion.

The eleven dry mono takes in `Assets/Resources/Moss/Tom` are level-matched 48 kHz WAVs. The first two alternate when Tom is out of view. He waits for the second knock to decay before calling or explaining the game. Captions remain through the spoken line. Missing clips use the original reading times.

The source takes for the two calls and the introduction are `Ada_remake_01`, `AdaAgain_remake` and `Intro_remake`. The other five are `Rest`, `Call_01`, `Thanks_02`, `Counting_02` and `Transfer_remake_02`. Use the normal spelling of Ada with this voice.

Keep the reunion recordings in `ArtSource/Moss/Tom` for the final scene. `Ending.wav` includes the laugh. The two isolated alternatives are for a separate edit.

| Take | Line |
| --- | --- |
| Ada | Ada? |
| AdaAgain | Ada! Can you hear me? |
| Intro | Have you seen my sister? Ada. She’s eight. I’m Tom. |
| Rest | She knocks on the wall when she’s scared. |
| Call | Two means “Are you there?” Three means “I’m here.” |
| Thanks | That’s it. Now she knows she isn’t alone. |
| Counting | First to fall asleep loses. Sometimes I’d pretend, just so she’d win. |
| Transfer | They moved me. Ada’s still back there. How will she hear me now? |
| Warden | The Warden knows where everyone is. |
| Book | He writes it all down in a big book. |
| Request | Could you look for her? Please? |

The [Depth 3 exchange](../../AssetReview/Moss/TomRegister.wav) continues from Transfer with Warden_02, Book_01 and Request_01. Leave the natural pause before “Please?” and keep the request a little quieter. The Warden take ends at 2.33 seconds to exclude the click at the end of the source. The game waits for each take to finish before advancing. The present register uses the existing short call to Ada.

## Wet Ink

The [painted memory](Ink/README.md) has two player actions. The first is the search for Ada. Rusk is the Warden, Matthias is the prisoner and the clerk remains unnamed. Keep the water request intact for its later repetition through the pipes. Only this scene follows the entry with a cough.

The older rehearsal used the provisional Sound catalog voices `voice_vc_e73ffe29789c_d1216ee0a762422cbe6b2b1986d463cb` for Rusk and `voice_vc_e73ffe29789c_b42b0220cd80423192d89bc2843891a5` for the clerk. Rusk speaks with contempt in the hall and dictates calmly in the office. Keep the clerk’s protest close and unsteady. The painted cut keeps Rusk and replaces the provisional clerk with [Elias’s approved voice](EliasVenn_ElevenLabs.txt).

The local source WAV and continuation pairs are in `AssetReview/Moss/Court`. The 25-second Rusk take supplies `RuskPrison` (0.44–6.09), `RuskSeventeen` (7.30–10.98), `RuskStrike` (11.84–14.60), `RuskAlive` (15.58–18.80), `RuskWrite` (19.85–21.42) and `RuskChildren` (22.33–25.00). The earlier rehearsal’s clerk uses the first take (0.16–3.25) and the cough uses 0–2.65. All game copies are 48 kHz mono. Keep the voices dry apart from a short stone room tail. Pan the Warden to one side and place the prisoner by the barred door.

**WetInk.blend** contains the animated key, register, quill, strokes and camera. Keep the player’s arms and hands out of every shot. The type uses Palatino from Windows. Open it to adjust the film. The commands below rebuild from WetInk.py, which overwrites the generated frames in Logs/Ink. Use the source option in place of render to rebuild the editable scene. Mix.py uses NumPy, SciPy, FFmpeg, the existing foley library and Water.wav.

```powershell
& 'C:/Program Files/Blender 5.1/blender.exe' --background --factory-startup --python-exit-code 1 --python ArtSource/Moss/WetInk.py -- render
python ArtSource/Moss/Mix.py
& ./ArtSource/Moss/Encode.ps1
```

The original 15-second film and its sound mix are reference material. The game now uses the [playable reconstruction](../../PHASE_10_MEMORIES.md). The in-game props live in Assets/Resources/Memories. Rebuild the visual copies from the dungeon kit with Tools → Forgotten → Rebuild memory furnishings. Matthias.wav is a level-adjusted copy of Moss/Water.wav. Use the same copy for every borrowed request. Keep the original film and Blender scene for comparison.

The [Answering Knock preview](../../AssetReview/Moss/TomSpirit.mp4) includes the five knocks, Tom’s dialogue, the surrounding cell and his release. Audio and video come from the same Unity capture. The English subtitles are optional.

## The Warden’s Key

[Four-second Blender study](../../AssetReview/Moss/LockStudy.mp4) · [Scene](LockStudy.blend)

The shot has 96 frames at 24 fps. It uses an engraved bronze lock, an openwork key bow, a faceted stone and animated practical lighting. The focus moves from the lock to the stone. The key moves against the mechanism at frame 34 and catches near frame 59. All sound comes from the game’s dungeon, torch and door recordings.

To regenerate the study from the original film scene, run the following from the project root. The first command rebuilds LockStudy.blend and renders the PNG sequence. To preserve manual scene edits, render the edited file directly to Logs/LockStudy/F####.png instead. The second command mixes the sound and encodes the video. Neither step replaces the game’s playable memory.

```powershell
& 'C:/Program Files/Blender 5.1/blender.exe' --background --factory-startup --disable-autoexec ArtSource/Moss/WetInk.blend --python-exit-code 1 --python ArtSource/Moss/LockStudy.py -- final
& ./ArtSource/Moss/LockStudy.ps1
```

## The King’s Grief

[Review cut](../../AssetReview/Moss/KingsGrief.mp4) · [Scene with packed sound](KingsGrief.blend) · [English captions](Vigil/KingsGrief.en.srt)

The fixed camera covers 456 frames at 24 fps. The candle and flame move together. Each replacement leaves the old wax in place. The bell, crown, flowers and metalwork age independently. The lens pulls focus as the voice arrives. The edit adds lens bloom, drifting dust, the opening fade and the cut to black. The MP4 includes an optional English caption track.

The source line in `Vigil/Daughter.wav` is the same 4.95–7.88 s excerpt of the original daughter recording as the revised Keeper of Names film. The stereo mix repeats a single copy of the line with its room reflections and cup. The king’s intake of breath is separate. The chapel and throne in the game still have rehearsal sound.

Rebuild from the project root with Blender 5.1, Python with NumPy, SciPy and OpenCV, and FFmpeg. The first command regenerates the Blender scene and skips existing frames. Use a fresh `Logs/KingsGrief` folder for changed animation. To preserve hand edits, omit that command and render the edited scene directly to `Logs/KingsGrief/F####.png` for frames 1–434. The print ends on black with the cup still audible. The mix and print can be rebuilt independently of rendering.

```powershell
& 'C:/Program Files/Blender 5.1/blender.exe' --background --factory-startup --python-exit-code 1 --python ArtSource/Moss/KingsGrief.py -- final 1 434
python ArtSource/Moss/Vigil/Mix.py
& 'C:/Program Files/Blender 5.1/blender.exe' --background --factory-startup ArtSource/Moss/KingsGrief.blend --python-exit-code 1 --python ArtSource/Moss/Vigil/Pack.py
python ArtSource/Moss/Vigil/Print.py
```

### Painted chapel cutscenes

[The King’s Grief, selected painted cut](../../AssetReview/Moss/KingsGriefWhisper.mp4) keeps the narrator, the daughter’s spoken question and her whispered return as the King fades. [The two spoken calls](../../AssetReview/Moss/KingsGriefRecast.mp4) and [the earlier voice](../../AssetReview/Moss/KingsGriefNarrated.mp4) remain available for comparison. [The seven paintings, captions and camera notes](Vigil/Painted/README.md) live alongside the Blender source. These films are standalone.

## Warden Rusk and the chamber

Run Blender 5.1 from the project root. The character pass takes the textured Tripo model, fits the armor to the guard's bind pose and builds a separate embroidered cape with `RuskCape.py`. The editor uses the guard's closed hands and shield. `RuskBlade` fits the unique greatsword to the same grip. The three columns of cape bones, keys and shoulder plates follow his final combat pose in `RuskMantle`.

```
blender -b --factory-startup -P ArtSource/Moss/Rusk.py -- "C:/Users/jonat/Downloads/Rusk.glb"
blender -b --factory-startup -P ArtSource/Moss/RuskBanner.py
blender -b --factory-startup -P ArtSource/Moss/RuskKey.py
blender -b --factory-startup -P ArtSource/Armoury/RuskGreatsword.py
```

After import, use **Forgotten → Art → Rebuild Warden Rusk** (`RuskBuilder.Build`) to rebuild the Warden variant. Use **Tools → Forgotten → Rebuild register office details** (`MemorySetBuilder.Office`) after rebuilding the banner. Its mesh carries the original crossed swords, brackets and rod on a copy of the plain dungeon wall. The barracks retain their own stone frame.

`RuskKey.py` keeps the ring and stem of Rusk’s belt key and cuts three distinct teeth for the close-up. The bit and collar use the same brass on Rusk’s texture. The tip is the pivot. The last tooth sits 55 mm back from the tip and the collar starts at 69 mm, leaving room for 64 mm of travel before the turn. Run **Forgotten → Art → Rebuild Warden key** to refresh the prefab. To capture the [unlock animation](../../AssetReview/Moss/Office/RuskKey.mp4), run the Editor review with `-depthReview -storyReview -memoryReview -officeWalkReview -doorsOnly -keyClip`. Frames go to `Logs/MemoryReview/KeyMotion` at 30 fps.

Use **Tools → Forgotten → Bake Rusk's greatsword** to rebuild the unique weapon, dropped mesh and inventory portrait. The weapon uses the same mesh in Rusk’s hand and on the chamber floor.

Rebuild the shared portcullis with `blender -b --factory-startup --python-exit-code 1 -P ArtSource/Rooms/Portcullis.py`. It takes the relief from the standard `Wall_04.fbx` on both faces and the carved arch from `PortcullisOriginal.fbx`. The gate slides in a 34 cm iron-lined channel. The visible leaf retracts at 2.82 m inside the 3 m wall, so the floor above stays clear. Keep the FBX pivot and material order when rebuilding the office details for the flashback.

For the [gate preview](../../AssetReview/Moss/Office/Portcullis.mp4), run `DepthReviewBuild.Run` with `-depthReview -storyReview -memoryReview -officeWalkReview -doorsOnly -gateDetail -gateClip`. The editor checks both eras, the lifted grille and its clearance. It writes 30 fps stills to `Logs/MemoryReview/GateMotion`.

For an isolated combat rehearsal run `DepthReviewBuild.Run` with `-depthReview -storyReview -memoryReview -officeWalkReview -faceReview -ruskReview`. The rehearsal checks the lever and portcullis, pursuit, weapon poses, armor and cape deformation through death, then verifies that Rusk leaves his keys and greatsword. The Editor also checks equipping the blade before taking the keys. Review the frames in `Logs/MemoryReview`. With only `-depthReview -storyReview -memoryReview`, the same probe visits the chambers in both eras. Add `-thresholdClip` in the Editor to export the approach and ink dissolve at 30 fps in `Logs/MemoryReview/Threshold`.

## Testing

Use `-depthReview -storyReview -executeMethod DungeonGen.StoryChecks.Play -tomLandingReview` for the stair landing on seed 1769125445. The review crosses the upper flight, faces the exit for both calls, then turns right and approaches the cell. It records 18 seconds in `Logs/StoryReview/Landing`. Standalone story checks write to `Logs/PlayerStoryReview` to preserve Editor captures.

Run DungeonGen.StoryChecks.Play in Unity batch mode with `-depthReview -storyReview`. Omit `-quit` for Play Mode. The probe uses its own save. Add `-driftReview -portraitReview -wispReview` to record the call and reply in `Logs/StoryReview`. At 24 fps the two shots last 192 and 372 frames. Each folder contains its own audio mix. Only the review camera zooms in. For the independent route test, use DepthReviewBuild.Run with `-depthReview -travelReview`. The fourth landing is temporary and exclusive to the travel test.
